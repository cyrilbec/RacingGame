using System.Numerics;
using RacingGame.Host.Presentation;

namespace RacingGame.Host;

/// <summary>
/// Services de présentation sans état partagé : objets de logique créés une fois par véhicule (une interface par objet) et fonctions
/// pures appelées au chargement ou une fois par image. Les tirages par élément (hachage de dispersion) ne passent pas par ici.
/// </summary>
public interface IPresentationServices
{
    bool TryGetDashboardSignalIndex(string name, out int index);

    (Vector3 Hood, Vector3 Rear) ComputeCameraAnchors(float frontAxleOffsetMeters, float wheelbaseMeters, float wheelRadiusMeters, float centerOfMassHeightMeters,
        float staticSagMeters, float centerOfMassLateralOffsetMeters, Vector3 minMeters, Vector3 maxMeters);
    int SelectWakeCars(in FrameView view, Span<WakeCar> output);
    WeatherLookView ComputeWeatherLook(in WeatherBaseCommand dry, float clouds, float rain, float ground);
    bool TryMeasureTire(ReadOnlySpan<Vector3> pointsAfd, out float outer, out float rim, out float half);
    /// <summary>Tirage stable dans [0, 1[ attaché à une cellule (herbe, gomme) ; appelé par cellule au chargement, sans allocation.</summary>
    float ScatterUnit(int x, int z, int salt);
    /// <summary>Conversion ISO 8855 vers le repère du moteur Godot (positions et rotations).</summary>
    /// <summary>Direction ISO 8855 exprimée dans le repère du moteur donné (sans échelle).</summary>
    Vector3 ToEngineDirection(HostEngine engine, Vector3 iso);
    Vector3 ToGodotPosition(Vector3 iso);
    Vector3 ToIsoPosition(Vector3 godot);
    Quaternion ToGodotRotation(Quaternion iso);
    ulong HashChunk(ReadOnlySpan<byte> rgb, int first, int end, int lateralCells, int width);
    byte[] BuildVergeMap(ReadOnlySpan<float> triangles, Vector2 origin);
}
