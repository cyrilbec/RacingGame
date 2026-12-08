namespace RacingGame.Frontend.Sky;

/// <summary>Horloge de séance (plan 90, contrat-horloge-seance.md) : instant UTC et heure locale d'un temps simulé accéléré.</summary>
public sealed class SessionClock
{
    public static readonly int[] Rates = [1, 2, 5, 10, 30, 60];

    public SessionClock(DateTime startUtc, int rate, TimeZoneInfo zone) => throw new NotImplementedException();

    /// <summary>startUtc + simulatedSeconds × rate.</summary>
    public DateTime UtcAt(double simulatedSeconds) => throw new NotImplementedException();

    public (int DayNumber, float LocalMinutes, bool Dst, int UtcOffsetMinutes) LocalAt(double simulatedSeconds) => throw new NotImplementedException();
}
