namespace RacingGame.Frontend.Sky;

public static class SiteClock
{
    /// <summary>FindSystemTimeZoneById ; identifiant inconnu : exception.</summary>
    public static TimeZoneInfo Zone(string ianaId) => TimeZoneInfo.FindSystemTimeZoneById(ianaId);

    /// <summary>Heure inexistante : +60 min ; heure ambiguë : occurrence en heure d'été.</summary>
    public static DateTime LocalToUtc(DateOnly date, int localMinutes, TimeZoneInfo zone, out bool daylightSaving, out int utcOffsetMinutes)
    {
        DateTime local = date.ToDateTime(TimeOnly.MinValue).AddMinutes(localMinutes);
        if (zone.IsInvalidTime(local)) local = local.AddMinutes(60);
        TimeSpan offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
        daylightSaving = offset != zone.BaseUtcOffset;
        utcOffsetMinutes = (int)offset.TotalMinutes;
        return DateTime.SpecifyKind(local - offset, DateTimeKind.Utc);
    }
}
