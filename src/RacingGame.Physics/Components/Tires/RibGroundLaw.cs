namespace RacingGame.Physics.Components.Tires;

/// <summary>
/// Loi de charge du pneu sur un sol dont la hauteur varie sur la largeur (troisième vague, chantier « vibreurs », clé
/// <c>physicsModel.&lt;essieu&gt;.contactPatch.groundHeightPerRib</c>). Le pneu est <c>b</c> ressorts verticaux côte à côte, un par bande de la brosse,
/// de raideur <c>k / b</c> chacun (la raideur totale <c>k</c> ne change pas sur sol plan). La bande <c>i</c> est écrasée de
/// <c>δ_i = max(0, δ_c + e_i)</c> : <c>δ_c</c> l'écrasement mesuré au centre, <c>e_i</c> la hauteur de sol de la bande relative au centre (le plan
/// tangent au centre est retiré : la pente passe par la normale et le carrossage, pas par ici). Seules les bandes qui touchent portent ; la force verticale
/// est <c>(k / b) Σ δ_i = k δ_eq</c>, l'écrasement équivalent <c>δ_eq = Σ δ_i / b</c> remplace l'écrasement unique en aval (suspension, ceinture).
/// La part de la bande est <c>δ_i / Σ δ</c> ; le centre de poussée est décalé de <c>d = Σ part_i y_i</c> (y positif à gauche).
/// Fonctions pures, sans état : le simulateur ne fait que les appeler.
/// </summary>
internal static class RibGroundLaw
{
    /// <summary>Borne de la hauteur d'une bande relative au centre (m) : un mur ou un trou de plus de 10 cm ne change pas la loi (la bande touche ou ne touche pas).</summary>
    internal const float MaxHeightMeters = .10f;

    /// <summary>Écart latéral (m) sous lequel le sol est tenu pour plan hors des vibreurs, et plage (m) de la montée progressive jusqu'au plein effet.</summary>
    internal const float ZoneStartMeters = .002f, ZoneRangeMeters = .004f;

    /// <summary>Poids d'un point d'échantillonnage dans une bande (règle des trapèzes) : milieu ½, bord ¼ (le bord est partagé par deux bandes voisines).</summary>
    internal static float PointWeight(int point) => (point & 1) == 1 ? .5f : .25f;

    /// <summary>
    /// Bandes qui reçoivent le point <paramref name="point"/> (0 à 2b, du bord gauche au bord droit : bords aux rangs pairs, milieux aux rangs impairs).
    /// -1 : pas de bande de ce côté (bord extérieur du pneu).
    /// </summary>
    internal static void PointBands(int point, int bands, out int first, out int second)
    {
        if ((point & 1) == 1) { first = (point - 1) / 2; second = -1; return; }
        int edge = point / 2;
        first = edge - 1;
        second = edge < bands ? edge : -1;
    }

    /// <summary>Montée progressive (0 à 1, lissée) de l'effet par bande avec l'écart latéral du sol : 0 sous <see cref="ZoneStartMeters"/>.</summary>
    internal static float ZoneRamp(float deviationMeters)
    {
        float x = Math.Clamp((MathF.Abs(deviationMeters) - ZoneStartMeters) / ZoneRangeMeters, 0f, 1f);
        return x * x * (3f - 2f * x);
    }

    /// <summary>Ordonnée latérale du centre de la bande <paramref name="band"/> (m, + à gauche), bande 0 du côté gauche.</summary>
    internal static float BandCenter(int band, int bands, float bandWidthMeters) => bandWidthMeters * ((bands - 1) * .5f - band);

    /// <summary>
    /// Hauteur moyenne de chaque bande (règle des trapèzes sur les <c>2b + 1</c> points d'échantillonnage, un bord sur deux commun à deux bandes) ;
    /// un point sans sol est ignoré et les poids restants renormalisés ; une bande sans aucun point est invalide.
    /// </summary>
    internal static void BandHeights(ReadOnlySpan<float> pointHeights, ReadOnlySpan<bool> pointValid, int bands, Span<float> heights, Span<bool> valid)
    {
        for (int b = 0; b < bands; b++)
        {
            float sum = 0f, weight = 0f;
            for (int j = 2 * b; j <= 2 * b + 2; j++)
            {
                if (!pointValid[j]) continue;
                float w = PointWeight(j);
                sum += w * pointHeights[j];
                weight += w;
            }
            valid[b] = weight > 0f;
            heights[b] = weight > 0f ? sum / weight : 0f;
        }
    }

    /// <summary>
    /// Écrasement de chaque bande et sa part. <paramref name="rawDeflection"/> : écrasement au centre, négatif si le pneu ne touche pas au centre
    /// (une bande plus haute peut toucher quand même). <paramref name="heightScale"/> : composante verticale de la normale (la hauteur est mesurée
    /// à la verticale, l'écrasement le long de la normale). Renvoie l'écrasement équivalent <c>δ_eq</c> (0 si aucune bande ne touche, parts nulles) ;
    /// <paramref name="shift"/> : décalage latéral du centre de poussée (m, + à gauche) ; <paramref name="touching"/> : part de bandes qui touchent (0 à 1),
    /// pente de la force verticale rapportée à celle du pneu entier. Sol plan (toutes les bandes valides à hauteur nulle) : parts égales, décalage nul,
    /// et <c>δ_eq</c> est exactement <c>max(0, rawDeflection)</c>.
    /// </summary>
    internal static float Distribute(float rawDeflection, ReadOnlySpan<float> heights, ReadOnlySpan<bool> valid, int bands, float bandWidthMeters,
        float heightScale, Span<float> shares, out float shift, out float touching)
    {
        shift = 0f;
        touching = 0f;
        bool flat = true;
        for (int b = 0; b < bands; b++)
            if (!valid[b] || heights[b] != 0f) { flat = false; break; }
        if (flat)
        {
            if (!(rawDeflection > 0f)) { shares.Slice(0, bands).Clear(); return 0f; }
            for (int b = 0; b < bands; b++) shares[b] = 1f / bands;
            touching = 1f;
            return rawDeflection;
        }

        float sum = 0f;
        int count = 0;
        for (int b = 0; b < bands; b++)
        {
            float deflection = 0f;
            if (valid[b])
            {
                float e = Math.Clamp(heights[b], -MaxHeightMeters, MaxHeightMeters) * heightScale;
                deflection = MathF.Max(0f, rawDeflection + e);
            }
            shares[b] = deflection;
            sum += deflection;
            if (deflection > 0f) count++;
        }
        if (!(sum > 0f)) { shares.Slice(0, bands).Clear(); return 0f; }
        for (int b = 0; b < bands; b++)
        {
            shares[b] /= sum;
            shift += shares[b] * BandCenter(b, bands, bandWidthMeters);
        }
        touching = (float)count / bands;
        return sum / bands;
    }
}
