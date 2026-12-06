using System.Numerics;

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
}

/// <summary>Jumelle de <c>WeatherSettings</c> (<c>weather-settings.json</c>).</summary>
public sealed record WeatherSettingsView(int Preset, int Intensity, int Seed, int ScaleIndex, int InitialIndex, string Compound,
    int Wind = 0, int WindDirection = 45, bool WindCar = true);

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
