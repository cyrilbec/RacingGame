using System.Numerics;
using RacingGame.Host.Presentation;

namespace RacingGame.Host;

/// <summary>Verdict et lecture d'un rejeu : en-tête, empreintes et compatibilité.</summary>
public interface IHostReplays
{
    /// <summary>Ne lève jamais pour un fichier ou un package invalide : le message d'erreur est rendu à l'appelant.</summary>
    bool TryPrepare(IContentSource content, string path, string diskPath, out HostReplayPlayback? playback, out string error);
}

/// <summary>Dossier utilisateur : chemins, migration, magasin de réglages et options du menu.</summary>
public interface IHostUserData
{
    string UserDataDirectory(HostEngine engine);
    string? ResolveContentRoot(string? explicitRoot);
    /// <summary>Copie les fichiers manquants d'un ancien dossier ; rend le nombre de fichiers copiés.</summary>
    int CopyMissing(string legacyDirectory, string userDataDirectory);
    /// <summary>Accès aux magasins JSON d'un dossier, avant toute partie.</summary>
    IHostSettings OpenSettings(string userDataDirectory);
    /// <summary>Contenu d'un dossier du disque (le client y lit ses données hors ressources du moteur).</summary>
    IContentSource OpenDiskContent(string root, string userDataDirectory, HostEngine engine);
    /// <summary>
    /// Requête de session du démarrage sans menu : celle de <c>--session &lt;chemin&gt;</c> dans <paramref name="userArguments"/>, sinon la dernière
    /// partie du dossier utilisateur, sinon celle des options par défaut.
    /// </summary>
    /// <exception cref="InvalidDataException">Requête illisible.</exception>
    [NativeExport("rg_session_resolve")]
    SessionStart LoadSessionRequest(IContentSource content, IReadOnlyList<string> userArguments);
    /// <summary>Options du menu : le jeu est seul écrivain tant qu'il tourne (verrou du dossier).</summary>
    IHostMenuOptions OpenMenu(IContentSource content, nint window);
}

/// <summary>Options du menu ouvertes sur un moteur ; à libérer avant de lancer la partie.</summary>
public interface IHostMenuOptions : IDisposable
{
    IReadOnlyList<OptionDescriptor> Descriptors { get; }
    OptionState GetState(string id);
    OptionSetResult Set(string id, OptionValue value);
    /// <summary>Construit la requête de partie décrite par les options et l'écrit dans le dossier utilisateur.</summary>
    /// <exception cref="IOException">Écriture impossible.</exception>
    SessionStart SaveSessionRequest();
    void Flush();
}

public interface IKeychainDynamics
{
    IReadOnlyList<KeychainPlane> Planes { get; }
    IReadOnlyList<KeychainBox> Boxes { get; }
    Vector3 PositionMeters { get; }
    Vector3 VelocityMps { get; }
    float TwistRad { get; }
    float DistanceMeters { get; }
    Vector3 Direction { get; }
    float Slackness { get; }
    bool IsTaut { get; }
    float Squash { get; }
    float LengthMeters { get; }
    void Reset();
    void Step(float dt, Vector3 specificForce);
}

public interface IDriverBodyDynamics
{
    Vector3 HeadOffsetMeters { get; }
    Vector3 HeadAnglesRad { get; }
    Vector3 TorsoOffsetMeters { get; }
    void Reset();
    void Step(float deltaSeconds, Vector3 specificForceMps2);
}

public interface IWindowNetDynamics
{
    Vector3 CenterOffsetMeters { get; }
    float Ripple { get; }
    void Reset();
    void Step(float deltaSeconds, Vector3 specificForceMps2);
}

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
    IKeychainDynamics CreateKeychain(KeychainPendulumSettings? settings, IReadOnlyList<KeychainPlane>? planes, IReadOnlyList<KeychainBox>? boxes);
    /// <summary>Base du repère de torsion d'une direction de chaîne (tirée de <c>KeychainPendulumDynamics.TwistFrame</c>).</summary>
    (Vector3 E1, Vector3 E2) KeychainTwistFrame(Vector3 direction);
    IDriverBodyDynamics CreateDriverBody();
    IWindowNetDynamics CreateWindowNet();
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
