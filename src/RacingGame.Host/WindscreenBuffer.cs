using System.Numerics;
using System.Runtime.InteropServices;
using RacingGame.Host.Presentation;
using RacingGame.Physics.Presentation;

namespace RacingGame.Host;

/// <summary>
/// Eau du pare-brise : l'hôte l'avance au temps de présentation et publie les gouttes, le film et les couvertures. Existe après
/// <see cref="HostCommands.SetWindscreen"/> ; aucune allocation par image.
/// </summary>
public sealed class WindscreenBuffer : IWindscreenBuffer
{
    private const int MaxBlades = 4;
    private const double DryVolumeM3 = 1e-9;
    /// <summary>Rayon intérieur de la zone essuyée, en part du rayon du balai (WindscreenRain.cs).</summary>
    private const float InnerRadiusShare = .25f;

    private readonly WindscreenWater _water;
    private readonly WindscreenDropView[] _drops;
    private readonly float[] _film;
    private readonly float[] _rest;
    private readonly float[] _angles;
    private readonly float _sweepMin, _sweepMax;
    private readonly int _sectors;
    private int _count;

    internal WindscreenBuffer(WindscreenFrame frame, WipersInfo? wipers)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(frame.Blades);
        if (!Positive(frame.WidthMeters) || !Positive(frame.HeightMeters)) throw new ArgumentException("pare-brise : dimensions non positives ou non finies.");
        if (!float.IsFinite(frame.InclinationRad)) throw new ArgumentException("pare-brise : inclinaison non finie.");
        int declared = Math.Min(wipers?.Blades.Count ?? 0, MaxBlades);
        int blades = frame.Blades.Count;
        if (blades != 0 && blades != declared) throw new ArgumentException($"pare-brise : {blades} balai(s) (attendu 0 ou {declared}).");
        WindscreenBladeGeometry[] geometry = new WindscreenBladeGeometry[blades];
        _rest = new float[blades];
        float lo = float.MaxValue, hi = float.MinValue;
        for (int i = 0; i < blades; i++)
        {
            WindscreenBladeFrame blade = frame.Blades[i];
            if (!Finite(blade.PivotGlassMeters) || !Finite(blade.ZeroDirectionGlass) || !(blade.ZeroDirectionGlass.LengthSquared() > 1e-12f)
                || !(MathF.Abs(blade.Sense) == 1f))
                throw new ArgumentException($"pare-brise : balai {i} invalide.");
            WiperBladeInfo info = wipers!.Blades[i];
            geometry[i] = new WindscreenBladeGeometry(blade.PivotGlassMeters, Vector2.Normalize(blade.ZeroDirectionGlass), blade.Sense,
                InnerRadiusShare * info.RadiusMeters, info.RadiusMeters);
            _rest[i] = info.RestAngleDeg * MathF.PI / 180f;
            float end = (info.RestAngleDeg + info.SweepAngleDeg) * MathF.PI / 180f;
            lo = MathF.Min(lo, MathF.Min(_rest[i], end));
            hi = MathF.Max(hi, MathF.Max(_rest[i], end));
        }
        (_sweepMin, _sweepMax) = blades > 0 ? (lo, hi) : (0f, 1f);
        _angles = new float[Math.Max(blades, 1)];
        WindscreenWaterSpecs specs = new() { InclinationRad = frame.InclinationRad };
        WindscreenGlass glass = new()
        {
            WidthMeters = frame.WidthMeters, HeightMeters = frame.HeightMeters, InclinationRad = specs.InclinationRad, Blades = geometry,
        };
        WindscreenDropSpecs drops = new();
        _water = new WindscreenWater(specs, Math.Max(blades, 1), glass, drops);
        _sectors = specs.SectorsPerBlade;
        WidthMeters = frame.WidthMeters;
        HeightMeters = frame.HeightMeters;
        FilmCellsX = drops.FilmCellsX;
        FilmCellsY = drops.FilmCellsY;
        _drops = new WindscreenDropView[drops.Capacity];
        _film = new float[FilmCellsX * FilmCellsY];
    }

    public float WidthMeters { get; }
    public float HeightMeters { get; }
    public int FilmCellsX { get; }
    public int FilmCellsY { get; }
    /// <summary>La vitre porte de l'eau : sinon rien à dessiner.</summary>
    public bool Wet { get; private set; }
    public ReadOnlySpan<WindscreenDropView> Drops => _drops.AsSpan(0, _count);
    /// <summary>Épaisseur du film (µm), <see cref="FilmCellsX"/> x <see cref="FilmCellsY"/>, première rangée en haut de la vitre.</summary>
    public ReadOnlySpan<float> FilmMicrometers => _film;
    public float SweptCoverage { get; private set; }
    public float UnsweptCoverage { get; private set; }
    public float FilmVolumeM3 { get; private set; }

    internal void Reset()
    {
        _water.Reset();
        _count = 0;
        Wet = false;
        SweptCoverage = UnsweptCoverage = FilmVolumeM3 = 0f;
        Array.Clear(_film);
    }

    internal void Step(float dt, float rainRateMmPerH, float sprayKgPerM2PerS, in WipersView wipers, VehicleBodyMotion motion)
    {
        if (!(dt > 0f)) return;
        // Air relatif au véhicule, repère de la caisse : l'opposé du mouvement (vent nul).
        Vector3 force = motion.IsValid ? motion.SpecificForce : new Vector3(0f, 0f, 9.80665f);
        Advance(dt, rainRateMmPerH, sprayKgPerM2PerS, in wipers, -motion.Velocity, force);
        Publish();
    }

    /// <summary>Un pas de l'eau sous un air et une force spécifique donnés, sans publication (<see cref="Publish"/>).</summary>
    internal void Advance(float dt, float rainRateMmPerH, float sprayKgPerM2PerS, in WipersView wipers, Vector3 air, Vector3 force)
    {
        for (int i = 0; i < _rest.Length; i++)
            _angles[i] = _rest[i] + (i < wipers.BladeCount ? wipers.YawRad[i] + wipers.DriveAnglesRad[i] : 0f);
        _water.Step(dt, rainRateMmPerH, in air, in force, _angles, _sweepMin, _sweepMax, sprayKgPerM2PerS);
    }

    /// <summary>Recopie l'état de l'eau dans les tampons lus par le client.</summary>
    internal void Publish()
    {
        WindscreenDrops drops = _water.Drops!;
        float swept = 0f;
        for (int blade = 0; blade < _rest.Length; blade++)
            foreach (float coverage in _water.Coverage(blade)) swept += coverage;
        SweptCoverage = _rest.Length > 0 ? swept / (_rest.Length * _sectors) : 0f;
        UnsweptCoverage = _water.UnsweptCoverage;
        FilmVolumeM3 = (float)drops.Film.Volume();
        Wet = drops.Count > 0 || drops.Film.Volume() >= DryVolumeM3;
        _count = Math.Min(drops.Count, _drops.Length);
        ReadOnlySpan<float> x = drops.X, y = drops.Y, radius = drops.ContactRadius;
        for (int i = 0; i < _count; i++) _drops[i] = new WindscreenDropView { X = x[i], Y = y[i], RadiusMeters = radius[i] };
        ReadOnlySpan<float> thickness = drops.Film.Thickness;
        for (int j = 0; j < FilmCellsY; j++)
        {
            int source = (FilmCellsY - 1 - j) * FilmCellsX, target = j * FilmCellsX;
            for (int i = 0; i < FilmCellsX; i++) _film[target + i] = thickness[source + i] * 1e6f;
        }
    }

    private static bool Positive(float v) => float.IsFinite(v) && v > 1e-4f;
    private static bool Finite(Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);
}
