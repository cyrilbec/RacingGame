using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Replay;

namespace RacingGame.Host;

/// <summary>Traduction des conditions du contrat vers celles du cœur (la logique reste dans l'hôte).</summary>
internal static class HostConditionsExtensions
{
    public static ReplayConditions ToReplay(this HostConditions c) => new(
        c.AirTemperatureC is not { } airC
            ? (c.Preset == HostWeatherPreset.Dry && c.TimeScale == 1d ? WeatherTimeline.Dry : WeatherPresets.Create((WeatherPreset)c.Preset, c.Intensity, c.Seed, c.TimeScale))
            : WeatherPresets.Create((WeatherPreset)c.Preset, c.Intensity, c.Seed, c.TimeScale, airC),
        (InitialTrackWater)c.InitialWater, c.TireCompound,
        c.Wind is { } wind ? new WindSettings((WindMode)wind.Mode, wind.AzimuthDegrees, wind.Seed, wind.ActsOnCar) : null,
        c.SkyStartUtcTicks, Math.Max(c.SkyRate, 1), c.SkyMode, TireBlanketC: c.TireBlanketC ?? 0f);
}
