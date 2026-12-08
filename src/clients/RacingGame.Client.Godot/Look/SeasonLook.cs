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
    private const string GrassUniform = "rg_grass_green", PaletteFolder = "res://vegetation/palettes";
    private static readonly byte[] Leaves = new byte[SeasonView.MaxSpecies], Autumns = new byte[SeasonView.MaxSpecies], Flushes = new byte[SeasonView.MaxSpecies];
    private static readonly Dictionary<string, Texture2D?> Palettes = [];
    private static float grassGreen = 1f;

    /// <summary>Incrémenté à chaque changement de la vue de saison.</summary>
    internal static int Version { get; private set; }

    /// <summary>Mode 1 : végétation selon la date.</summary>
    internal static bool On { get; private set; }

    internal static float Leaf(int rank) => On && (uint)rank < SeasonView.MaxSpecies ? Leaves[rank] / 255f : 1f;
    internal static float Autumn(int rank) => On && (uint)rank < SeasonView.MaxSpecies ? Autumns[rank] / 255f : 0f;
    internal static float SpringFlush(int rank) => On && (uint)rank < SeasonView.MaxSpecies ? Flushes[rank] / 255f : 0f;

    /// <summary>Palette d'automne <c>vegetation/palettes/&lt;essence&gt;.png</c> ; null si l'essence n'en a pas.</summary>
    internal static Texture2D? Palette(string species)
    {
        if (Palettes.TryGetValue(species, out Texture2D? known)) return known;
        string path = $"{PaletteFolder}/{species}.png";
        return Palettes[species] = ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
    }

    /// <summary>À appeler à chaque image : ne fait rien tant que la vue de saison ne change pas.</summary>
    internal static void Present(in SeasonView season)
    {
        bool on = season.Mode != 0;
        float green = on ? Math.Clamp(season.GrassGreen01, 0f, 1f) : 1f;
        ReadOnlySpan<byte> leaf = season.Leaf, autumn = season.Autumn, flush = season.SpringFlush;
        if (on == On && green == grassGreen && leaf.SequenceEqual(Leaves) && autumn.SequenceEqual(Autumns) && flush.SequenceEqual(Flushes)) return;
        On = on;
        grassGreen = green;
        leaf.CopyTo(Leaves);
        autumn.CopyTo(Autumns);
        flush.CopyTo(Flushes);
        RenderingServer.GlobalShaderParameterSet(GrassUniform, green);
        Version++;
    }
}
