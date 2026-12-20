namespace RacingGame.Race.Protocol;

/// <summary>Conditions du transport simulé : latence et gigue en ms, taux de perte, limite des états (Hz) et graine de l'aléa.</summary>
public readonly record struct NetworkConditions(double LatencyMs, double JitterMs, double LossRate, int StateRateHz, ulong Seed)
{
    /// <summary>Rien de simulé (transport <see cref="InMemoryRaceLink"/>).</summary>
    public static NetworkConditions None => default;

    /// <summary>Conditions de référence : 100 ms, gigue de 20 ms, 2 % de pertes, états à 60 Hz.</summary>
    public static NetworkConditions Reference => new(100, 20, 0.02, 60, 0x5EED_2026UL);

    public bool IsNone => LatencyMs <= 0 && JitterMs <= 0 && LossRate <= 0 && StateRateHz <= 0;
}
