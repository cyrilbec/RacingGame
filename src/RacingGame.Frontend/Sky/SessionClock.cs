namespace RacingGame.Frontend.Sky;

/// <summary>Horloge de séance (plan 90, contrat-horloge-seance.md) : instant UTC et heure locale d'un temps simulé accéléré.</summary>
public sealed class SessionClock
{
    public static readonly int[] Rates = [1, 2, 5, 10, 30, 60];

    private readonly DateTime _startUtc;
    private readonly int _rate;
    private readonly TimeZoneInfo _zone;

    public SessionClock(DateTime startUtc, int rate, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        if (rate < 1) throw new ArgumentOutOfRangeException(nameof(rate), rate, "Multiplicateur d'horloge invalide.");
        _startUtc = DateTime.SpecifyKind(startUtc, DateTimeKind.Utc);
        _rate = rate;
        _zone = zone;
    }

    /// <summary>startUtc + simulatedSeconds × rate.</summary>
    public DateTime UtcAt(double simulatedSeconds) => _startUtc.AddTicks((long)Math.Round(simulatedSeconds * _rate * TimeSpan.TicksPerSecond));

    public (int DayNumber, float LocalMinutes, bool Dst, int UtcOffsetMinutes) LocalAt(double simulatedSeconds)
    {
        DateTime utc = UtcAt(simulatedSeconds);
        DateTime local = TimeZoneInfo.ConvertTimeFromUtc(utc, _zone);
        TimeSpan offset = _zone.GetUtcOffset(utc);
        return (DateOnly.FromDateTime(local).DayNumber, (float)local.TimeOfDay.TotalMinutes, offset != _zone.BaseUtcOffset, (int)offset.TotalMinutes);
    }
}
