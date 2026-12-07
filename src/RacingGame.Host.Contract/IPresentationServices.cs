using System.Numerics;
using RacingGame.Host.Presentation;

namespace RacingGame.Host;

/// <summary>Gouttes du pare-brise d'une eau simulée par le client (vues par <c>ReadOnlySpan</c>).</summary>
public interface IWindscreenDrops
{
    int Count { get; }
    ReadOnlySpan<float> X { get; }
    ReadOnlySpan<float> Y { get; }
    ReadOnlySpan<float> ContactRadius { get; }
    /// <summary>Épaisseur du film, une cellule par élément (première rangée en haut de la vitre).</summary>
    ReadOnlySpan<float> FilmThickness { get; }
    /// <summary>Volume d'eau du film (m³).</summary>
    double FilmVolume();
}

public interface IWindscreenWater
{
    IWindscreenDrops Drops { get; }
    void Reset();
    void Step(float dt, float rainRateMmPerH, in Vector3 airVelocityBodyMps, in Vector3 specificForceBodyMps2,
        ReadOnlySpan<float> bladeAnglesRad, float sweepMinRad, float sweepMaxRad, float sprayKgPerM2PerS);
    ReadOnlySpan<float> Coverage(int blade);
    float UnsweptCoverage { get; }
}

public interface IDashboardLights
{
    IReadOnlyList<string> Nodes { get; }
    ReadOnlySpan<LedState> States { get; }
    void Reset();
    ReadOnlySpan<LedState> Update(ReadOnlySpan<float> values, ulong availableMask, double timeSeconds);
}

public interface IDashboardRehearsal
{
    DashboardScreenView Present(in DashboardView signals, in StageView stage, int page, double deltaSeconds, Vector4? temperatureC, Vector4? pressureBar,
        Vector4? brakeTemperatureC, Vector4? optimalTemperatureC);
}

public interface IWiperRehearsal
{
    bool IsParked { get; }
    float DriveAngleRad(int blade);
    void Step(float seconds, int mode, bool sweepFirst, Vector3 air, Vector3 gravity);
    WipersView View();
    WipersView Settle(Vector3 air, Vector3 specificForce, float seconds);
}

/// <summary>
/// Services de présentation sans état partagé : objets de logique créés une fois par véhicule (une interface par objet) et fonctions
/// pures appelées au chargement ou une fois par image. Les tirages par élément (hachage de dispersion) ne passent pas par ici.
/// </summary>
public interface IPresentationServices
{
    IWindscreenWater CreateWindscreenWater(WindscreenWaterSpecs specs, int bladeCount, WindscreenGlass glass, WindscreenDropSpecs dropSpecs);
    IDashboardLights CreateDashboardLights(DashboardLightsConfiguration configuration);
    IDashboardRehearsal CreateDashboardRehearsal(DashboardDisplayInfo? display, float idleRpm, float redlineRpm, float waterAlarmC, float oilAlarmC,
        float fuelDensityKgPerLiter, float pitLimitKph, IReadOnlyList<string> engineMapNames);
    /// <summary>Voyants déclarés par le manifeste d'un véhicule (chemin relatif au contenu) ; nul sans voyants.</summary>
    DashboardLightsConfiguration? ReadDashboardLights(IContentSource content, string manifestPath);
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
