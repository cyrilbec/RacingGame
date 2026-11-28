using Godot;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session.Replay;

namespace RacingGame.Client.Track;

/// <summary>Persisted weather choices of the menu: preset, intensity, seed, acceleration, initial track water, tire compound.</summary>
internal static class WeatherMenuSettings
{
    private const string Path = "user://weather.cfg";
    public static readonly double[] Scales = [1, 5, 20];
    public static readonly InitialTrackWater[] InitialWaters =
        [InitialTrackWater.FromWeather, InitialTrackWater.Dry, InitialTrackWater.Damp, InitialTrackWater.Wet, InitialTrackWater.Soaked];
    private static readonly ConfigFile s_file = Load();

    public static int Preset { get => Int("preset", 0, 0, 5); set => Store("preset", value); }
    public static int Intensity { get => Int("intensity", 40, 1, 100); set => Store("intensity", value); }
    public static int Seed { get => Int("seed", 1, 0, 999_999); set => Store("seed", value); }
    public static int ScaleIndex { get => Int("scale", 0, 0, Scales.Length - 1); set => Store("scale", value); }
    public static int InitialIndex { get => Int("initial", 0, 0, InitialWaters.Length - 1); set => Store("initial", value); }
    public static string Compound { get => (string)s_file.GetValue("weather", "compound", "slick"); set => Store("compound", value); }

    /// <summary>Conditions for a session started with the current choices and the compound already validated by the menu.</summary>
    public static ReplayConditions Conditions(string? compound) => new(
        WeatherPresets.Create((WeatherPreset)Preset, Intensity, (uint)Seed, Scales[ScaleIndex]), InitialWaters[InitialIndex], compound);

    private static int Int(string key, int fallback, int min, int max) =>
        Math.Clamp(s_file.GetValue("weather", key, fallback).AsInt32(), min, max);

    private static void Store(string key, Variant value)
    {
        s_file.SetValue("weather", key, value);
        Error result = s_file.Save(Path);
        if (result != Error.Ok) GD.PushWarning($"Impossible d'enregistrer la météo : {result}.");
    }

    private static ConfigFile Load()
    {
        ConfigFile file = new();
        Error result = file.Load(Path);
        if (result is not (Error.Ok or Error.FileNotFound))
            GD.PushWarning($"Réglages de météo ignorés : {result}.");
        return file;
    }
}
