using System.Numerics;

namespace RacingGame.Frontend.Scene;

/// <summary>Matrice 3x3 de couleur linéaire, ligne par ligne (même forme que celle du contrat d'hôte).</summary>
public readonly record struct ColorMatrix(float M00, float M01, float M02, float M10, float M11, float M12, float M20, float M21, float M22);

/// <summary>
/// Matrice de couleur d'auteur (plan 124) : gain, saturation et teinte perceptuels de <c>materials_look.json</c> convertis ici, une fois, en
/// matrice sur la couleur linéaire. Les clients ne reçoivent que les neuf nombres. Valeur hors bornes : ramenée à la borne.
/// </summary>
public static class ColorTone
{
    private const double Gamma = 2.2;
    private const double WeightR = 0.2126, WeightG = 0.7152, WeightB = 0.0722;

    /// <summary>Facteur perceptuel (0,78 assombrit d'environ 22 %) converti en facteur linéaire.</summary>
    public static float Linear(float perceptual) => (float)Math.Pow(perceptual, Gamma);

    /// <summary>Facteur linéaire par canal d'un gain et d'une teinte perceptuels (sans saturation, donc sans matrice) ; <c>null</c> : rien à appliquer.</summary>
    public static Vector3? Factor(float? gain, (float R, float G, float B)? tint) =>
        Matrix(gain, null, tint) is { } m ? new Vector3(m.M00, m.M11, m.M22) : null;

    /// <summary>Matrice des trois clés ; <c>null</c> si elles sont toutes absentes ou à leur défaut (rien à appliquer).</summary>
    public static ColorMatrix? Matrix(float? gain, float? saturation, (float R, float G, float B)? tint)
    {
        double g = Math.Clamp(gain ?? 1f, 0.3f, 1.5f), s = Math.Clamp(saturation ?? 1f, 0f, 1.5f);
        (float r, float gr, float b) = tint ?? (1f, 1f, 1f);
        double[] t = [Math.Clamp(r, 0.5f, 1.5f), Math.Clamp(gr, 0.5f, 1.5f), Math.Clamp(b, 0.5f, 1.5f)];
        if (g == 1.0 && s == 1.0 && t[0] == 1.0 && t[1] == 1.0 && t[2] == 1.0) return null;
        double linear = Math.Pow(g, Gamma);
        double[] w = [WeightR, WeightG, WeightB];
        float[] m = new float[9];
        for (int i = 0; i < 3; i++)
        {
            double row = linear * Math.Pow(t[i], Gamma);
            for (int j = 0; j < 3; j++) m[i * 3 + j] = (float)(row * (s * (i == j ? 1.0 : 0.0) + (1.0 - s) * w[j]));
        }
        return new ColorMatrix(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8]);
    }
}
