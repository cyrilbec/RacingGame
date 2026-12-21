namespace RacingGame.Race.Protocol;

/// <summary>SplitMix64 : générateur déterministe, sans allocation, d'un seul sens du transport simulé.</summary>
public struct DeterministicRandom(ulong seed)
{
    private ulong _state = seed;

    public ulong NextUInt64()
    {
        ulong z = unchecked(_state += 0x9E3779B97F4A7C15UL);
        z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL);
        z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL);
        return z ^ (z >> 31);
    }

    /// <summary>Valeur dans [0, 1) sur 53 bits.</summary>
    public double NextDouble() => (NextUInt64() >> 11) * (1d / (1UL << 53));
}
