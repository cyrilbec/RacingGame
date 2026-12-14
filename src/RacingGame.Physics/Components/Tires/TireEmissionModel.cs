using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Components.Tires;

/// <summary>Everything the emission model reads from one wheel step. Patch weights are normalized and the water depth
/// is per unit weight, as in the solver's contact patch.</summary>
internal readonly ref struct TireEmissionInput
{
    public float Dt { get; init; }
    public float SlipPowerW { get; init; }
    public float LongitudinalSpeedMps { get; init; }
    public float LateralSpeedMps { get; init; }
    public float TreadSpeedMps { get; init; }
    public float SlipVelocityMps { get; init; }
    public float TreadTemperatureC { get; init; }
    public float AmbientC { get; init; }
    public float PatchLengthMeters { get; init; }
    public float PatchWidthMeters { get; init; }
    public Vector3 Forward { get; init; }
    public Vector3 Left { get; init; }
    public Vector3 Up { get; init; }
    /// <summary>Water depth of the wet tarmac profile: the minimum depth on a wet tarmac entry.</summary>
    public float WetTarmacDepthMeters { get; init; }
    public ReadOnlySpan<VehicleSimulator.TireSurface> Patch { get; init; }
}

/// <summary>Masses emitted since the last <see cref="TireEmissionModel.Reset"/>, kg.</summary>
internal readonly record struct TireEmissionTotals(
    double RubberSmokeKg, double SteamKg, double WaterSprayKg, double SoilDustKg, double SoilDebrisKg);

/// <summary>Output only: rubber smoke, steam, water spray, soil dust and debris emitted by each tyre from the
/// slip power, the tread temperature and the surface under the patch. Never feeds back into the forces.</summary>
internal sealed class TireEmissionModel
{
    public const float DefaultRubberEffusivity = 700f;
    public const float DefaultRubberAblationJPerKg = 4e6f;
    public const float DefaultWaterDensityKgPerM3 = 1000f;
    public const float DefaultRefillSeconds = 4f;
    public const float DefaultFlashOnC = 200f;
    public const float DefaultFlashFullC = 320f;
    public const float DefaultMaxContactSeconds = .2f;
    public const float DefaultDryDustDepthMeters = 2e-4f;
    public const float DefaultLiftRatio = .25f;
    private const float WaterSpecificHeat = 4186f, WaterBoilingC = 100f, WaterLatentHeat = 2.257e6f,
        WaterDiffusivity = 1.43e-7f;

    private enum Family : byte { Rubber, Soil }

    private readonly record struct SurfaceEmission(Family Kind, float Effusivity, float EnergyJPerKg,
        float DensityKgPerM3, float DepthMeters, float FineFraction);

    // Indexed by (int)SurfaceType: tarmac dry, tarmac wet, grass, gravel, sand, dirt, curb.
    private static readonly SurfaceEmission[] Surfaces =
    [
        new(Family.Rubber, 1300f, 0f, 0f, 0f, 0f),
        new(Family.Rubber, 1300f, 0f, 0f, 0f, 0f),
        new(Family.Soil, 1000f, 15000f, 900f, 5e-6f, .01f),
        new(Family.Soil, 700f, 5000f, 1600f, 5e-5f, .03f),
        new(Family.Soil, 500f, 3000f, 1550f, 5e-5f, .05f),
        new(Family.Soil, 900f, 8000f, 1400f, 3e-5f, .15f),
        new(Family.Rubber, 1500f, 0f, 0f, 0f, 0f),
    ];

    private readonly TireEmissionRates[] _rates = new TireEmissionRates[4];
    private readonly double[] _totals = new double[4 * 5];
    private readonly Vector3[] _ejection = new Vector3[4];
    private readonly SurfaceType[] _surface = new SurfaceType[4];
    private readonly bool[] _contact = new bool[4];

    public void Reset()
    {
        Array.Clear(_rates);
        Array.Clear(_totals);
        Array.Clear(_ejection);
        Array.Clear(_surface);
        Array.Clear(_contact);
    }

    internal void Save(ref StateWriter w)
    {
        w.WriteArray(_rates); w.WriteArray(_totals); w.WriteArray(_ejection); w.WriteArray(_surface); w.WriteArray(_contact);
    }

    internal void Load(ref StateReader r)
    {
        r.ReadArray(_rates); r.ReadArray(_totals); r.ReadArray(_ejection); r.ReadArray(_surface); r.ReadArray(_contact);
    }

    public TireEmissionRates Rates(int wheel) => _rates[wheel];

    public TireEmissionTotals Totals(int wheel)
    {
        int b = wheel * 5;
        return new(_totals[b], _totals[b + 1], _totals[b + 2], _totals[b + 3], _totals[b + 4]);
    }

    public Vector3 EjectionVelocityMps(int wheel) => _ejection[wheel];

    /// <summary>Published state of one wheel: cumulative masses, last ejection velocity, dominant surface, contact.</summary>
    public TireEmission Read(int wheel)
    {
        int b = wheel * 5;
        return new(_totals[b], _totals[b + 1], _totals[b + 2], _totals[b + 3], _totals[b + 4],
            _ejection[wheel], _surface[wheel], _contact[wheel]);
    }

    /// <summary>No contact: zero rates, totals untouched.</summary>
    public void NoContact(int wheel)
    {
        _rates[wheel] = default;
        _ejection[wheel] = default;
        _contact[wheel] = false;
    }

    public void Step(int wheel, in TireEmissionInput input)
    {
        float length = input.PatchLengthMeters, width = input.PatchWidthMeters;
        float power = MathF.Max(0f, input.SlipPowerW);
        float treadSpeed = MathF.Abs(input.TreadSpeedMps);
        float travel = MathF.Sqrt(input.LongitudinalSpeedMps * input.LongitudinalSpeedMps +
            input.LateralSpeedMps * input.LateralSpeedMps);
        float vaporEnergy = WaterSpecificHeat * MathF.Max(0f, WaterBoilingC - input.AmbientC) + WaterLatentHeat;
        float contactTime = MathF.Min(length / MathF.Max(treadSpeed, 1e-3f), DefaultMaxContactSeconds);
        float area = length * width;
        float smoke = 0f, steam = 0f, spray = 0f, dust = 0f, debris = 0f;
        float flash = 0f, rubberWeight = 0f, bestWeight = 0f;
        SurfaceType dominant = _surface[wheel];
        ReadOnlySpan<VehicleSimulator.TireSurface> patch = input.Patch;
        for (int i = 0; i < patch.Length && i < Surfaces.Length; i++)
        {
            float weight = patch[i].Weight;
            if (weight <= 0f) continue;
            if (weight > bestWeight) { bestWeight = weight; dominant = (SurfaceType)i; }
            SurfaceEmission surface = Surfaces[i];
            float depth = patch[i].WaterDepth;
            if (i == (int)SurfaceType.TarmacWet) depth = MathF.Max(depth, input.WetTarmacDepthMeters);
            float waterFlow = DefaultWaterDensityKgPerM3 * depth * width;
            if (surface.Kind == Family.Rubber)
            {
                float beta = DefaultRubberEffusivity / (DefaultRubberEffusivity + surface.Effusivity);
                float dryPower = power, vapor = 0f;
                if (depth > 0f)
                {
                    // The water under the patch first takes the slip power as sensible heat, up to boiling, in the layer the
                    // heat reaches while it crosses the patch: only the rest boils, within the water renewed under the patch.
                    float renewal = MathF.Max(travel, length / DefaultRefillSeconds);
                    float layer = MathF.Min(depth, .5f * MathF.Sqrt(MathF.PI * WaterDiffusivity * length / renewal));
                    float sensibleW = DefaultWaterDensityKgPerM3 * layer * width * renewal * WaterSpecificHeat *
                        MathF.Max(0f, WaterBoilingC - input.AmbientC);
                    float maxVapor = waterFlow * renewal;
                    vapor = Math.Clamp((power - sensibleW) / vaporEnergy, 0f, maxVapor);
                    spray += weight * MathF.Max(0f, waterFlow * travel - vapor);
                    dryPower = MathF.Max(0f, power - sensibleW - maxVapor * vaporEnergy);
                }
                float flashTemperature = input.TreadTemperatureC;
                if (dryPower > 0f)
                    flashTemperature += 2f * (beta * dryPower / area) * MathF.Sqrt(contactTime / MathF.PI) / DefaultRubberEffusivity;
                smoke += weight * Smoothstep(DefaultFlashOnC, DefaultFlashFullC, flashTemperature) *
                    beta * dryPower / DefaultRubberAblationJPerKg;
                steam += weight * vapor;
                flash += weight * flashTemperature;
                rubberWeight += weight;
            }
            else
            {
                float torn = power / surface.EnergyJPerKg + surface.DensityKgPerM3 * surface.DepthMeters * width * treadSpeed;
                float fine = surface.FineFraction > 0f ? surface.FineFraction * MathF.Exp(-depth / DefaultDryDustDepthMeters) : 0f;
                dust += weight * fine * torn;
                debris += weight * (1f - fine) * torn;
                if (depth > 0f) spray += weight * waterFlow * travel;
            }
        }
        float flashC = rubberWeight > 0f ? flash / rubberWeight : input.TreadTemperatureC;
        _surface[wheel] = dominant;
        _contact[wheel] = true;
        _rates[wheel] = new(smoke, steam, spray, dust, debris, flashC);
        _ejection[wheel] = -input.SlipVelocityMps * input.Forward + input.LateralSpeedMps * input.Left +
            DefaultLiftRatio * treadSpeed * input.Up;
        double dt = input.Dt;
        int b = wheel * 5;
        _totals[b] += smoke * dt;
        _totals[b + 1] += steam * dt;
        _totals[b + 2] += spray * dt;
        _totals[b + 3] += dust * dt;
        _totals[b + 4] += debris * dt;
    }

    private static float Smoothstep(float from, float to, float value)
    {
        float t = Math.Clamp((value - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
