using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Assembly;

/// <summary>
/// Migration des anciens réglages <c>ConfigFile</c> (.cfg) vers les JSON du dossier utilisateur, appelée au démarrage avant
/// toute lecture. Un JSON déjà présent n'est jamais remplacé ; le .cfg reste en place et n'est plus lu.
/// </summary>
internal static class LegacySettingsImporter
{
    private const string SimulationCfg = "user://simulation.cfg";
    private const string WeatherCfg = "user://weather.cfg";
    private const string RubberCfg = "user://rubber-levels.cfg";

    private const string RenderQualityCfg = "user://render_quality.cfg";

    private static bool s_done;
    private static IHostSettings? s_settings;
    private static string? s_directory;

    /// <summary>Magasins JSON du dossier utilisateur (météo, gomme) ; la migration des .cfg a eu lieu avant la première lecture.</summary>
    public static IHostSettings Settings
    {
        get
        {
            Run();
            return s_settings!;
        }
    }

    /// <summary>Dossier utilisateur absolu où vivent les JSON de réglages ; la migration des .cfg a eu lieu avant la première lecture.</summary>
    public static string SettingsDirectory
    {
        get
        {
            Run();
            return s_directory!;
        }
    }

    /// <summary>Migre une seule fois ; appelée par <see cref="SettingsDirectory"/>, donc avant toute lecture d'un réglage.</summary>
    public static void Run()
    {
        if (s_done) return;
        s_done = true;
        IHostUserData userData = ClientHost.Factory.UserData;
        string directory = userData.UserDataDirectory(HostEngine.Godot);
        s_directory = directory;
        userData.CopyMissing(ProjectSettings.GlobalizePath("user://"), directory);
        s_settings = userData.OpenSettings(directory);
        if (!s_settings.HasSimulationFile) ImportSimulation(s_settings);
        if (!s_settings.HasWeatherFile) ImportWeather(s_settings);
        if (!s_settings.HasRubberFile) ImportRubber(s_settings);
        if (!s_settings.HasRenderFile) ImportRenderQuality(s_settings);
    }

    /// <summary>Nom du préréglage de qualité enregistré dans user://render_quality.cfg (section render, clé quality), ou chaîne vide.</summary>
    public static string ReadRenderQualityName()
    {
        using ConfigFile file = new();
        return file.Load(RenderQualityCfg) == Error.Ok ? file.GetValue("render", "quality", "").AsString() : "";
    }

    /// <summary>Importe le préréglage de <c>render_quality.cfg</c> (noms Bas, Moyen, Haut, Ultra) vers <c>render-settings.json</c> ; sans fichier, rien n'est écrit.</summary>
    private static void ImportRenderQuality(IHostSettings settings)
    {
        if (RenderQualitySettings.TryParse(ReadRenderQualityName(), out RenderQuality quality))
            settings.ImportRenderQuality((HostRenderQuality)(int)quality);
    }

    private static void ImportSimulation(IHostSettings settings)
    {
        using ConfigFile config = new();
        if (config.Load(SimulationCfg) != Error.Ok) return;
        SimulationSettingsView defaults = settings.DefaultSimulation;
        Variant frequency = config.GetValue("simulation", "frequency_hz", defaults.FrequencyHz);
        Variant core = config.GetValue("simulation", "affinity_core", -1);
        Variant catchUp = config.GetValue("simulation", "max_catch_up_batches", defaults.MaxCatchUpBatches);
        Variant priority = config.GetValue("simulation", "high_priority", defaults.HighPriority);
        Variant forceFeedback = config.GetValue("force_feedback", "frequency_hz", defaults.ForceFeedbackHz);
        settings.ImportSimulation(new SimulationSettingsView(
            frequency.VariantType == Variant.Type.Int ? (int)frequency.AsInt64() : defaults.FrequencyHz,
            forceFeedback.VariantType == Variant.Type.Int ? (int)forceFeedback.AsInt64() : defaults.ForceFeedbackHz,
            priority.VariantType == Variant.Type.Bool ? priority.AsBool() : defaults.HighPriority,
            core.VariantType == Variant.Type.Int && core.AsInt64() >= 0 ? (int)core.AsInt64() : null,
            catchUp.VariantType == Variant.Type.Int ? (int)Math.Clamp(catchUp.AsInt64(), 0L, 50L) : defaults.MaxCatchUpBatches));
    }

    private static void ImportWeather(IHostSettings settings)
    {
        using ConfigFile config = new();
        if (config.Load(WeatherCfg) != Error.Ok) return;
        WeatherSettingsView defaults = settings.DefaultWeather;
        settings.ImportWeather(new WeatherSettingsView(
            config.GetValue("weather", "preset", defaults.Preset).AsInt32(),
            config.GetValue("weather", "intensity", defaults.Intensity).AsInt32(),
            config.GetValue("weather", "seed", defaults.Seed).AsInt32(),
            config.GetValue("weather", "scale", defaults.ScaleIndex).AsInt32(),
            config.GetValue("weather", "initial", defaults.InitialIndex).AsInt32(),
            (string)config.GetValue("weather", "compound", defaults.Compound)));
    }

    private static void ImportRubber(IHostSettings settings)
    {
        using ConfigFile config = new();
        if (config.Load(RubberCfg) != Error.Ok) return;
        Dictionary<string, float> levels = new();
        foreach (string stageId in config.GetSectionKeys("stages"))
            levels[stageId] = (float)config.GetValue("stages", stageId, 0f);
        settings.ImportRubber(levels);
    }
}
