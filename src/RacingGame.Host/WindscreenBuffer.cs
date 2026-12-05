using System.Numerics;
using System.Runtime.InteropServices;
using RacingGame.Host.Presentation;
using RacingGame.Physics.Presentation;

namespace RacingGame.Host;

/// <summary>Un balai dans le repère de la vitre : pivot (m), direction du bras modélisé (angle 0) et sens des angles croissants (+1 ou -1).</summary>
public readonly record struct WindscreenBladeFrame(Vector2 PivotGlassMeters, Vector2 ZeroDirectionGlass, float Sense);

/// <summary>
/// Pare-brise lu par le client sur son modèle : rectangle [0 ; W] x [0 ; H] (origine en bas à gauche, y vers le haut de la pente),
/// inclinaison au-dessus de l'horizontale, balais dans l'ordre de <c>visual.wipers</c> (aucun, ou tous).
/// </summary>
public sealed record WindscreenFrame(float WidthMeters, float HeightMeters, float InclinationRad, IReadOnlyList<WindscreenBladeFrame> Blades);

/// <summary>Goutte posée sur le pare-brise : centre dans le repère de la vitre (m) et rayon de contact (m).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct WindscreenDropView
{
    public float X, Y, RadiusMeters;
}

/// <summary>
/// Eau du pare-brise d'un client qui ne fait pas tourner <see cref="WindscreenWater"/> lui-même : l'hôte l'avance au temps de
/// présentation (comme <c>WindscreenRain</c> du client Godot) et publie les gouttes et le film. Existe après
/// <see cref="HostCommands.SetWindscreen"/> ; aucune allocation par image.
/// </summary>
public sealed class WindscreenBuffer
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

    internal void Reset()
    {
        _water.Reset();
        _count = 0;
        Wet = false;
        Array.Clear(_film);
    }

    internal void Step(float dt, float rainRateMmPerH, float sprayKgPerM2PerS, in WipersView wipers, VehicleBodyMotion motion)
    {
        if (!(dt > 0f)) return;
        for (int i = 0; i < _rest.Length; i++)
            _angles[i] = _rest[i] + (i < wipers.BladeCount ? wipers.YawRad[i] + wipers.DriveAnglesRad[i] : 0f);
        // Air relatif au véhicule, repère de la caisse : l'opposé du mouvement (vent nul, comme le client Godot).
        Vector3 air = -motion.Velocity;
        Vector3 force = motion.IsValid ? motion.SpecificForce : new Vector3(0f, 0f, 9.80665f);
        _water.Step(dt, rainRateMmPerH, in air, in force, _angles, _sweepMin, _sweepMax, sprayKgPerM2PerS);
        WindscreenDrops drops = _water.Drops!;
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
