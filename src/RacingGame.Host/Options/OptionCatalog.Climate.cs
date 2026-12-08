using RacingGame.Frontend.Sky;
using RacingGame.Physics.Weather;

namespace RacingGame.Host;

// Proposition météo d'après le climat du circuit (contrat-climat.md) : préréglage et température écrits dans le magasin météo.
public sealed partial class OptionCatalog
{
    private string? _climateStageId;
    private ClimateInfo? _climate;

    private ClimateInfo? ClimateOf(string stageId)
    {
        if (_climateStageId != stageId)
        {
            _climate = SeasonData.LoadClimate(_content.AsContentStore(), stageId);
            _climateStageId = stageId;
        }
        return _climate;
    }

    /// <summary>
    /// Écrit la proposition dans <c>weather.preset</c> et <c>weather.temperature</c> si <paramref name="force"/> ou si « Proposer d'après le
    /// climat » est actif ; circuit sans bloc <c>climate</c> : rien n'est modifié. Retourne vrai si les options ont été écrites.
    /// </summary>
    private bool ProposeFromClimate(bool force = false)
    {
        if (!force && !_settings.Weather.ClimateProposal) return false;
        string stageId = Stage.Id;
        if (ClimateOf(stageId) is not { } climate) return false;
        TimeSettings time = _settings.Time;
        DateOnly date = DateOnly.FromDayNumber(time.DayNumber);
        double doy = Math.Min(date.DayOfYear, 365);
        int daysInMonth = DateTime.DaysInMonth(date.Year, date.Month);
        double pRain = Math.Clamp(climate.RainDays[date.Month - 1] / daysInMonth, 0, 1);
        WeatherPreset preset = ClimateModel.ProposePreset(pRain, stageId, time.DayNumber, (uint)_settings.Weather.Seed);
        double hour = time.LocalMinutes / 60.0;
        double celsius = ClimateModel.Temperature(ClimateModel.Monthly(climate.TMaxC, doy), ClimateModel.Monthly(climate.TMinC, doy), hour, SunriseHour(stageId, date));
        int temperature = (int)Math.Clamp(Math.Round(celsius), OptionBounds.WeatherTemperatureMin, OptionBounds.WeatherTemperatureMax);
        if (!WriteWeather(w => w with { Preset = (int)preset, Temperature = temperature })) return false;
        _revision++;
        SaveRequest();
        return true;
    }

    /// <summary>Heure locale décimale du lever du soleil (élévation de −0,833°), 6 sans site ou sans lever ce jour-là.</summary>
    private double SunriseHour(string stageId, DateOnly date)
    {
        const double Default = 6;
        if (SiteOf(stageId) is not { } site) return Default;
        try
        {
            TimeZoneInfo zone = SiteClock.Zone(site.TimeZoneId);
            bool below = false;
            for (int minutes = 0; minutes < 24 * 60; minutes += 10)
            {
                DateTime utc = SiteClock.LocalToUtc(date, minutes, zone, out _, out _);
                double elevation = SolarEphemeris.Position(utc, site.LatitudeDeg, site.LongitudeDeg).ElevationDeg;
                if (elevation < -0.833) below = true;
                else if (below) return minutes / 60.0;
            }
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentOutOfRangeException) { }
        return Default;
    }
}
