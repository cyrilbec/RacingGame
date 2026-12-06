using RacingGame.Controls;
using RacingGame.Frontend.Settings;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session.Replay;

namespace RacingGame.Host;

/// <summary>Jumelle de <c>WeatherPreset</c> (mêmes noms, mêmes valeurs).</summary>
public enum HostWeatherPreset : byte { Dry, Constant, PassingShower, SettlingRain, Drying, Random }

/// <summary>Jumelle de <c>InitialTrackWater</c> (mêmes noms, mêmes valeurs).</summary>
public enum HostInitialWater : byte { Dry, Damp, Wet, Soaked, FromWeather }

/// <summary>Jumelle de <c>DamageMode</c> (mêmes noms, mêmes valeurs).</summary>
public enum HostDamageMode : byte { Off, VisualOnly, Full }

/// <summary>Jumelle de <c>WindMode</c> (mêmes noms, mêmes valeurs).</summary>
public enum HostWindMode : byte { FromWeather, Calm, Light, Strong, Storm }

/// <summary>Jumelle de <c>WindSettings</c> : vent d'une partie (direction vers laquelle il souffle, en degrés, depuis le nord vers l'est).</summary>
public readonly record struct HostWind(HostWindMode Mode, float AzimuthDegrees, uint Seed, bool ActsOnCar);

/// <summary>Jumelle de <c>MirrorId</c> (mêmes noms, mêmes valeurs).</summary>
public enum HostMirror { Left, Right, Center }

/// <summary>Jumelle de <c>MirrorAdjustment</c> (degrés de glace).</summary>
public readonly record struct MirrorView(float YawDegrees, float PitchDegrees);

/// <summary>Jumelle de <c>SeatAdjustment</c> (décalage du siège).</summary>
public readonly record struct SeatView(float ForwardMeters, float UpMeters, float PitchDegrees);

/// <summary>
/// Jumelle de <c>ReplayConditions</c> : la chronologie météo (<c>Weather</c>) est décrite par ses paramètres de préréglage
/// (<see cref="Preset"/>, <see cref="Intensity"/>, <see cref="Seed"/>, <see cref="TimeScale"/>) ; l'hôte la fabrique par <c>WeatherPresets.Create</c>.
/// </summary>
public readonly record struct HostConditions(HostWeatherPreset Preset, float Intensity, uint Seed, double TimeScale,
    HostInitialWater InitialWater, string? TireCompound)
{
    /// <summary>Sec, piste suivant la météo, composé par défaut du véhicule, sans vent (équivaut à <c>ReplayConditions.Dry</c>).</summary>
    public static HostConditions Dry { get; } = new(HostWeatherPreset.Dry, 0f, 0, 1d, HostInitialWater.FromWeather, null);

    /// <summary>Vent de la partie ; null = pas de vent (les parties lancées par l'hôte en ont toujours un, voir <see cref="HostSettings.Conditions"/>).</summary>
    public HostWind? Wind { get; init; }

    internal ReplayConditions ToReplay() => new(
        Preset == HostWeatherPreset.Dry && TimeScale == 1d ? WeatherTimeline.Dry : WeatherPresets.Create((WeatherPreset)Preset, Intensity, Seed, TimeScale),
        (InitialTrackWater)InitialWater, TireCompound,
        Wind is { } wind ? new WindSettings((WindMode)wind.Mode, wind.AzimuthDegrees, wind.Seed, wind.ActsOnCar) : null);
}

/// <summary>Jumelle de <c>WeatherSettings</c> (<c>weather-settings.json</c>).</summary>
public sealed record WeatherSettingsView(int Preset, int Intensity, int Seed, int ScaleIndex, int InitialIndex, string Compound,
    int Wind = 0, int WindDirection = 45, bool WindCar = true);

/// <summary>Jumelle de <c>RubberLevelSettingsStore</c> (<c>rubber-levels.json</c>) : niveau de gomme par spéciale.</summary>
public sealed record RubberSettingsView(IReadOnlyDictionary<string, float> Levels)
{
    public float Get(string stageId) => Levels.TryGetValue(stageId, out float level) ? level : 0f;
}

/// <summary>Jumelle de <c>SimulationSettings</c> (<c>simulation-settings.json</c>), pour l'importation des anciens réglages.</summary>
public sealed record SimulationSettingsView(int FrequencyHz, int ForceFeedbackHz, bool HighPriority, int? AffinityCore, int MaxCatchUpBatches);

/// <summary>Jumelle de <c>VehicleUserSettings</c> (sans <c>Unknown</c> ni <c>IsDefault</c>, internes au magasin).</summary>
public sealed record UserSettingsView
{
    public float InteriorFovDegrees { get; init; }
    /// <summary>FOV de la vue capot choisi par l'utilisateur ; null = celui du manifeste.</summary>
    public float? HoodFovDegrees { get; init; }
    public float ViewMotionPercent { get; init; }
    public SeatView Seat { get; init; }
    public int? AbsLevel { get; init; }
    public int? TcLevel { get; init; }
    public float? BrakeBiasOffsetPercent { get; init; }
    public int? ThrottleLevel { get; init; }
    public int? EngineMap { get; init; }
    public MirrorView MirrorLeft { get; init; }
    public MirrorView MirrorRight { get; init; }
    public MirrorView MirrorCenter { get; init; }
    public bool? MirrorLeftCustom { get; init; }
    public bool? MirrorRightCustom { get; init; }
    public bool? MirrorCenterCustom { get; init; }
    public HostDamageMode DamageMode { get; init; }
}

/// <summary>
/// Réglages et menus : façade mince sur <c>VehicleSettingsSession</c> (réglages par véhicule) et sur les magasins
/// JSON de <c>RacingGame.Frontend.Settings</c> (météo, gomme, simulation). Aucune règle propre ; thread du moteur uniquement.
/// <see cref="Open"/> donne l'accès aux seuls magasins JSON (menu, avant toute session) ; <see cref="GameHost.Settings"/> y ajoute les
/// réglages du véhicule chargé.
/// </summary>
public sealed partial class HostSettings
{
    private readonly string _directory;
    private readonly VehicleSettingsSession? _cockpit;
    private WeatherSettings? _weather;
    private RubberLevelSettingsStore? _rubber;

    internal HostSettings(string directory, VehicleSettingsSession? cockpit)
    {
        _directory = directory;
        _cockpit = cockpit;
    }

    /// <summary>Accès aux magasins JSON du dossier utilisateur ; les réglages du véhicule ne sont pas disponibles.</summary>
    public static HostSettings Open(string userDataDirectory) => new(userDataDirectory, null);

    // Météo et gomme du menu.

    /// <summary>Accélérations proposées par le menu.</summary>
    public static IReadOnlyList<double> WeatherScales => WeatherSettings.Scales;

    /// <summary>Nombre d'états initiaux de l'eau proposés par le menu.</summary>
    public static int InitialWaterCount => WeatherSettings.InitialWaters.Length;

    public static WeatherSettingsView DefaultWeather { get; } = ViewOf(WeatherSettings.Default);

    public static SimulationSettingsView DefaultSimulation { get; } = ViewOf(SimulationSettings.Default);

    public WeatherSettingsView Weather => ViewOf(_weather ??= WeatherSettings.Load(_directory));

    /// <summary>Normalise et enregistre ; faux si le fichier n'a pas pu être écrit.</summary>
    public bool SetWeather(WeatherSettingsView view)
    {
        _weather = new WeatherSettings
        {
            Preset = view.Preset, Intensity = view.Intensity, Seed = view.Seed, ScaleIndex = view.ScaleIndex,
            InitialIndex = view.InitialIndex, Compound = view.Compound, Wind = view.Wind, WindDirection = view.WindDirection, WindCar = view.WindCar,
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
        };
    }

    public RubberSettingsView Rubber => new((_rubber ??= RubberLevelSettingsStore.Load(_directory)).Levels);

    public float RubberLevel(string stageId) => (_rubber ??= RubberLevelSettingsStore.Load(_directory)).Get(stageId);

    /// <summary>Niveau de gomme borné à 0–1 ; faux si le fichier n'a pas pu être écrit.</summary>
    public bool SetRubberLevel(string stageId, float level)
    {
        _rubber = (_rubber ??= RubberLevelSettingsStore.Load(_directory)).WithLevel(stageId, level);
        return _rubber.Save(_directory);
    }

    // Simulation (lecture publique et écriture sans ControlsService, pour le catalogue hors partie).

    public SimulationSettingsView Simulation => ViewOf(SimulationSettings.Load(_directory));

    /// <summary>Enregistre la fréquence de simulation (une valeur non prise en charge est refusée) ; faux si le fichier n'a pas pu être écrit.</summary>
    public bool SetSimulationRate(int frequencyHz) =>
        RacingGame.Session.SimulationRate.SupportedFrequenciesHz.Contains(frequencyHz)
        && (SimulationSettings.Load(_directory) with { FrequencyHz = frequencyHz }).Save(_directory);

    // Rendu (render-settings.json).

    public static HostRenderQuality DefaultRenderQuality => HostRenderQuality.High;

    public static HostDisplayMode DefaultDisplayMode => HostDisplayMode.Fullscreen;

    public bool HasRenderFile => File.Exists(Path.Combine(_directory, RenderSettingsFile.FileName));

    public HostRenderQuality RenderQuality => RenderSettingsFile.Load(_directory).QualityValue;

    public HostDisplayMode DisplayMode => RenderSettingsFile.Load(_directory).DisplayValue;

    public bool SetRenderQuality(HostRenderQuality quality) => RenderSettingsFile.Load(_directory).With(quality: quality).Save(_directory);

    public bool SetDisplayMode(HostDisplayMode mode) => RenderSettingsFile.Load(_directory).With(display: mode).Save(_directory);

    /// <summary>Masque des effets graphiques actifs (bit = <see cref="HostRenderEffect"/>), indépendant du préréglage.</summary>
    public int RenderEffects
    {
        get
        {
            int all = 0;
            foreach (HostRenderEffect e in Enum.GetValues<HostRenderEffect>()) all |= 1 << (int)e;
            return ~RenderSettingsFile.Load(_directory).DisabledEffects & all;
        }
    }

    public bool IsRenderEffectEnabled(HostRenderEffect effect) => (RenderEffects & (1 << (int)effect)) != 0;

    /// <summary>Active ou coupe un effet sans toucher aux autres bits (inconnus compris).</summary>
    public bool SetRenderEffect(HostRenderEffect effect, bool enabled)
    {
        RenderSettingsFile file = RenderSettingsFile.Load(_directory);
        int bit = 1 << (int)effect;
        return (file with { DisabledEffects = enabled ? file.DisabledEffects & ~bit : file.DisabledEffects | bit }).Save(_directory);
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
        AffinityCore = view.AffinityCore, MaxCatchUpBatches = view.MaxCatchUpBatches,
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

    public void SetViewMotion(float percent) => Cockpit.SetViewMotion(percent);

    public void SetDamageMode(HostDamageMode mode) => Cockpit.SetDamageMode((DamageMode)mode);

    public void SetMirror(HostMirror mirror, float yawDegrees, float pitchDegrees) => Cockpit.SetMirror((MirrorId)mirror, yawDegrees, pitchDegrees);

    public void SetMirrorCustom(HostMirror mirror, bool custom) => Cockpit.SetMirrorCustom((MirrorId)mirror, custom);

    public void ResetMirrors() => Cockpit.ResetMirrors();

    /// <summary>Écrit les changements en attente puis relit les réglages du véhicule sur le disque.</summary>
    public void ReloadVehicleSettings() => Cockpit.Reload(_directory);

    private static WeatherSettingsView ViewOf(WeatherSettings s) => new(s.Preset, s.Intensity, s.Seed, s.ScaleIndex, s.InitialIndex, s.Compound,
        s.Wind, s.WindDirection, s.WindCar);

    private static SimulationSettingsView ViewOf(SimulationSettings s) =>
        new(s.FrequencyHz, s.ForceFeedbackHz, s.HighPriority, s.AffinityCore, s.MaxCatchUpBatches);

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
        MirrorLeft = ViewOf(s.MirrorLeft),
        MirrorRight = ViewOf(s.MirrorRight),
        MirrorCenter = ViewOf(s.MirrorCenter),
        MirrorLeftCustom = s.MirrorLeftCustom,
        MirrorRightCustom = s.MirrorRightCustom,
        MirrorCenterCustom = s.MirrorCenterCustom,
        DamageMode = (HostDamageMode)s.DamageMode,
    };
}
