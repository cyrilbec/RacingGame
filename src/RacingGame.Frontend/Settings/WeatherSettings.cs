using RacingGame.Physics.Track;

namespace RacingGame.Frontend.Settings;

/// <summary>Choix météo du menu (<c>weather-settings.json</c>) : préréglage, intensité, graine, accélération, eau initiale, composé.</summary>
public sealed record WeatherSettings
{
    public const string FileName = "weather-settings.json";
    /// <summary>Accélérations proposées par le menu.</summary>
    public static readonly double[] Scales = [1, 5, 20];
    /// <summary>Eau initiale proposée par le menu, dans l'ordre du sélecteur.</summary>
    public static readonly InitialTrackWater[] InitialWaters =
        [InitialTrackWater.FromWeather, InitialTrackWater.Dry, InitialTrackWater.Damp, InitialTrackWater.Wet, InitialTrackWater.Soaked];

    public static WeatherSettings Default { get; } = new();

    public int Preset { get; init; } = 0;
    public int Intensity { get; init; } = 40;
    public int Seed { get; init; } = 1;
    public int ScaleIndex { get; init; } = 0;
    public int InitialIndex { get; init; } = 0;
    public string Compound { get; init; } = "slick";
    /// <summary>Choix du vent (<c>WindMode</c> : 0 = d'après la météo, 1 Calme, 2 Léger, 3 Fort, 4 Tempête).</summary>
    public int Wind { get; init; } = 0;
    /// <summary>Direction vers laquelle souffle le vent, en degrés (multiples de 5, depuis le nord vers l'est).</summary>
    public int WindDirection { get; init; } = 45;
    public bool WindCar { get; init; } = true;
    /// <summary>Température de l'air choisie, en °C (−5 à 45) ; appliquée aux conditions de session par le prompt 14.</summary>
    public int Temperature { get; init; } = 20;
    /// <summary>Si vrai, un changement de date, d'heure ou de circuit écrit la proposition du climat dans le préréglage et la température.</summary>
    public bool ClimateProposal { get; init; } = true;
    /// <summary>Couvertures chauffantes au départ, en °C : 0 = sans, sinon 40 à 100.</summary>
    public int TireBlanketC { get; init; } = 0;

    /// <summary>Valeurs ramenées dans les bornes du menu.</summary>
    public WeatherSettings Normalized() => this with
    {
        Preset = Math.Clamp(Preset, 0, 5),
        Intensity = Math.Clamp(Intensity, 1, 100),
        Seed = Math.Clamp(Seed, 0, 999_999),
        ScaleIndex = Math.Clamp(ScaleIndex, 0, Scales.Length - 1),
        InitialIndex = Math.Clamp(InitialIndex, 0, InitialWaters.Length - 1),
        Compound = Compound ?? "slick",
        Wind = Math.Clamp(Wind, 0, 4),
        Temperature = Math.Clamp(Temperature, -5, 45),
        TireBlanketC = TireBlanketC <= 0 ? 0 : Math.Clamp(TireBlanketC, 40, 100),
        WindDirection = Math.Clamp((int)(Math.Round(WindDirection / 5.0) * 5), 0, 355),
    };

    public static WeatherSettings Load(string directory) =>
        SettingsFile.Read(directory, FileName, FrontendJsonContext.Default.WeatherSettings)?.Normalized() ?? Default;

    public bool Save(string directory) =>
        SettingsFile.Write(directory, FileName, Normalized(), FrontendJsonContext.Default.WeatherSettings);
}
