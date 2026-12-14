using Godot;

namespace RacingGame.Client.Godot;

/// <summary>
/// Étalonnage : LUT 32³ calculée au démarrage et posée dans <c>Environment.AdjustmentColorCorrection</c>.
/// Entrée et sortie en valeurs d'affichage (après le tonemapping) ; identité = coordonnées du texel.
/// </summary>
internal static class ColorGrade
{
    internal const int Size = 32;

    /// <summary>
    /// Paramètres de l'étalonnage ; les valeurs neutres laissent la couleur inchangée. <c>Toe</c> (0 : neutre) assombrit les tons les plus sombres ;
    /// <c>ShadowContrast</c> (1 : neutre) multiplie le contraste sous le pivot (inférieur à 1 : ombres relevées).
    /// </summary>
    internal readonly record struct Parameters(float Contrast, float Saturation, Vector3 Shadows, Vector3 Highlights, float Toe = 0f, float ShadowContrast = 1f);

    private const float ContrastPivot = 0.45f;
    private const float ToeRange = 0.25f;

    /// <summary>Réglage retenu.</summary>
    internal static readonly Parameters Retained = new(1.06f, 1.04f, new Vector3(0.98f, 1.00f, 1.03f), new Vector3(1.03f, 1.00f, 0.97f));

    internal static readonly Parameters Neutral = new(1f, 1f, Vector3.One, Vector3.One);

    private static Texture3D? _lut;
    private static Parameters _lutParameters;

    /// <summary>LUT de l'étalonnage du circuit chargé (<see cref="StageLook.Grade"/>), reconstruite seulement si les paramètres changent ; journal <c>GRADE identite=</c> à chaque construction.</summary>
    internal static Texture3D Lut
    {
        get
        {
            Parameters wanted = StageLook.Grade();
            if (_lut is null || _lutParameters != wanted) { _lut = Build(wanted); _lutParameters = wanted; }
            return _lut;
        }
    }

    /// <summary>Écart maximal, en niveaux 8 bits, entre l'étalonnage de <paramref name="p"/> et le réglage retenu. 0 : sortie identique.</summary>
    internal static float MaxDeviationFromRetained(in Parameters p)
    {
        float max = 0f;
        for (int z = 0; z < Size; z++)
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector3 id = Texel(x, y, z);
                    Vector3 a = Grade(id, Retained), b = Grade(id, p);
                    max = Mathf.Max(max, Mathf.Max(Mathf.Abs(Quantize(a.X) - Quantize(b.X)),
                        Mathf.Max(Mathf.Abs(Quantize(a.Y) - Quantize(b.Y)), Mathf.Abs(Quantize(a.Z) - Quantize(b.Z)))));
                }
        return max;
    }

    /// <summary>Applique l'étalonnage à une couleur d'affichage (0..1), résultat limité à [0, 1].</summary>
    internal static Vector3 Grade(Vector3 c, in Parameters p)
    {
        float lum = Luminance(c);
        float shadowContrast = p.Contrast * p.ShadowContrast;
        Vector3 v = new(
            ContrastPivot + (c.X - ContrastPivot) * (c.X < ContrastPivot ? shadowContrast : p.Contrast),
            ContrastPivot + (c.Y - ContrastPivot) * (c.Y < ContrastPivot ? shadowContrast : p.Contrast),
            ContrastPivot + (c.Z - ContrastPivot) * (c.Z < ContrastPivot ? shadowContrast : p.Contrast));
        if (p.Toe > 0f) v *= 1f - p.Toe * (1f - Smoothstep(0f, ToeRange, lum));
        v = new Vector3(lum, lum, lum) + (v - new Vector3(lum, lum, lum)) * p.Saturation;
        float wShadow = 1f - Smoothstep(0f, 0.5f, lum);
        float wHighlight = Smoothstep(0.5f, 1f, lum);
        v *= Vector3.One.Lerp(p.Shadows, wShadow);
        v *= Vector3.One.Lerp(p.Highlights, wHighlight);
        return new Vector3(Math.Clamp(v.X, 0f, 1f), Math.Clamp(v.Y, 0f, 1f), Math.Clamp(v.Z, 0f, 1f));
    }

    /// <summary>Écart maximal, en niveaux 8 bits (0..255), entre l'identité et la sortie quantifiée, paramètres neutres. Critère : ≤ 1.</summary>
    internal static float MaxIdentityError()
    {
        float max = 0f;
        for (int z = 0; z < Size; z++)
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector3 id = Texel(x, y, z);
                    Vector3 o = Grade(id, Neutral);
                    float dx = Mathf.Abs(Quantize(o.X) - Quantize(id.X)), dy = Mathf.Abs(Quantize(o.Y) - Quantize(id.Y)), dz = Mathf.Abs(Quantize(o.Z) - Quantize(id.Z));
                    max = Mathf.Max(max, Mathf.Max(dx, Mathf.Max(dy, dz)));
                }
        return max;
    }

    private static Texture3D Build(Parameters p)
    {
        global::Godot.Collections.Array<Image> slices = [];
        for (int z = 0; z < Size; z++)
        {
            Image img = Image.CreateEmpty(Size, Size, false, Image.Format.Rgb8);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector3 o = Grade(Texel(x, y, z), p);
                    img.SetPixel(x, y, new Color(o.X, o.Y, o.Z));
                }
            slices.Add(img);
        }
        GD.Print($"GRADE identite={MaxIdentityError():F0} ecartRetenu={MaxDeviationFromRetained(p):F0}");
        ImageTexture3D lut = new();
        lut.Create(Image.Format.Rgb8, Size, Size, Size, false, slices);
        return lut;
    }

    private static Vector3 Texel(int x, int y, int z)
    {
        float s = Size - 1;
        return new Vector3(x / s, y / s, z / s);
    }

    private static float Quantize(float v) => MathF.Round(Math.Clamp(v, 0f, 1f) * 255f);

    private static float Luminance(Vector3 c) => 0.2126f * c.X + 0.7152f * c.Y + 0.0722f * c.Z;

    private static float Smoothstep(float e0, float e1, float x)
    {
        float t = Math.Clamp((x - e0) / (e1 - e0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
