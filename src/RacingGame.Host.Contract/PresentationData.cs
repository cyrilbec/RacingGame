using System.Runtime.InteropServices;
using System.Numerics;

namespace RacingGame.Host;

/// <summary>Aspect sec de la scène capturé par le client au démarrage (soleil, ambiance, ciel, brouillard), couleurs linéaires.</summary>
public readonly record struct WeatherBaseCommand(float SunEnergy, float AmbientEnergy, float BackgroundEnergy, float SkyAffect,
    Vector4 AmbientColor, Vector4 FogColor);

/// <summary>Gomme peinte par <see cref="GameHost.PaintRubberFixture"/> : grille, taille et pixels de la texture repliée, version.</summary>
public sealed record RubberFixture(int StationCells, int LateralCells, float HalfWidthMeters, int Width, int Height, byte[] Pixels, int Version,
    bool HasDebris);

/// <summary>Eau publiée par <see cref="GameHost.PublishWaterFixture"/> : ciel, intensité, profondeur hors piste, texture repliée, version, point le plus creux (station, décalage en m, octet R8).</summary>
public sealed record WaterFixture(float CloudCover01, float Intensity, float OffRoadDepthMeters, int Width, int Height, byte[] Pixels, int Version,
    float DeepestStationMeters, float DeepestOffsetMeters, byte DeepestR8)
{
    /// <summary>Aspect de la scène pour ce ciel, cette pluie et ce sol (base de <c>SetWeatherBase</c>).</summary>
    public WeatherLookView Look { get; init; }
}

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

/// <summary>Voiture retenue pour le souffle de la végétation (contrat-souffle.md) : repère du moteur.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct WakeCar
{
    /// <summary>Position de la voiture.</summary>
    public Vector3 Position;
    /// <summary>Vitesse (m/s).</summary>
    public float Speed;
    /// <summary>Direction unitaire de la vitesse (le client l'aplatit sur le sol).</summary>
    public Vector3 Direction;
}
