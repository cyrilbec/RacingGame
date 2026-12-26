using System.Text;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Scene;
using Xunit;

namespace RacingGame.Frontend.Tests;

/// <summary>Réglages ajoutés pour l'atelier image : clés de <c>look.render</c>, couleur d'un matériau, aperçu d'un texte non écrit.</summary>
public sealed class AspectCircuitTests
{
    /// <summary>Contenu en mémoire : une spéciale sans modèle.</summary>
    private sealed class Memory(string look) : IContentStore
    {
        public string Look { get; set; } = look;
        private static readonly string Path = StageCatalog.PackageDirectory("essai") + "/materials_look.json";
        public bool FileExists(string path) => path == Path;
        public Stream OpenRead(string path) => path == Path ? new MemoryStream(Encoding.UTF8.GetBytes(Look)) : throw new FileNotFoundException(path);
        public IReadOnlyList<string> ListDirectories(string path) => [];
    }

    private static RenderLookSettings Render(string block) =>
        StageLookSettings.Read(new Memory("""{"version": 2, "look": {"render": {"godot": """ + block + "}}}"), "essai").RenderByEngine["godot"];

    [Fact(DisplayName = "aspect : les six réglages d'image ajoutés sont lus et ramenés à leurs bornes")]
    public void Reglages_d_image()
    {
        RenderLookSettings read = Render("""{"saturation": 1.2, "warmth": -0.3, "sunIntensity": 1.5, "ambientIntensity": 0.8, "fogDensity": 2, "glow": 0.5}""");
        Assert.Equal((1.2f, -0.3f, 1.5f, 0.8f, 2f, 0.5f),
            (read.Saturation, read.Warmth, read.SunIntensity, read.AmbientIntensity, read.FogDensity, read.Glow));
        RenderLookSettings high = Render("""{"saturation": 9, "warmth": 9, "sunIntensity": 9, "ambientIntensity": 9, "fogDensity": 99, "glow": 9}""");
        Assert.Equal((2f, 1f, 4f, 4f, 10f, 4f), (high.Saturation, high.Warmth, high.SunIntensity, high.AmbientIntensity, high.FogDensity, high.Glow));
        RenderLookSettings low = Render("""{"saturation": -1, "warmth": -9, "sunIntensity": -1, "ambientIntensity": -1, "fogDensity": -1, "glow": -1}""");
        Assert.Equal((0f, -1f, 0f, 0f, 0f, 0f), (low.Saturation, low.Warmth, low.SunIntensity, low.AmbientIntensity, low.FogDensity, low.Glow));
        RenderLookSettings absent = Render("{}");
        Assert.Equal(default, absent);
    }

    [Fact(DisplayName = "aspect : albedo et tint d'un matériau donnent un facteur linéaire, absent quand ils sont neutres")]
    public void Couleur_d_un_materiau()
    {
        System.Numerics.Vector3 factor = ColorTone.Factor(0.8f, (1.2f, 1f, 0.9f)) ?? throw new InvalidOperationException("facteur attendu");
        Assert.Equal(Math.Pow(0.8 * 1.2, 2.2), factor.X, 1e-5);
        Assert.Equal(Math.Pow(0.8, 2.2), factor.Y, 1e-5);
        Assert.Equal(Math.Pow(0.8 * 0.9, 2.2), factor.Z, 1e-5);
        Assert.Null(ColorTone.Factor(null, null));
        Assert.Null(ColorTone.Factor(1f, (1f, 1f, 1f)));
    }

    [Fact(DisplayName = "aspect : l'aperçu lit le texte fourni sans toucher au fichier")]
    public void Apercu()
    {
        Memory store = new("""{"version": 2, "look": {"exposure": 1}}""");
        StageLookPreview preview = new(store, "essai");
        const string edited = """
            {"version": 2, "look": {"exposure": 1.5}, "vegetation": {"grass": {"gain": 0.7}},
             "materials": [{"match": ["mur"], "albedo": 0.8, "tint": [1, 0.9, 0.8]}]}
            """;
        StageSceneDescription shown = preview.Read(edited);
        Assert.Equal(1.5f, shown.Look.Exposure);
        Assert.Equal(1f, StageLookSettings.Read(store, "essai").Exposure);
        LookMaterial material = Assert.Single(shown.Vocabulary.Materials);
        Assert.Equal(ColorTone.Factor(0.8f, (1f, 0.9f, 0.8f)), material.ColorFactor);
        Assert.Equal(ColorTone.Matrix(0.7f, null, null), shown.Vocabulary.Grass);
    }

    [Theory(DisplayName = "aspect : un texte illisible, périmé ou hors vocabulaire est refusé avec un message")]
    [InlineData("{")]
    [InlineData("""{"version": 1}""")]
    [InlineData("""{"version": 2, "layers": [{"kind": "Inconnu", "match": ["mur"]}]}""")]
    public void Apercu_refuse(string text)
    {
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => new StageLookPreview(new Memory("""{"version": 2}"""), "essai").Read(text));
        Assert.NotEmpty(error.Message);
    }
}
