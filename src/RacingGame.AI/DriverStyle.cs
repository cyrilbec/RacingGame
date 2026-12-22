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
    public float NextLapFactor(bool wet) => AiLevel.PaceFactorFor(NextLapGap(wet), sensitivity);

    /// <summary>Écart de temps du tour qui commence, en fraction du tour : niveau, personnalité et bruit tiré, jamais négatif.</summary>
    public float NextLapGap(bool wet)
    {
        float noise = Personality.LapSigma * _random.NextNormalClamped();
        return Math.Max(0f, AiLevel.GapOf(Level) + Personality.PaceOffset + (wet ? Personality.WetOffset : 0f) + noise);
    }

    public bool NextMistake() => _random.NextFloat01() < Personality.MistakeRate;
}
