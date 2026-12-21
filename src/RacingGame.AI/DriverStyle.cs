namespace RacingGame.AI;

/// <summary>Style d'un pilote IA : facteur de rythme de chaque tour (niveau, personnalité, bruit) et tirage des erreurs de freinage.</summary>
public sealed class DriverStyle(DriverPersonality personality, int level, ulong seed, int slot, float sensitivity = AiLevel.LapTimeSensitivity)
{
    /// <summary>Dépassement de la vitesse cible lue dans une zone de freinage en cas d'erreur.</summary>
    public const float MistakeOvershoot = 0.03f;

    private AiRandom _random = AiRandom.For(seed, slot, 1);

    public DriverPersonality Personality { get; } = personality;
    public int Level { get; } = level;

    public void Reset() => _random = AiRandom.For(seed, slot, 1);

    /// <summary>Facteur de rythme du tour qui commence.</summary>
    public float NextLapFactor(bool wet)
    {
        float noise = Personality.LapSigma * _random.NextNormalClamped();
        float gap = Math.Max(0f, AiLevel.GapOf(Level) + Personality.PaceOffset + (wet ? Personality.WetOffset : 0f) + noise);
        return AiLevel.PaceFactorFor(gap, sensitivity);
    }

    public bool NextMistake() => _random.NextFloat01() < Personality.MistakeRate;
}
