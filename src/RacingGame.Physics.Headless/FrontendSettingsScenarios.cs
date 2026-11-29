using RacingGame.Frontend.Settings;

namespace RacingGame.Physics.Headless;

// Réglages JSON (plan 19, prompt 06) : aller-retour, fichier absent et JSON corrompu ramenés aux défauts, bornes.
internal static class FrontendSettingsScenarios
{
    public static void Verify()
    {
        string directory = Path.Combine(Path.GetTempPath(), "rg-settings-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(directory);

            SimulationSettings simulation = new() { FrequencyHz = 2000, ForceFeedbackHz = 1000, HighPriority = false, AffinityCore = 3, MaxCatchUpBatches = 12 };
            Require(simulation.Save(directory) && SimulationSettings.Load(directory) == simulation, "réglages : aller-retour de la simulation");

            WeatherSettings weather = new() { Preset = 3, Intensity = 77, Seed = 4242, ScaleIndex = 2, InitialIndex = 4, Compound = "intermediate" };
            Require(weather.Save(directory) && WeatherSettings.Load(directory) == weather, "réglages : aller-retour de la météo");

            RubberLevelSettingsStore rubber = RubberLevelSettingsStore.Default.WithLevel("stage-a", .5f).WithLevel("stage-b", 1f);
            Require(rubber.Save(directory), "réglages : écriture de la gomme");
            RubberLevelSettingsStore loadedRubber = RubberLevelSettingsStore.Load(directory);
            Require(loadedRubber.Levels.Count == 2 && loadedRubber.Get("stage-a") == .5f && loadedRubber.Get("stage-b") == 1f,
                "réglages : aller-retour de la gomme");

            string empty = Path.Combine(directory, "vide");
            Directory.CreateDirectory(empty);
            Require(SimulationSettings.Load(empty) == SimulationSettings.Default, "réglages : fichier absent, simulation par défaut");
            Require(WeatherSettings.Load(empty) == WeatherSettings.Default, "réglages : fichier absent, météo par défaut");
            Require(RubberLevelSettingsStore.Load(empty).Levels.Count == 0, "réglages : fichier absent, gomme vide");

            File.WriteAllText(Path.Combine(directory, SimulationSettings.FileName), "{ pas du json");
            File.WriteAllText(Path.Combine(directory, WeatherSettings.FileName), "{ pas du json");
            File.WriteAllText(Path.Combine(directory, RubberLevelSettingsStore.FileName), "{ pas du json");
            Require(SimulationSettings.Load(directory) == SimulationSettings.Default, "réglages : JSON corrompu, simulation par défaut");
            Require(WeatherSettings.Load(directory) == WeatherSettings.Default, "réglages : JSON corrompu, météo par défaut");
            Require(RubberLevelSettingsStore.Load(directory).Levels.Count == 0, "réglages : JSON corrompu, gomme vide");

            File.WriteAllText(Path.Combine(directory, WeatherSettings.FileName), "{\"preset\": 9, \"intensity\": 0}");
            File.WriteAllText(Path.Combine(directory, SimulationSettings.FileName), "{\"frequencyHz\": 123, \"maxCatchUpBatches\": 99}");
            WeatherSettings clamped = WeatherSettings.Load(directory);
            Require(clamped.Preset == 5 && clamped.Intensity == 1, "réglages : météo ramenée dans les bornes");
            SimulationSettings invalid = SimulationSettings.Load(directory);
            Require(invalid.FrequencyHz == SimulationSettings.Default.FrequencyHz && invalid.MaxCatchUpBatches == 50,
                "réglages : fréquence hors liste reprise par défaut, retours de lot bornés");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
