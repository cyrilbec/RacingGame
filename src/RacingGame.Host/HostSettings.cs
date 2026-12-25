using RacingGame.Audio;
using RacingGame.Controls;
using RacingGame.Frontend.Settings;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session.Replay;

namespace RacingGame.Host;

/// <summary>Jumelle de <c>RubberLevelSettingsStore</c> (<c>rubber-levels.json</c>) : niveau de gomme par spéciale.</summary>
public sealed record RubberSettingsView(IReadOnlyDictionary<string, float> Levels)
{
    public float Get(string stageId) => Levels.TryGetValue(stageId, out float level) ? level : 0f;
}

/// <summary>
/// Réglages et menus : façade mince sur <c>VehicleSettingsSession</c> (réglages par véhicule) et sur les magasins
/// JSON de <c>RacingGame.Frontend.Settings</c> (météo, gomme, simulation). Aucune règle propre ; thread du moteur uniquement.
/// <see cref="Open"/> donne l'accès aux seuls magasins JSON (menu, avant toute session) ; <see cref="GameHost.Settings"/> y ajoute les
/// réglages du véhicule chargé.
/// </summary>
public sealed partial class HostSettings : IHostSettings
{
    private readonly string _directory;
    private readonly HostEngine _engine;
    private int _vehicleRevision;
    private readonly VehicleSettingsSession? _cockpit;
    private WeatherSettings? _weather;
    private TimeSettingsFile? _time;
    private AudioSettings? _audio;
    private OutputSettings? _outputs;
    private RubberLevelSettingsStore? _rubber;

    internal HostSettings(string directory, VehicleSettingsSession? cockpit, HostEngine engine = HostEngine.Godot)
    {
        _directory = directory;
        _engine = engine;
        _cockpit = cockpit;
        if (cockpit is not null) cockpit.CameraSettingsChanged += () => _vehicleRevision++;
    }

    /// <summary>
    /// Accès aux magasins JSON du dossier utilisateur ; les réglages du véhicule ne sont pas disponibles. Le moteur décide les
    /// préréglages de <see cref="EffectiveRenderSetting"/>.
    /// </summary>
    public static HostSettings Open(string userDataDirectory, HostEngine engine = HostEngine.Godot) => new(userDataDirectory, null, engine);

    // Météo et gomme du menu.

    /// <summary>Accélérations proposées par le menu.</summary>
    public static IReadOnlyList<double> WeatherScales => WeatherSettings.Scales;

    /// <summary>Nombre d'états initiaux de l'eau proposés par le menu.</summary>
    public static int InitialWaterCount => WeatherSettings.InitialWaters.Length;

    public static WeatherSettingsView DefaultWeather { get; } = ViewOf(WeatherSettings.Default);

    public static SimulationSettingsView DefaultSimulation { get; } = ViewOf(SimulationSettings.Default);

    /// <summary>Réglages audio de l'utilisateur (<c>audio.json</c>), chargés à la première lecture.</summary>
    public AudioSettings Audio => _audio ??= AudioSettings.Load(_directory);

    /// <summary>Sorties de ressenti de l'utilisateur (<c>outputs.json</c>) : télémétrie sortante et canal tactile, éteints par défaut.</summary>
    public OutputSettings Outputs => _outputs ??= OutputSettings.Load(_directory);

    /// <summary>Normalise et enregistre ; faux si le fichier n'a pas pu être écrit.</summary>
    internal bool SetOutputs(Func<OutputSettings, OutputSettings> change)
    {
        _outputs = change(Outputs).Normalized();
        return _outputs.Save(_directory);
    }

    /// <summary>Enregistre le volume des sons de conduite synthétisés (dB, borné à [-24, +6]) ; faux si le fichier n'a pas pu être écrit.</summary>
    internal bool SetDrivingSoundVolume(float decibels)
    {
        _audio = (_audio ??= AudioSettings.Load(_directory)) with { DrivingSoundVolumeDb = decibels };
        _audio = _audio.Normalized();
        return _audio.Save(_directory);
    }

    /// <summary>Choisit le moteur synthétisé ou la banque FMOD ; faux si le fichier n'a pas pu être écrit.</summary>
    internal bool SetSynthEngine(bool enabled)
    {
        _audio = (_audio ??= AudioSettings.Load(_directory)) with { SynthEngine = enabled };
        return _audio.Save(_directory);
    }

    /// <summary>Casque, haut-parleurs ou choix automatique ; faux si le fichier n'a pas pu être écrit.</summary>
    internal bool SetSoundOutput(SoundOutput output)
    {
        _audio = ((_audio ??= AudioSettings.Load(_directory)) with { Output = output }).Normalized();
        return _audio.Save(_directory);
    }

    public WeatherSettingsView Weather => ViewOf(_weather ??= WeatherSettings.Load(_directory));

    /// <summary>Normalise et enregistre ; faux si le fichier n'a pas pu être écrit.</summary>
    public bool SetWeather(WeatherSettingsView view)
    {
        _weather = new WeatherSettings
        {
            Preset = view.Preset, Intensity = view.Intensity, Seed = view.Seed, ScaleIndex = view.ScaleIndex,
            InitialIndex = view.InitialIndex, Compound = view.Compound, Wind = view.Wind, WindDirection = view.WindDirection, WindCar = view.WindCar,
            Temperature = view.Temperature, ClimateProposal = view.ClimateProposal, TireBlanketC = view.TireBlanketC,
        }.Normalized();
        return _weather.Save(_directory);
    }

    /// <summary>Conditions d'une session avec les choix en cours et le composé déjà validé par le menu.</summary>
    public HostConditions Conditions(string? compound)
    {
        WeatherSettings s = _weather ??= WeatherSettings.Load(_directory);
        return new((HostWeatherPreset)s.Preset, s.Intensity, (uint)s.Seed, WeatherSettings.Scales[s.ScaleIndex],
            (HostInitialWater)WeatherSettings.InitialWaters[s.InitialIndex], compound)
        {
            Wind = new HostWind((HostWindMode)s.Wind, s.WindDirection, (uint)s.Seed, s.WindCar),
            AirTemperatureC = s.Temperature,
            TireBlanketC = s.TireBlanketC,
        };
    }

    public static TimeSettings DefaultTime { get; } = ViewOf(TimeSettingsFile.Default);

    public TimeSettings Time => ViewOf(_time ??= TimeSettingsFile.Load(_directory));

    /// <summary>Normalise et enregistre ; faux si le fichier n'a pas pu être écrit.</summary>
    public bool SetTime(TimeSettings time)
    {
        _time = new TimeSettingsFile { Mode = (int)time.Mode, DayNumber = time.DayNumber, LocalMinutes = time.LocalMinutes, Headlights = (int)time.Headlights, Rate = time.Rate, Season = (int)time.Season }.Normalized();
        return _time.Save(_directory);
    }

    private static TimeSettings ViewOf(TimeSettingsFile s) => new((HostTimeMode)s.Mode, s.DayNumber, s.LocalMinutes, (HostHeadlightsMode)s.Headlights, s.Rate, (HostSeasonMode)s.Season);

    public RubberSettingsView Rubber => new((_rubber ??= RubberLevelSettingsStore.Load(_directory)).Levels);

    public float RubberLevel(string stageId) => (_rubber ??= RubberLevelSettingsStore.Load(_directory)).Get(stageId);

    /// <summary>Niveau de gomme borné à 0–1 ; faux si le fichier n'a pas pu être écrit.</summary>
    public bool SetRubberLevel(string stageId, float level)
    {
        _rubber = (_rubber ??= RubberLevelSettingsStore.Load(_directory)).WithLevel(stageId, level);
        return _rubber.Save(_directory);
    }

    // Clé de la partie hébergée (host-key.txt) : relue par le jeu, lancé dans un autre processus.

    private string HostKeyPath => Path.Combine(_directory, "host-key.txt");

    internal string? HostKey
    {
        get
        {
            try { return File.Exists(HostKeyPath) && File.ReadAllText(HostKeyPath).Trim() is var text && Multiplayer.HostKeys.IsValid(text) ? text : null; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
        }
    }

    /// <summary>Enregistre la clé ; faux si le fichier n'a pas pu être écrit.</summary>
    internal bool SetHostKey(string key)
    {
        try
        {
            Directory.CreateDirectory(_directory);
            AtomicJsonFile.Write(HostKeyPath, null, output => output.Write(System.Text.Encoding.ASCII.GetBytes(key)));
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    // Simulation (lecture publique et écriture sans ControlsService, pour le catalogue hors partie).

    public SimulationSettingsView Simulation => ViewOf(SimulationSettings.Load(_directory));

    /// <summary>Enregistre la fréquence de simulation (une valeur non prise en charge est refusée) ; faux si le fichier n'a pas pu être écrit.</summary>
    public bool SetSimulationRate(int frequencyHz) =>
        RacingGame.Session.SimulationRate.SupportedFrequenciesHz.Contains(frequencyHz)
        && (SimulationSettings.Load(_directory) with { FrequencyHz = frequencyHz }).Save(_directory);

    // Rendu (render-settings.json).

    /// <summary>Moyen : Haut ne tient pas 60 i/s en 3440×1440 sur une RTX 5060 Ti (mesure perf-ablation, Godot ~12 i/s en cockpit).</summary>
    public static HostRenderQuality DefaultRenderQuality => HostRenderQuality.Medium;

    public static HostDisplayMode DefaultDisplayMode => HostDisplayMode.Fullscreen;

    public bool HasRenderFile => File.Exists(Path.Combine(_directory, RenderSettingsFile.FileName));

    public HostRenderQuality RenderQuality => RenderFile().QualityValue;

    public HostDisplayMode DisplayMode => RenderFile().DisplayValue;

    public bool SetRenderQuality(HostRenderQuality quality) => SaveRender(RenderSettingsFile.Load(_directory).With(quality: quality));

    public bool SetDisplayMode(HostDisplayMode mode) => SaveRender(RenderSettingsFile.Load(_directory).With(display: mode));

    private static readonly int AllRenderEffects = Enum.GetValues<HostRenderEffect>().Aggregate(0, (mask, e) => mask | 1 << (int)e);

    private sealed record RenderCache(DateTime Stamp, long Length, RenderSettingsFile File);

    /// <summary>Lectures servies par la copie entre deux interrogations du disque, pour une écriture venue d'un autre processus (sans horloge : RG2009).</summary>
    private const int RenderCheckInterval = 120;

    private RenderCache? _renderCache;
    private string? _renderPath;
    private int _renderReadsSinceCheck;
    private int _renderGeneration;

    /// <summary>
    /// <c>render-settings.json</c>, relu seulement si le fichier a changé (date et taille) : les lectures par image ou par sondage
    /// (rayon des billes) ne rouvrent plus le fichier. Toute écriture du processus invalide la copie aussitôt ; une écriture d'un autre
    /// processus est vue au plus tard après <see cref="RenderCheckInterval"/> lectures (le disque n'est interrogé, avec allocation, qu'à cette cadence).
    /// </summary>
    private RenderSettingsFile RenderFile()
    {
        int generation = RenderSettingsFile.Generation;
        if (_renderCache is { } fresh && generation == _renderGeneration && ++_renderReadsSinceCheck < RenderCheckInterval) return fresh.File;
        _renderReadsSinceCheck = 0;
        _renderGeneration = generation;
        FileInfo info = new(_renderPath ??= Path.Combine(_directory, RenderSettingsFile.FileName));
        (DateTime stamp, long length) = info.Exists ? (info.LastWriteTimeUtc, info.Length) : (default, -1L);
        RenderCache? cache = _renderCache;
        if (cache is not null && cache.Stamp == stamp && cache.Length == length) return cache.File;
        RenderSettingsFile file = RenderSettingsFile.Load(_directory);
        _renderCache = new RenderCache(stamp, length, file);
        return file;
    }

    private bool SaveRender(RenderSettingsFile file)
    {
        _renderCache = null;
        return file.Save(_directory);
    }

    /// <summary>Masque des effets graphiques actifs (bit = <see cref="HostRenderEffect"/>), indépendant du préréglage.</summary>
    public int RenderEffects
    {
        get
        {
            return ~RenderFile().DisabledEffects & AllRenderEffects;
        }
    }

    public bool IsRenderEffectEnabled(HostRenderEffect effect) => (RenderEffects & (1 << (int)effect)) != 0;

    /// <summary>Active ou coupe un effet sans toucher aux autres bits (inconnus compris).</summary>
    public bool SetRenderEffect(HostRenderEffect effect, bool enabled)
    {
        RenderSettingsFile file = RenderSettingsFile.Load(_directory);
        int bit = 1 << (int)effect;
        return SaveRender(file with { DisabledEffects = enabled ? file.DisabledEffects & ~bit : file.DisabledEffects | bit });
    }

    /// <summary>Valeur choisie ; <see cref="HostRenderSettingValues.Auto"/> si absente ou hors des choix proposés.</summary>
    public int RenderSetting(HostRenderSetting setting) =>
        RenderFile().Settings is { } settings && (settings.TryGetValue(setting.ToString(), out int value)
            || LegacyName(setting) is { } legacy && settings.TryGetValue(legacy, out value))
        && RenderSettingTable.IsAllowed(setting, value) ? value : HostRenderSettingValues.Auto;

    /// <summary>Ancien nom enregistré d'un réglage renommé (réglages du bord de piste, propres à Unreal jusqu'au 2026-12-19).</summary>
    private static string? LegacyName(HostRenderSetting setting) => setting switch
    {
        HostRenderSetting.TracksideScatter => "UnrealTracksideScatter",
        HostRenderSetting.TracksideDistance => "UnrealTracksideDistance",
        _ => null,
    };

    /// <summary>
    /// Valeur à appliquer, décidée par l'hôte (choix enregistré, sinon préréglage de la qualité pour le moteur) ; <see cref="HostRenderSettingValues.Auto"/>
    /// si l'hôte ne décide pas ce réglage. Sous Godot, <see cref="HostRenderSetting.GodotShadowDistance"/> choisi prime sur <see cref="HostRenderSetting.SunShadowDistance"/>.
    /// </summary>
    public int EffectiveRenderSetting(HostRenderSetting setting)
    {
        if (setting == HostRenderSetting.SunShadowDistance && _engine == HostEngine.Godot
            && RenderSetting(HostRenderSetting.GodotShadowDistance) is var fixedDistance && fixedDistance != HostRenderSettingValues.Auto)
            return fixedDistance;
        int stored = RenderSetting(setting);
        // Niveau du décor : un choix enregistré pour le réglage fin prime ; sinon le niveau décide (Complet : Auto, le préréglage décide).
        if (stored == HostRenderSettingValues.Auto && SceneryLevels.Drives(setting) && RenderSettingTable.AppliesTo(setting, _engine)
            && SceneryLevels.Value(EffectiveRenderSetting(HostRenderSetting.SceneryLevel), setting) is var fromLevel
            && fromLevel != HostRenderSettingValues.Auto)
            return fromLevel;
        return RenderSettingTable.Effective(setting, RenderQuality, stored, _engine);
    }

    /// <summary><see cref="HostRenderSettingValues.Auto"/> retire le choix ; faux si la valeur est refusée ou le fichier non écrit.</summary>
    public bool SetRenderSetting(HostRenderSetting setting, int value)
    {
        bool auto = value == HostRenderSettingValues.Auto;
        if (!auto && !RenderSettingTable.IsAllowed(setting, value)) return false;
        RenderSettingsFile file = RenderSettingsFile.Load(_directory);
        Dictionary<string, int> settings = file.Settings is null ? [] : new(file.Settings);
        if (LegacyName(setting) is { } legacy) settings.Remove(legacy);
        if (auto) settings.Remove(setting.ToString());
        else settings[setting.ToString()] = value;
        return SaveRender(file with { Settings = settings.Count > 0 ? settings : null });
    }

    /// <summary>Importe le préréglage de qualité de l'ancien <c>render_quality.cfg</c>, sans toucher au mode d'affichage.</summary>
    public void ImportRenderQuality(HostRenderQuality quality) => SetRenderQuality(quality);

    // Importation des anciens réglages (le client lit les .cfg, l'hôte persiste).

    public bool HasSimulationFile => File.Exists(Path.Combine(_directory, SimulationSettings.FileName));

    public bool HasWeatherFile => File.Exists(Path.Combine(_directory, WeatherSettings.FileName));

    public bool HasRubberFile => File.Exists(Path.Combine(_directory, RubberLevelSettingsStore.FileName));

    public void ImportSimulation(SimulationSettingsView view) => new SimulationSettings
    {
        FrequencyHz = view.FrequencyHz, ForceFeedbackHz = view.ForceFeedbackHz, HighPriority = view.HighPriority,
        AffinityCore = view.AffinityCore, MaxCatchUpBatches = view.MaxCatchUpBatches, TracksidePhysics = view.TracksidePhysics,
        TireBarriers = view.TireBarriers,
    }.Normalized().Save(_directory);

    public void ImportWeather(WeatherSettingsView view)
    {
        SetWeather(view);
    }

    public void ImportRubber(IReadOnlyDictionary<string, float> levels)
    {
        _rubber = new RubberLevelSettingsStore { Levels = new Dictionary<string, float>(levels) };
        _rubber.Save(_directory);
    }

    // Réglages du véhicule chargé.

    private VehicleSettingsSession Cockpit => _cockpit ?? throw new InvalidOperationException("Vehicle settings need a GameHost (GameHost.Settings).");

    public UserSettingsView Vehicle => ViewOf(Cockpit.Current);

    /// <summary>Le véhicule chargé a un rétroviseur central en reflet, seul réglable par l'utilisateur.</summary>
    public bool CenterMirrorAdjustable
    {
        get => Cockpit.CenterMirrorAdjustable;
        set => Cockpit.CenterMirrorAdjustable = value;
    }

    /// <summary>Levé quand le champ de vision intérieur, le siège, les rétroviseurs ou le mouvement de vue changent.</summary>
    public int VehicleRevision => _vehicleRevision;

    IReadOnlyList<double> IHostSettings.WeatherScales => WeatherScales;
    int IHostSettings.InitialWaterCount => InitialWaterCount;
    WeatherSettingsView IHostSettings.DefaultWeather => DefaultWeather;
    SimulationSettingsView IHostSettings.DefaultSimulation => DefaultSimulation;
    HostRenderQuality IHostSettings.DefaultRenderQuality => DefaultRenderQuality;
    HostDisplayMode IHostSettings.DefaultDisplayMode => DefaultDisplayMode;

    public event Action? VehicleChanged
    {
        add => Cockpit.CameraSettingsChanged += value;
        remove => Cockpit.CameraSettingsChanged -= value;
    }

    public void SetInteriorFov(float degrees) => Cockpit.SetInteriorFov(degrees);

    public void ResetFov() => Cockpit.ResetFov();

    public void ResetSeat() => Cockpit.ResetSeat();

    public void SetHoodFov(float degrees) => Cockpit.SetHoodFov(degrees);

    /// <summary>Niveaux de réglage de la cabine : mêmes valeurs, même magasin et même annonce que <c>CockpitAdjustments.Adjust</c>.</summary>
    public void SetAbsLevel(int level) => Cockpit.SetAbsLevel(level);

    public void SetTcLevel(int level) => Cockpit.SetTcLevel(level);

    public void SetBrakeBiasOffset(float offsetPercent) => Cockpit.SetBrakeBiasOffset(offsetPercent);

    public void SetThrottleLevel(int level) => Cockpit.SetThrottleLevel(level);

    public void SetEngineMap(int index) => Cockpit.SetEngineMap(index);

    internal void SetLivery(string? id) => Cockpit.SetLivery(id);

    public void SetViewMotion(float percent) => Cockpit.SetViewMotion(percent);

    public void SetDamageMode(HostDamageMode mode) => Cockpit.SetDamageMode((DamageMode)mode);

    public void SetMirror(HostMirror mirror, float yawDegrees, float pitchDegrees) => Cockpit.SetMirror((MirrorId)mirror, yawDegrees, pitchDegrees);

    public void SetMirrorCustom(HostMirror mirror, bool custom) => Cockpit.SetMirrorCustom((MirrorId)mirror, custom);

    public void ResetMirrors() => Cockpit.ResetMirrors();

    /// <summary>Écrit les changements en attente puis relit les réglages du véhicule sur le disque.</summary>
    public void ReloadVehicleSettings() => Cockpit.Reload(_directory);

    private static WeatherSettingsView ViewOf(WeatherSettings s) => new(s.Preset, s.Intensity, s.Seed, s.ScaleIndex, s.InitialIndex, s.Compound,
        s.Wind, s.WindDirection, s.WindCar, s.Temperature, s.ClimateProposal, s.TireBlanketC);

    private static SimulationSettingsView ViewOf(SimulationSettings s) =>
        new(s.FrequencyHz, s.ForceFeedbackHz, s.HighPriority, s.AffinityCore, s.MaxCatchUpBatches, s.TracksidePhysics, s.TireBarriers);

    private static MirrorView ViewOf(MirrorAdjustment m) => new(m.YawDegrees, m.PitchDegrees);

    private static UserSettingsView ViewOf(VehicleUserSettings s) => new()
    {
        InteriorFovDegrees = s.InteriorFovDegrees,
        HoodFovDegrees = s.HoodFovDegrees,
        ViewMotionPercent = s.ViewMotionPercent,
        Seat = new SeatView(s.Seat.ForwardMeters, s.Seat.UpMeters, s.Seat.PitchDegrees),
        AbsLevel = s.AbsLevel,
        TcLevel = s.TcLevel,
        BrakeBiasOffsetPercent = s.BrakeBiasOffsetPercent,
        ThrottleLevel = s.ThrottleLevel,
        EngineMap = s.EngineMap,
        SteeringWeight = s.SteeringWeight,
        LiveryId = s.LiveryId,
        MirrorLeft = ViewOf(s.MirrorLeft),
        MirrorRight = ViewOf(s.MirrorRight),
        MirrorCenter = ViewOf(s.MirrorCenter),
        MirrorLeftCustom = s.MirrorLeftCustom,
        MirrorRightCustom = s.MirrorRightCustom,
        MirrorCenterCustom = s.MirrorCenterCustom,
        DamageMode = (HostDamageMode)s.DamageMode,
    };
}
