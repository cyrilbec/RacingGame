using System.Numerics;
using RacingGame.Physics.Track;
using RacingGame.Physics.Surfaces;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private readonly float[] _sinkageMeters = new float[4];
    private readonly float[] _soilResistanceNewtons = new float[4];
    private bool _chassisSoilContact;

    /// <summary>Wavelength (m) of the longest wave of the asphalt profile; the other two are at 0,4 and 2,5 times this value.</summary>
    private const float RoadProfileWavelengthMeters = .9f;

    /// <summary>Static deflection of a wheel under a quarter of the car (m): the tyre alone, or the spring on a car without unsprung wheel.
    /// It converts the catalogue roughness, a relative load amplitude, into a height: <c>amplitude = roughness × Fz_static / k</c>.</summary>
    private float RoadStaticDeflection(int wheel)
    {
        float rate = _radialRate[wheel] > 0f ? _radialRate[wheel] : _specs.GetSuspension(wheel < 2).SpringRateNPerMeter;
        return rate > 0f ? .25f * _specs.MassKg * Gravity / rate : 0f;
    }

    /// <summary>Height of the road under the hub (m, zero mean) from the roughness of the surfaces of the patch and of the loose soil.
    /// It adds to the tyre deflection, so the bumps go through the tyre stiffness and damping and then the suspension: the profile
    /// injects no force of its own. The kerbs replace the asphalt profile by their own geometry.</summary>
    private float RoadProfileHeight(int wheel, Span<TireSurface> patch, Vector3 hub)
    {
        float staticDeflection = RoadStaticDeflection(wheel);
        if (!(staticDeflection > 0f)) return 0f;
        var (_, _, roughness) = SummarizePatch(patch);
        float height = 0f;
        // Le relief fin de la piste (road_profile.json) remplace la rugosité générique : elle n'est jamais comptée deux fois.
        roughness *= (1f - _wheelKerbCoverage[wheel]) * (1f - _wheelRoadProfileCoverage[wheel]);
        if (roughness > 0f) height = RoadProfileAt(hub, roughness * staticDeflection, RoadProfileWavelengthMeters);
        for (int i = (int)SurfaceType.Grass; i <= (int)SurfaceType.Dirt; i++)
        {
            float weight = patch[i].Weight;
            if (weight <= 0f) continue;
            ref readonly var soil = ref _surfaceCatalog.Get((SurfaceType)i);
            height += weight * SoilProfileAt(in soil, _sinkageMeters[wheel], hub, staticDeflection);
        }
        return height;
    }

    /// <summary>Deterministic height profile (m) of peak at most <paramref name="amplitudeMeters"/>: three waves of weights 0,5, 0,3 and
    /// 0,2, wavelengths 0,4, 1 and 2,5 times <paramref name="wavelengthMeters"/> in three directions, phases taken from the position.</summary>
    internal static float RoadProfileAt(Vector3 position, float amplitudeMeters, float wavelengthMeters)
    {
        if (!(amplitudeMeters > 0f) || !(wavelengthMeters > 0f)) return 0f;
        float k = 2f * MathF.PI / wavelengthMeters;
        float a = (position.X * .80f + position.Y * .60f) * k * 2.5f;
        float b = (position.X * .55f - position.Y * .83f) * k + 1.3f;
        float c = (position.X * -.28f + position.Y * .96f) * k * .4f + 2.9f;
        return amplitudeMeters * (.5f * MathF.Sin(a) + .3f * MathF.Sin(b) + .2f * MathF.Sin(c));
    }

    /// <summary>Height (m) of the loose-soil profile: the catalogue roughness and its relative amplitude on the static deflection,
    /// grown with the sinkage over the soil layer, along the wavelength of the soil. Nil on asphalt and without sinkage.</summary>
    internal static float SoilProfileAt(in OffTrackSurfaceSpec soil, float sinkage, Vector3 position, float staticDeflectionMeters)
    {
        if (soil.LayerDepthMeters <= 0f || soil.RoughnessWavelengthMeters <= 0f) return 0f;
        float depth = Math.Clamp(sinkage / soil.LayerDepthMeters, 0f, 1f);
        return RoadProfileAt(position, soil.Roughness * soil.RoughnessLoadAmplitude * depth * staticDeflectionMeters, soil.RoughnessWavelengthMeters);
    }

    private Vector2 StepSoil(int wheel, ReadOnlySpan<TireSurface> patch, float load,
        float longitudinalSpeed, float lateralSpeed, float slip, float dt)
    {
        float width = _specs.GetTireModel(wheel < 2).WidthMeters;
        float area = MathF.Max(1e-5f, width * 2f * _specs.ContactPatchHalfLengthMeters);
        float speed = float.Hypot(longitudinalSpeed, lateralSpeed);
        float target = 0f, decay = 0f, looseWeight = 0f;
        for (int i = (int)SurfaceType.Grass; i <= (int)SurfaceType.Dirt; i++)
        {
            float weight = patch[i].Weight;
            if (weight <= 0f) continue;
            ref readonly var soil = ref _surfaceCatalog.Get((SurfaceType)i);
            float modulus = soil.CohesiveModulus / width + soil.FrictionalModulus;
            float equilibrium = MathF.Pow(load / area / modulus, 1f / soil.SinkageExponent);
            equilibrium *= (1f + soil.SlipSinkageGain * MathF.Abs(slip)) / (1f + speed / soil.SpeedReliefMps);
            target += weight * MathF.Min(soil.LayerDepthMeters, equilibrium);
            decay += weight / soil.SinkTimeConstantSeconds;
            looseWeight += weight;
        }
        decay += MathF.Max(0f, 1f - looseWeight) / .1f;
        _sinkageMeters[wheel] = float.Lerp(target, _sinkageMeters[wheel], MathF.Exp(-decay * dt));
        float z = _sinkageMeters[wheel];
        float compaction = 0f, bulldozing = 0f;
        for (int i = (int)SurfaceType.Grass; i <= (int)SurfaceType.Dirt; i++)
        {
            float weight = patch[i].Weight;
            if (weight <= 0f) continue;
            ref readonly var soil = ref _surfaceCatalog.Get((SurfaceType)i);
            compaction += weight * width * (soil.CohesiveModulus / width + soil.FrictionalModulus) *
                MathF.Pow(z, soil.SinkageExponent + 1f) / (soil.SinkageExponent + 1f);
            // Passive push (Wong: 0.5·K_pγ·ρ·g·b·z²) plus the momentum flux of the soil the tire
            // displaces (ρ·b·z·v²), which dominates at speed and vanishes when crawling.
            bulldozing += weight * soil.SoilDensityKgM3 * width * z *
                (soil.BulldozingCoefficient * Gravity * z + soil.SoilInertiaCoefficient * speed * speed);
        }
        float directionX = longitudinalSpeed / MathF.Max(speed, .5f);
        float directionY = lateralSpeed / MathF.Max(speed, .5f);
        Vector2 resistance = new(-compaction * Math.Clamp(longitudinalSpeed / .5f, -1f, 1f) - bulldozing * directionX,
            -bulldozing * directionY);
        _soilResistanceNewtons[wheel] = resistance.Length();
        return resistance;
    }

    private float ChassisSurfaceFriction(in TrackSurfaceSample sample, float fallback)
    {
        float primary = _surfaceCatalog.Get(sample.Surface).LayerDepthMeters > 0f
            ? _surfaceCatalog.Get(sample.Surface).ChassisFriction : fallback;
        float secondary = _surfaceCatalog.Get(sample.SecondarySurface).LayerDepthMeters > 0f
            ? _surfaceCatalog.Get(sample.SecondarySurface).ChassisFriction : fallback;
        return float.Lerp(primary, secondary, Math.Clamp(sample.SecondarySurfaceWeight, 0f, 1f));
    }
}
