using System.Numerics;

namespace RacingGame.Host;

/// <summary>Jumelle de <c>WeatherPreset</c> (mêmes noms, mêmes valeurs).</summary>
public enum HostWeatherPreset : byte { Dry, Constant, PassingShower, SettlingRain, Drying, Random }

/// <summary>Jumelle de <c>InitialTrackWater</c> (mêmes noms, mêmes valeurs).</summary>
public enum HostInitialWater : byte { Dry, Damp, Wet, Soaked, FromWeather }

/// <summary>Jumelle de <c>WindMode</c> (mêmes noms, mêmes valeurs).</summary>
public enum HostWindMode : byte { FromWeather, Calm, Light, Strong, Storm }

/// <summary>Jumelle de <c>WindSettings</c> : vent d'une partie (direction vers laquelle il souffle, en degrés, depuis le nord vers l'est).</summary>
public readonly record struct HostWind(HostWindMode Mode, float AzimuthDegrees, uint Seed, bool ActsOnCar);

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

    /// <summary>Température de l'air sec en °C ; null = valeur d'aujourd'hui (18 °C, ou 20 °C par <c>Dry</c>).</summary>
    public float? AirTemperatureC { get; init; }

    /// <summary>Température des couvertures chauffantes des pneus au départ, en °C ; null ou 0 = sans couvertures.</summary>
    public float? TireBlanketC { get; init; }

    /// <summary>Départ du ciel en UTC (ticks) ; 0 = ciel d'aujourd'hui (jumeau de <c>ReplayConditions.SkyStartUtcTicks</c>).</summary>
    public long SkyStartUtcTicks { get; init; }

    /// <summary>Multiplicateur du temps du ciel ; 0 (valeur absente d'un JSON ou d'un défaut de structure) vaut 1.</summary>
    public int SkyRate { get; init; }

    /// <summary>Mode du ciel : 0 = ciel d'aujourd'hui, 1 = date choisie.</summary>
    public byte SkyMode { get; init; }
}
