namespace RacingGame.Host;

/// <summary>
/// Fabrique du launcher, portée par la même racine de composition que <see cref="IHostFactory"/> (le launcher convertit la fabrique chargée) ;
/// invisible des clients.
/// </summary>
public interface ILauncherFactory
{
    /// <summary>Services du launcher (chemins, ouverture d'un moteur, lancement) : sans partie.</summary>
    ILauncherServices Launcher { get; }
    /// <summary>Accès aux magasins JSON d'un dossier utilisateur, avant toute partie.</summary>
    IHostSettings Settings(string userDataDirectory);
    IHostCatalog Catalog { get; }
    IHostReplays Replays { get; }
    IHostUserData UserData { get; }
}

/// <summary>Réglages et menus : magasins du dossier utilisateur et réglages du véhicule chargé.</summary>
public interface IHostSettings : IHostRenderSettings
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
    bool SetRenderQuality(HostRenderQuality quality);
    bool SetDisplayMode(HostDisplayMode mode);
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

/// <summary>Verdict et lecture d'un rejeu : en-tête, empreintes et compatibilité.</summary>
public interface IHostReplays
{
    /// <summary>Ne lève jamais pour un fichier ou un package invalide : le message d'erreur est rendu à l'appelant.</summary>
    bool TryPrepare(IContentSource content, string path, string diskPath, out HostReplayPlayback? playback, out string error);
}

/// <summary>Dossier utilisateur d'un moteur : chemin, migration et options du menu.</summary>
public interface IHostUserData
{
    string UserDataDirectory(HostEngine engine);
    /// <summary>Copie les fichiers manquants d'un ancien dossier ; rend le nombre de fichiers copiés.</summary>
    int CopyMissing(string legacyDirectory, string userDataDirectory);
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
