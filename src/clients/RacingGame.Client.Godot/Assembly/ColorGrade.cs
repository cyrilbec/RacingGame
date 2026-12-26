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
    /// <c>ShadowContrast</c> (1 : neutre) multiplie le contraste sous le pivot (inférieur à 1 : ombres relevées) ; <c>Warmth</c> (0 : neutre) tire vers le chaud ou le froid.
    /// </summary>
    internal readonly record struct Parameters(float Contrast, float Saturation, Vector3 Shadows, Vector3 Highlights, float Toe = 0f, float ShadowContrast = 1f, float Warmth = 0f);

    private const float ContrastPivot = 0.45f;
    private const float ToeRange = 0.25f;
    /// <summary>Écart relatif du rouge et du bleu à <c>Warmth</c> = 1.</summary>
    private const float WarmthRange = 0.12f;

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
        v *= new Vector3(1f + WarmthRange * p.Warmth, 1f, 1f - WarmthRange * p.Warmth);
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

    /// <summary>
    /// Table 32³ qui applique <paramref name="p"/> puis <paramref name="shared"/>. Godot échantillonne la table à la couleur même, sans recentrage :
    /// le texel j répond à la couleur (j + 0,5) / taille.
    /// </summary>
    internal static Texture3D Compose(in Parameters p, Texture3D shared)
    {
        int width = shared.GetWidth(), height = shared.GetHeight(), depth = shared.GetDepth();
        Vector3[] source = new Vector3[width * height * depth];
        int at = 0;
        foreach (Image slice in shared.GetData())
        {
            if (slice.IsCompressed()) slice.Decompress();
            slice.Convert(Image.Format.Rgb8);
            byte[] bytes = slice.GetData();
            for (int i = 0; i < width * height; i++) source[at++] = new Vector3(bytes[i * 3], bytes[i * 3 + 1], bytes[i * 3 + 2]);
        }
        global::Godot.Collections.Array<Image> slices = [];
        for (int z = 0; z < Size; z++)
        {
            byte[] bytes = new byte[Size * Size * 3];
            for (int y = 0, o = 0; y < Size; y++)
                for (int x = 0; x < Size; x++, o += 3)
                {
                    Vector3 c = Sample(source, width, height, depth, Grade(new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) / Size, p));
                    bytes[o] = (byte)MathF.Round(c.X); bytes[o + 1] = (byte)MathF.Round(c.Y); bytes[o + 2] = (byte)MathF.Round(c.Z);
                }
            slices.Add(Image.CreateFromData(Size, Size, false, Image.Format.Rgb8, bytes));
        }
        ImageTexture3D lut = new();
        lut.Create(Image.Format.Rgb8, Size, Size, Size, false, slices);
        return lut;
    }

    /// <summary>Interpolation trilinéaire de la carte graphique, bords répétés.</summary>
    private static Vector3 Sample(Vector3[] source, int width, int height, int depth, Vector3 c)
    {
        float x = Math.Clamp(c.X * width - 0.5f, 0f, width - 1), y = Math.Clamp(c.Y * height - 0.5f, 0f, height - 1), z = Math.Clamp(c.Z * depth - 0.5f, 0f, depth - 1);
        int x0 = (int)x, y0 = (int)y, z0 = (int)z;
        int x1 = Math.Min(x0 + 1, width - 1), y1 = Math.Min(y0 + 1, height - 1), z1 = Math.Min(z0 + 1, depth - 1);
        Vector3 At(int i, int j, int k) => source[(k * height + j) * width + i];
        Vector3 Row(int j, int k) => At(x0, j, k).Lerp(At(x1, j, k), x - x0);
        return Row(y0, z0).Lerp(Row(y1, z0), y - y0).Lerp(Row(y0, z1).Lerp(Row(y1, z1), y - y0), z - z0);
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
