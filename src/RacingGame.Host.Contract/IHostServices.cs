using System.Numerics;

namespace RacingGame.Host;

/// <summary>Lit l'état d'une touche physique (code du moteur) ; appelée par l'hôte quand le clavier ne remonte que des appuis.</summary>
public delegate bool HostKeyState(int physicalKeycode);

/// <summary>Reçoit les messages de journal de l'hôte.</summary>
public delegate void HostLogSink(HostLogLevel level, string message);

/// <summary>Géométrie des essuie-glaces relevée sur le modèle ; nulle si le modèle n'est pas encore chargé.</summary>
public delegate WiperGeometry? HostWiperGeometrySource();

/// <summary>Position de l'œil de la caméra capot en repère caisse ISO ; nulle si indisponible.</summary>
public delegate Vector3? HostHoodMountSource();

/// <summary>Rappels du client vers l'hôte, fixés une fois à la création de la partie (hors du contrat de cadence : jamais par image sauf <see cref="IsKeyDown"/>).</summary>
public readonly record struct HostCallbacks(HostKeyState? IsKeyDown = null, HostLogSink? Log = null,
    HostWiperGeometrySource? WiperGeometry = null, HostHoodMountSource? HoodMount = null);

/// <summary>Fabrique de l'hôte : le client ne construit aucun type de l'hôte, il reçoit une fabrique (racine de composition).</summary>
public interface IHostFactory
{
    [NativeExport("rg_host_create")]
    IHostServices Open(in HostLaunch launch);
    /// <summary>Services sans partie : disponibles avant <see cref="Open"/> (chemins du dossier utilisateur, première composition).</summary>
    IHostReplays Replays { get; }
    [NativeExport("rg_session_resolve")]
    IHostUserData UserData { get; }
    IPresentationServices Presentation { get; }
    /// <summary>Descriptions statiques et diagnostics, sans partie.</summary>
    [NativeExport("rg_content_describe_stage")]
    IHostDescriptions Descriptions { get; }
    /// <summary>Services du launcher (chemins, ouverture d'un moteur, lancement) : sans partie.</summary>
    ILauncherServices Launcher { get; }
}

/// <summary>Description statique d'une spéciale ou d'un véhicule lue sans partie, et empreinte du solveur (exports de description, outils).</summary>
public interface IHostDescriptions
{
    /// <exception cref="InvalidDataException">Contenu illisible.</exception>
    [NativeExport("rg_content_describe_stage")]
    StageSceneInfo Stage(IContentSource content, string stageId);
    /// <exception cref="InvalidDataException">Contenu illisible.</exception>
    [NativeExport("rg_content_describe_vehicle")]
    VehicleSceneInfo Vehicle(IContentSource content, string vehicleId);
    /// <summary>Nom de la famille de matériaux (minuscules, sans accent) ; ce que lit <c>materials_look.json</c>.</summary>
    [NativeExport("rg_content_describe_stage")]
    string FamilyName(int family);
    /// <summary>Empreinte du solveur : session sans adversaire ni audio avancée de <paramref name="steps"/> pas sous un pilote scripté.</summary>
    [NativeExport("rg_diag_solver_hash")]
    ulong SolverHash(IContentSource content, string vehicleId, string stageId, int steps);
}

/// <summary>Services de l'hôte ouverts pour un processus : parties, réglages, catalogues.</summary>
public interface IHostServices : IDisposable
{
    /// <summary>Crée et compose une partie.</summary>
    [NativeExport("rg_host_create")]
    IGameSession CreateSession(in SessionStart start, in HostCallbacks callbacks);
    IHostSettings Settings { get; }
    IHostCatalog Catalog { get; }
    IHostReplays Replays { get; }
    IHostUserData UserData { get; }
    IPresentationServices Presentation { get; }
}

/// <summary>Réglages et menus : magasins du dossier utilisateur et réglages du véhicule chargé.</summary>
public interface IHostSettings
{
    // Valeurs par défaut et tables constantes.
    IReadOnlyList<double> WeatherScales { get; }
    int InitialWaterCount { get; }
    WeatherSettingsView DefaultWeather { get; }
    SimulationSettingsView DefaultSimulation { get; }
    HostRenderQuality DefaultRenderQuality { get; }
    HostDisplayMode DefaultDisplayMode { get; }

    // Magasins JSON.
    WeatherSettingsView Weather { get; }
    bool SetWeather(WeatherSettingsView view);
    HostConditions Conditions(string? compound);
    float RubberLevel(string stageId);
    bool SetRubberLevel(string stageId, float level);
    SimulationSettingsView Simulation { get; }
    bool SetSimulationRate(int frequencyHz);

    // Rendu.
    bool HasRenderFile { get; }
    [NativeExport("rg_host_render_quality")]
    HostRenderQuality RenderQuality { get; }
    [NativeExport("rg_host_display_mode")]
    HostDisplayMode DisplayMode { get; }
    bool SetRenderQuality(HostRenderQuality quality);
    bool SetDisplayMode(HostDisplayMode mode);
    [NativeExport("rg_host_render_effects")]
    int RenderEffects { get; }
    [NativeExport("rg_host_render_effects")]
    bool IsRenderEffectEnabled(HostRenderEffect effect);
    bool SetRenderEffect(HostRenderEffect effect, bool enabled);
    void ImportRenderQuality(HostRenderQuality quality);

    // Importation des anciens réglages.
    bool HasSimulationFile { get; }
    bool HasWeatherFile { get; }
    bool HasRubberFile { get; }
    void ImportSimulation(SimulationSettingsView view);
    void ImportWeather(WeatherSettingsView view);
    void ImportRubber(IReadOnlyDictionary<string, float> levels);

    // Réglages du véhicule chargé (partie ouverte).
    UserSettingsView Vehicle { get; }
    bool CenterMirrorAdjustable { get; set; }
    /// <summary>Augmente quand le champ de vision intérieur, le siège, les rétroviseurs ou le mouvement de vue changent ; le client relit <see cref="Vehicle"/>.</summary>
    int VehicleRevision { get; }
    void SetInteriorFov(float degrees);
    void ResetFov();
    void ResetSeat();
    void SetHoodFov(float degrees);
    void SetAbsLevel(int level);
    void SetTcLevel(int level);
    void SetBrakeBiasOffset(float offsetPercent);
    void SetThrottleLevel(int level);
    void SetEngineMap(int index);
    void SetViewMotion(float percent);
    void SetDamageMode(HostDamageMode mode);
    void SetMirror(HostMirror mirror, float yawDegrees, float pitchDegrees);
    void SetMirrorCustom(HostMirror mirror, bool custom);
    void ResetMirrors();
    /// <summary>Écrit les changements en attente puis relit les réglages du véhicule sur le disque.</summary>
    void ReloadVehicleSettings();
}

/// <summary>Catalogues du menu : véhicules, spéciales, emplacement visuel d'une spéciale.</summary>
public interface IHostCatalog
{
    IReadOnlyList<VehicleOption> Vehicles(IContentSource content);
    IReadOnlyList<StageOption> Stages(IContentSource content);
    StageVisualLocation StageVisual(IContentSource content, string id);
}
