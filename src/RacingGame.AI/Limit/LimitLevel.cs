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

    /// <summary>Temps perdu en plus par le tour réel sur celui du profil, en fraction, à chaque rangée d'adhérence de <see cref="LimitCourse.GripRows"/> au-dessous de la première.</summary>
    /// <remarks>
    /// Mesuré à pneus froids, en tenant ρ à 0,9, 0,8 et 0,7 : le tour réel perd 0,66, 0,75 et 0,82 fois l'écart du profil à Sebring (Cup), 0,85, 0,88 et 0,91 fois à
    /// Long Beach (IndyCar). La voiture suit mal un profil à la limite (2,8 % et 1,8 % de plus que le profil à ρ = 1) et mieux un profil plus lent : 1,46 % et 1,17 % à
    /// 0,9, 0,68 % et 0,71 % à 0,8, 0,42 % et 0,44 % à 0,7, les deux couples dans les mêmes valeurs. Un gain unique sur l'écart demandé n'y suffit pas : pour 5 % d'écart, il
    /// faudrait au moins 1,292 à Sebring et au plus 1,288 à Long Beach.
    /// </remarks>
    public static readonly float[] TrackingLoss = [0f, .011f, .007f, .0043f, .002f, 0f, 0f];

    /// <summary>Rapport du tour réel à celui du profil à ρ = 1 quand le bloc n'a pas de tour validé (ligne calculée sur place) : la moyenne des deux couples mesurés (1,028 et 1,018).</summary>
    public const float NominalTrackingRatio = 1.022f;

    /// <summary>
    /// Comme <see cref="ShareForGap"/>, sur les temps du tour réel plutôt que sur ceux du profil : à ρ = 1, <paramref name="referenceSeconds"/> (le tour validé du bloc ; 0 : le profil fois
    /// <see cref="NominalTrackingRatio"/>) ; au-dessous, le profil augmenté de <see cref="TrackingLoss"/>.
    /// </summary>
    public static float ShareForRealGap(ReadOnlySpan<float> grips, ReadOnlySpan<float> profileSeconds, float referenceSeconds, float gap)
    {
        if (!(gap > 0f) || profileSeconds.Length < 2) return 1f;
        Span<float> real = stackalloc float[profileSeconds.Length];
        real[0] = referenceSeconds > 0f ? referenceSeconds : profileSeconds[0] * NominalTrackingRatio;
        for (int i = 1; i < real.Length; i++) real[i] = MathF.Max(profileSeconds[i] * (1f + TrackingLoss[i]), real[i - 1]);
        return ShareForGap(grips, real, gap);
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
