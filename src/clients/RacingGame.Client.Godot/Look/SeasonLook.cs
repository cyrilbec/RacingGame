using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Look;

/// <summary>
/// Saison de la végétation côté Godot (plan 91, contrat-vue-saisons.md) : garde la dernière <see cref="SeasonView"/> reçue, pose la
/// verdure de l'herbe (uniforme global <c>rg_grass_green</c>) et expose les facteurs par rang d'essence. <see cref="Version"/> change
/// quand la vue change (une fois par jour local) : <c>VegetationField</c> repose alors ses uniformes. Mode 0 : valeurs neutres, rendu d'origine.
/// </summary>
internal static class SeasonLook
{
    private const string GrassUniform = "rg_grass_green", FarUniform = "rg_season_far", PaletteFolder = "res://vegetation/palettes";
    private static readonly byte[] Leaves = new byte[SeasonView.MaxSpecies], Autumns = new byte[SeasonView.MaxSpecies], Flushes = new byte[SeasonView.MaxSpecies], Blooms = new byte[SeasonView.MaxSpecies];
    private static (string Species, int Rank, int Count)[] forest = [];
    private static readonly Dictionary<string, Texture2D?> Palettes = [];
    private static float grassGreen = 1f;

    /// <summary>Incrémenté à chaque changement de la vue de saison.</summary>
    internal static int Version { get; private set; }

    /// <summary>Mode 1 : végétation selon la date.</summary>
    internal static bool On { get; private set; }

    internal static float Leaf(int rank) => On && (uint)rank < SeasonView.MaxSpecies ? Leaves[rank] / 255f : 1f;
    internal static float Autumn(int rank) => On && (uint)rank < SeasonView.MaxSpecies ? Autumns[rank] / 255f : 0f;
    internal static float Bloom(int rank) => On && (uint)rank < SeasonView.MaxSpecies ? Blooms[rank] / 255f : 0f;
    internal static float SpringFlush(int rank) => On && (uint)rank < SeasonView.MaxSpecies ? Flushes[rank] / 255f : 0f;

    /// <summary>Palette d'automne <c>vegetation/palettes/&lt;essence&gt;.png</c> ; null si l'essence n'en a pas.</summary>
    internal static Texture2D? Palette(string species)
    {
        if (Palettes.TryGetValue(species, out Texture2D? known)) return known;
        string path = $"{PaletteFolder}/{species}.png";
        return Palettes[species] = ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
    }

    /// <summary>
    /// Arbres du circuit par essence (rang, nombre d'arbres de <c>vegetation.json</c>) : sert à teinter le vert résiduel du terrain lointain
    /// (<c>rg_season_far</c>, plan 92). Liste vide : aucun arbre, terrain inchangé. Une essence à palette d'automne est caduque ; sans palette, elle est persistante.
    /// </summary>
    internal static void UseForest(IEnumerable<(string Species, int Rank, int Count)> trees)
    {
        forest = [.. trees];
        UpdateFar();
    }

    /// <summary>
    /// Terrain lointain : w = somme(n_i max(Autumn_i, 1 - Leaf_i)) / somme(n) sur les caduques i (les autres comptent au dénominateur seulement) ;
    /// teinte = moyenne des couleurs médianes des palettes pondérée par n_i Autumn_i, brun gris vers l'hiver. Mode 0 : w = 0.
    /// </summary>
    private static void UpdateFar()
    {
        double total = 0, weight = 0, red = 0, green = 0, blue = 0;
        Color winter = new Color(0.36f, 0.31f, 0.26f).SrgbToLinear();
        if (On)
            foreach ((string species, int rank, int count) in forest)
            {
                total += count;
                float autumn = Autumn(rank), gone = Math.Max(autumn, 1f - Leaf(rank));
                if (gone <= 0f || Palette(species) is not { } palette) continue;
                Color mid = PaletteMedian(palette);
                Color tone = winter.Lerp(mid, autumn / gone);
                double share = count * gone;
                weight += share;
                red += tone.R * share;
                green += tone.G * share;
                blue += tone.B * share;
            }
        Vector4 far = weight > 0 && total > 0 ? new Vector4((float)(red / weight), (float)(green / weight), (float)(blue / weight), (float)(weight / total)) : Vector4.Zero;
        RenderingServer.GlobalShaderParameterSet(FarUniform, far);
    }

    private static readonly Dictionary<Texture2D, Color> Medians = [];

    /// <summary>Couleur au milieu de la palette (luminance 0,5), en linéaire ; gris moyen si l'image est illisible.</summary>
    private static Color PaletteMedian(Texture2D palette)
    {
        if (Medians.TryGetValue(palette, out Color known)) return known;
        Image? image = palette.GetImage();
        if (image is { } && image.IsCompressed()) image.Decompress();
        Color mid = image is null ? new Color(0.5f, 0.4f, 0.25f) : image.GetPixel(image.GetWidth() / 2, image.GetHeight() / 2).SrgbToLinear();
        return Medians[palette] = mid;
    }

    /// <summary>À appeler à chaque image : ne fait rien tant que la vue de saison ne change pas.</summary>
    internal static void Present(in SeasonView season)
    {
        bool on = season.Mode != 0;
        float green = on ? Math.Clamp(season.GrassGreen01, 0f, 1f) : 1f;
        ReadOnlySpan<byte> leaf = season.Leaf, autumn = season.Autumn, flush = season.SpringFlush, bloom = season.Bloom;
        if (on == On && green == grassGreen && leaf.SequenceEqual(Leaves) && autumn.SequenceEqual(Autumns) && flush.SequenceEqual(Flushes) && bloom.SequenceEqual(Blooms)) return;
        On = on;
        grassGreen = green;
        leaf.CopyTo(Leaves);
        autumn.CopyTo(Autumns);
        flush.CopyTo(Flushes);
        bloom.CopyTo(Blooms);
        UpdateFar();
        RenderingServer.GlobalShaderParameterSet(GrassUniform, green);
        Version++;
    }
}
