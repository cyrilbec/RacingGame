using Godot;
using RacingGame.Frontend.Settings;

namespace RacingGame.Client.Assembly;

/// <summary>
/// Migration des anciens réglages <c>ConfigFile</c> (.cfg) vers les JSON du dossier utilisateur, appelée au démarrage avant
/// toute lecture. Un JSON déjà présent n'est jamais remplacé ; le .cfg reste en place et n'est plus lu.
/// </summary>
internal static class LegacySettingsImporter
{
    private const string SimulationCfg = "user://simulation.cfg";
    private const string WeatherCfg = "user://weather.cfg";
    private const string RubberCfg = "user://rubber-levels.cfg";

    private static bool s_done;

    /// <summary>Dossier utilisateur absolu où vivent les JSON de réglages ; la migration des .cfg a eu lieu avant la première lecture.</summary>
    public static string SettingsDirectory
    {
        get
        {
            Run();
            return ProjectSettings.GlobalizePath("user://");
        }
    }

    /// <summary>Migre une seule fois ; appelée par <see cref="SettingsDirectory"/>, donc avant toute lecture d'un réglage.</summary>
    public static void Run()
    {
        if (s_done) return;
        s_done = true;
        string directory = ProjectSettings.GlobalizePath("user://");
        if (!File.Exists(Path.Combine(directory, SimulationSettings.FileName))) ImportSimulation(directory);
        if (!File.Exists(Path.Combine(directory, WeatherSettings.FileName))) ImportWeather(directory);
        if (!File.Exists(Path.Combine(directory, RubberLevelSettingsStore.FileName))) ImportRubber(directory);
    }

    private static void ImportSimulation(string directory)
    {
        using ConfigFile config = new();
        if (config.Load(SimulationCfg) != Error.Ok) return;
        SimulationSettings defaults = SimulationSettings.Default;
        Variant frequency = config.GetValue("simulation", "frequency_hz", defaults.FrequencyHz);
        Variant core = config.GetValue("simulation", "affinity_core", -1);
        Variant catchUp = config.GetValue("simulation", "max_catch_up_batches", defaults.MaxCatchUpBatches);
        Variant priority = config.GetValue("simulation", "high_priority", defaults.HighPriority);
        Variant forceFeedback = config.GetValue("force_feedback", "frequency_hz", defaults.ForceFeedbackHz);
        new SimulationSettings
        {
            FrequencyHz = frequency.VariantType == Variant.Type.Int ? (int)frequency.AsInt64() : defaults.FrequencyHz,
            ForceFeedbackHz = forceFeedback.VariantType == Variant.Type.Int ? (int)forceFeedback.AsInt64() : defaults.ForceFeedbackHz,
            HighPriority = priority.VariantType == Variant.Type.Bool ? priority.AsBool() : defaults.HighPriority,
            AffinityCore = core.VariantType == Variant.Type.Int && core.AsInt64() >= 0 ? (int)core.AsInt64() : null,
            MaxCatchUpBatches = catchUp.VariantType == Variant.Type.Int ? (int)Math.Clamp(catchUp.AsInt64(), 0L, 50L) : defaults.MaxCatchUpBatches,
        }.Normalized().Save(directory);
    }

    private static void ImportWeather(string directory)
    {
        using ConfigFile config = new();
        if (config.Load(WeatherCfg) != Error.Ok) return;
        WeatherSettings defaults = WeatherSettings.Default;
        new WeatherSettings
        {
            Preset = config.GetValue("weather", "preset", defaults.Preset).AsInt32(),
            Intensity = config.GetValue("weather", "intensity", defaults.Intensity).AsInt32(),
            Seed = config.GetValue("weather", "seed", defaults.Seed).AsInt32(),
            ScaleIndex = config.GetValue("weather", "scale", defaults.ScaleIndex).AsInt32(),
            InitialIndex = config.GetValue("weather", "initial", defaults.InitialIndex).AsInt32(),
            Compound = (string)config.GetValue("weather", "compound", defaults.Compound),
        }.Normalized().Save(directory);
    }

    private static void ImportRubber(string directory)
    {
        using ConfigFile config = new();
        if (config.Load(RubberCfg) != Error.Ok) return;
        Dictionary<string, float> levels = new();
        foreach (string stageId in config.GetSectionKeys("stages"))
            levels[stageId] = (float)config.GetValue("stages", stageId, 0f);
        new RubberLevelSettingsStore { Levels = levels }.Save(directory);
    }
}
