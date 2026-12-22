namespace RacingGame.AI;

/// <summary>Générateur SplitMix64 sans état partagé : une graine, un emplacement et un flux donnent toujours la même suite (plan 141).</summary>
public struct AiRandom
{
    private ulong _state;

    private AiRandom(ulong state) => _state = state;

    /// <summary>Générateur de l'emplacement <paramref name="slot"/> pour le flux <paramref name="stream"/> de la graine <paramref name="seed"/>.</summary>
    public static AiRandom For(ulong seed, int slot, ulong stream) =>
        new(unchecked(seed ^ ((ulong)(long)slot * 0x9E3779B97F4A7C15UL) ^ (stream * 0xD1B54A32D192ED03UL)));

    public ulong NextULong()
    {
        unchecked
        {
            _state += 0x9E3779B97F4A7C15UL;
            ulong z = _state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    /// <summary>Tirage dans [0, 1[.</summary>
    public float NextFloat01() => (NextULong() >> 40) * (1f / (1 << 24));

    /// <summary>Tirage d'écart type 1, borné à [-2, 2] : somme de quatre tirages uniformes, sans logarithme ni sinus.</summary>
    public float NextNormalClamped()
    {
        float sum = NextFloat01() + NextFloat01() + NextFloat01() + NextFloat01();
        return Math.Clamp((sum - 2f) * 1.7320508f, -2f, 2f);
    }
}
