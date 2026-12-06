using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>Persisted weather choices of the menu (<c>weather-settings.json</c>, through the host): preset, intensity, seed, acceleration, initial track water, tire compound.</summary>
internal static class WeatherMenuSettings
{
    public static IReadOnlyList<double> Scales => LegacySettingsImporter.Settings.WeatherScales;

    public static int Preset { get => Current.Preset; set => Update(Current with { Preset = value }); }
    public static int Intensity { get => Current.Intensity; set => Update(Current with { Intensity = value }); }
    public static int Seed { get => Current.Seed; set => Update(Current with { Seed = value }); }
    public static int ScaleIndex { get => Current.ScaleIndex; set => Update(Current with { ScaleIndex = value }); }
    public static int InitialIndex { get => Current.InitialIndex; set => Update(Current with { InitialIndex = value }); }
    public static string Compound { get => Current.Compound; set => Update(Current with { Compound = value }); }

    /// <summary>Conditions for a session started with the current choices and the compound already validated by the menu.</summary>
    public static HostConditions Conditions(string? compound) => LegacySettingsImporter.Settings.Conditions(compound);

    private static WeatherSettingsView Current => LegacySettingsImporter.Settings.Weather;

    private static void Update(WeatherSettingsView view)
    {
        if (!LegacySettingsImporter.Settings.SetWeather(view)) GD.PushWarning("Impossible d'enregistrer la météo.");
    }
}
