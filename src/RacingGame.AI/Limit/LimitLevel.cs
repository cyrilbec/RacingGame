namespace RacingGame.AI.Limit;

/// <summary>Niveau d'un pilote à la limite : part d'adhérence qui produit un écart de temps donné.</summary>
public static class LimitLevel
{
    /// <summary>Plus petite part rendue : sous la dernière rangée de la table, la vitesse suit <c>√g</c>, mais le niveau ne descend pas plus bas.</summary>
    public const float LowestShare = .3f;

    /// <summary>Parts communes du cran 2 (ligne optimisée, non affinée) : latéral, freinage, motricité, freinage en courbe.</summary>
    public static readonly LimitUse CommonUse = new(.85f, .60f, 1f, .50f);

    /// <summary>
    /// Part d'adhérence ρ telle que <c>seconds(ρ) / seconds(1) − 1 = gap</c>, par interpolation linéaire inverse du temps au tour sur les rangées d'adhérence
    /// (décroissantes, la première étant 1), bornée à [0,3 ; 1]. Un écart nul ou négatif rend 1 ; un écart au-delà de la dernière rangée rend la borne basse.
    /// </summary>
    public static float ShareForGap(ReadOnlySpan<float> grips, ReadOnlySpan<float> seconds, float gap)
    {
        if (!(gap > 0f) || seconds.Length < 2) return 1f;
        float wanted = seconds[0] * (1f + gap);
        for (int i = 1; i < seconds.Length; i++)
        {
            if (wanted > seconds[i]) continue;
            float span = seconds[i] - seconds[i - 1];
            float t = span > 0f ? (wanted - seconds[i - 1]) / span : 1f;
            return Math.Clamp(float.Lerp(grips[i - 1], grips[i], t), LowestShare, 1f);
        }
        return LowestShare;
    }

    /// <summary>Vitesse de variation de la part du pilote entre deux tours, par seconde.</summary>
    public const float ShareRatePerSecond = .05f;

    /// <summary>Erreur tirée à l'entrée d'un virage : plus vite de 6 % (1,03² sur l'énergie, l'erreur de vitesse historique) tant que la part ne dépasse pas 1, sinon freinage trop tôt, 5 % de moins.</summary>
    public static float WithError(float share) => share * 1.06f <= 1f ? share * 1.06f : share * .95f;

    /// <summary>Part rapprochée de sa nouvelle valeur d'au plus <see cref="ShareRatePerSecond"/> par seconde.</summary>
    public static float Approach(float share, float target, float seconds)
    {
        float step = ShareRatePerSecond * seconds;
        return Math.Clamp(target, share - step, share + step);
    }
}
