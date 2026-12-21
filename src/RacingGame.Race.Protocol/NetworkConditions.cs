namespace RacingGame.Race.Protocol;

/// <summary>Conditions du transport simulé : latence et gigue en ms, taux de perte, limite des états (Hz) et graine de l'aléa.</summary>
public readonly record struct NetworkConditions(double LatencyMs, double JitterMs, double LossRate, int StateRateHz, ulong Seed)
{
    /// <summary>Rien de simulé (transport <see cref="InMemoryRaceLink"/>).</summary>
    public static NetworkConditions None => default;

    /// <summary>Conditions de référence : 100 ms, gigue de 20 ms, 2 % de pertes, états à 60 Hz.</summary>
    public static NetworkConditions Reference => new(100, 20, 0.02, 60, 0x5EED_2026UL);

    /// <summary>
    /// Transport réel (UDP) : rien n'est simulé, mais la session joue le jeu du réseau (prédiction des voitures distantes, rollback du contact). Jamais passé à un transport.
    /// </summary>
    public static NetworkConditions Live => new(0, 0, 0, 60, Reference.Seed);

    /// <summary>Conditions des options <c>session.netLatencyMs</c> et <c>session.netLossPercent</c> : gigue au cinquième de la latence, états à 60 Hz, graine de référence. Les deux à 0 : <see cref="None"/>.</summary>
    public static NetworkConditions FromOptions(int latencyMs, int lossPercent) =>
        latencyMs <= 0 && lossPercent <= 0 ? None : new(latencyMs, latencyMs / 5.0, lossPercent / 100.0, 60, Reference.Seed);

    public bool IsNone => LatencyMs <= 0 && JitterMs <= 0 && LossRate <= 0 && StateRateHz <= 0;
}
