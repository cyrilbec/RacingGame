namespace RacingGame.Frontend.Sky;

public static class SiteClock
{
    /// <summary>FindSystemTimeZoneById ; identifiant inconnu : exception.</summary>
    public static TimeZoneInfo Zone(string ianaId) => throw new NotImplementedException();

    /// <summary>Heure inexistante : +60 min ; heure ambiguë : occurrence en heure d'été.</summary>
    public static DateTime LocalToUtc(DateOnly date, int localMinutes, TimeZoneInfo zone, out bool daylightSaving, out int utcOffsetMinutes)
        => throw new NotImplementedException();
}
