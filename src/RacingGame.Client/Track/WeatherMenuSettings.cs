using Godot;
using RacingGame.Client.Assembly;
using RacingGame.Frontend.Settings;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session.Replay;

namespace RacingGame.Client.Track;

/// <summary>Persisted weather choices of the menu (<c>weather-settings.json</c>): preset, intensity, seed, acceleration, initial track water, tire compound.</summary>
internal static class WeatherMenuSettings
{
    public static readonly double[] Scales = WeatherSettings.Scales;
    public static readonly InitialTrackWater[] InitialWaters = WeatherSettings.InitialWaters;
    private static WeatherSettings s_settings = WeatherSettings.Load(LegacySettingsImporter.SettingsDirectory);

    public static int Preset { get => s_settings.Preset; set => Update(s => s with { Preset = value }); }
    public static int Intensity { get => s_settings.Intensity; set => Update(s => s with { Intensity = value }); }
    public static int Seed { get => s_settings.Seed; set => Update(s => s with { Seed = value }); }
    public static int ScaleIndex { get => s_settings.ScaleIndex; set => Update(s => s with { ScaleIndex = value }); }
    public static int InitialIndex { get => s_settings.InitialIndex; set => Update(s => s with { InitialIndex = value }); }
    public static string Compound { get => s_settings.Compound; set => Update(s => s with { Compound = value }); }

    /// <summary>Conditions for a session started with the current choices and the compound already validated by the menu.</summary>
    public static ReplayConditions Conditions(string? compound) => new(
        WeatherPresets.Create((WeatherPreset)Preset, Intensity, (uint)Seed, Scales[ScaleIndex]), InitialWaters[InitialIndex], compound);

    private static void Update(Func<WeatherSettings, WeatherSettings> change)
    {
        s_settings = change(s_settings);
        if (!s_settings.Save(LegacySettingsImporter.SettingsDirectory)) GD.PushWarning("Impossible d'enregistrer la météo.");
    }
}
