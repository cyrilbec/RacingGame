using System.Globalization;
using RacingGame.Frontend.Sky;
using RacingGame.Frontend.Settings;

namespace RacingGame.Host;

// Groupe « time » : moment (actuel ou choisi), date, heure locale du circuit (magasin HostSettings.Time).
public sealed partial class OptionCatalog
{
    private static readonly IReadOnlyList<OptionChoice> TimeModeChoices =
    [
        new(nameof(HostTimeMode.Current), "Actuel (rendu d'aujourd'hui)"),
        new(nameof(HostTimeMode.Date), "Date et heure choisies"),
    ];

    private static readonly IReadOnlyList<OptionChoice> SeasonChoices =
    [
        new(nameof(HostSeasonMode.Date), "Selon la date"),
        new(nameof(HostSeasonMode.Summer), "Feuillage actuel"),
    ];

    private static readonly IReadOnlyList<OptionChoice> TimeRateChoices =
    [
        new("1", "×1"), new("2", "×2"), new("5", "×5"), new("10", "×10"), new("30", "×30"), new("60", "×60"),
    ];

    private string? _siteStageId;
    private SiteInfo? _site;

    private bool WriteTime(Func<TimeSettings, TimeSettings> change) => _settings.SetTime(change(_settings.Time));

    private bool WriteTimeAndPropose(Func<TimeSettings, TimeSettings> change)
    {
        if (!WriteTime(change)) return false;
        ProposeFromClimate();
        return true;
    }

    private bool TimeChosen => _settings.Time.Mode == HostTimeMode.Date;

    private void BuildTime()
    {
        Add(new(new("time.mode", "time", "Moment", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(_settings.Time.Mode.ToString()),
            v => WriteTime(t => t with { Mode = Enum.Parse<HostTimeMode>(v.Choice!) }))
        { Choices = () => TimeModeChoices });
        Add(new(new("time.date", "time", "Date", OptionKind.Date, OptionApply.NextStart,
                TimeSettingsFile.MinDayNumber, TimeSettingsFile.MaxDayNumber, 1, ""),
            () => OptionValue.Of(_settings.Time.DayNumber), v => WriteTimeAndPropose(t => t with { DayNumber = (int)v.Number }))
        { Enabled = () => TimeChosen });
        Add(new(new("time.local", "time", "Heure locale du circuit", OptionKind.Time, OptionApply.NextStart,
                0, TimeSettingsFile.MaxMinutes, TimeSettingsFile.MinutesStep, ""),
            () => OptionValue.Of(_settings.Time.LocalMinutes), v => WriteTimeAndPropose(t => t with { LocalMinutes = (int)v.Number }))
        { Enabled = () => TimeChosen, UnitText = LocalTimeUnit });
        Add(new(new("time.rate", "time", "Vitesse du temps", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(_settings.Time.Rate.ToString(CultureInfo.InvariantCulture)),
            v => WriteTime(t => t with { Rate = int.Parse(v.Choice!, CultureInfo.InvariantCulture) }))
        { Choices = () => TimeRateChoices, Enabled = () => TimeChosen });
        Add(new(new("time.season", "time", "Végétation", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(_settings.Time.Season.ToString()),
            v => WriteTime(t => t with { Season = Enum.Parse<HostSeasonMode>(v.Choice!) }))
        { Choices = () => SeasonChoices, Enabled = () => TimeChosen });
    }

    /// <summary>Site du circuit, relu seulement au changement de circuit.</summary>
    private SiteInfo? SiteOf(string stageId)
    {
        if (_siteStageId != stageId)
        {
            _site = SiteData.Load(_content.AsContentStore(), stageId);
            _siteStageId = stageId;
        }
        return _site;
    }

    /// <summary>Décalage et heure d'été du circuit choisi à la date choisie ; sans site.json : rendu Actuel.</summary>
    private string LocalTimeUnit()
    {
        if (SiteOf(Stage.Id) is not { } site) return "site inconnu : rendu Actuel";
        try
        {
            TimeSettings t = _settings.Time;
            SiteClock.LocalToUtc(DateOnly.FromDayNumber(t.DayNumber), t.LocalMinutes, SiteClock.Zone(site.TimeZoneId), out bool dst, out int offset);
            int abs = Math.Abs(offset);
            string hours = abs % 60 == 0 ? (abs / 60).ToString(CultureInfo.InvariantCulture) : $"{abs / 60}:{abs % 60:00}";
            return $"UTC{(offset < 0 ? '−' : '+')}{hours}{(dst ? ", heure d'été" : "")}";
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentOutOfRangeException)
        {
            return "site inconnu : rendu Actuel";
        }
    }
}
