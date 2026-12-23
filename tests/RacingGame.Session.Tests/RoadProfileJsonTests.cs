using System.Text.Json;
using RacingGame.Physics.Track;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Lecture de <c>road_profile.json</c> par le contexte JSON généré : clés anciennes seules, clés nouvelles (<c>variation</c>, <c>patches</c>), contenu livré.</summary>
public sealed class RoadProfileJsonTests
{
    private const string Old = """{"schemaVersion":1,"estimation":true,"seed":3,"sections":[{"fromStationMeters":0,"toStationMeters":500,"amplitudesMeters":[0.0005,0.001,0.002,0]}]}""";

    private static RoadProfileDefinition Read(string json) => JsonSerializer.Deserialize(json, SessionJsonContext.Stage.RoadProfileDefinition)!;

    [Fact(DisplayName = "relief de chaussée : un fichier ancien sans variation ni patches reste lisible")]
    public void OldFile_StaysReadable()
    {
        RoadProfileDefinition definition = Read(Old);
        Assert.Null(definition.Variation);
        Assert.Null(definition.Patches);
        RoadProfileField field = new(definition);
        Assert.True(field.TrySample(100f, 0f, .1f, .1f, out _, out _));
    }

    [Fact(DisplayName = "relief de chaussée : variation et patches lus par le contexte JSON généré")]
    public void NewKeys_AreRead()
    {
        RoadProfileDefinition definition = Read(Old.Replace("\"sections\"", """
            "variation":{"wavelengthMeters":90,"depth":0.9},
            "patches":[{"stationMeters":120,"lengthMeters":3,"minOffsetMeters":-1,"maxOffsetMeters":0.5,"heightMillimeters":-2.5,"rampMeters":0.1,"placement":"ribbons"},
                       {"stationMeters":300,"lengthMeters":1,"minOffsetMeters":-3,"maxOffsetMeters":3,"heightMillimeters":4,"rampMeters":0.05}],
            "sections"
            """));
        Assert.Equal(90f, definition.Variation!.WavelengthMeters);
        Assert.Equal(2, definition.Patches!.Length);
        Assert.Equal("ribbons", definition.Patches[0].Placement);
        Assert.Null(definition.Patches[1].Placement);
        RoadProfileField field = new(definition);
        // La plaque s'ajoute aux ondes du fichier : on compare au même relief sans plaques.
        RoadProfileField waves = new(definition with { Patches = null });
        field.TrySample(121.5f, -.2f, 0f, 0f, out float h, out _);
        waves.TrySample(121.5f, -.2f, 0f, 0f, out float ground, out _);
        Assert.Equal(-.0025f, h - ground, 5);
    }

    [Fact(DisplayName = "relief de chaussée : les road_profile.json livrés se chargent, patches et variation compris")]
    public void ShippedFiles_Load()
    {
        string stages = Path.Combine(TestPaths.Content, "stages");
        int loaded = 0;
        foreach (string file in Directory.GetFiles(stages, "road_profile.json", SearchOption.AllDirectories))
        {
            RoadProfileDefinition definition = Read(File.ReadAllText(file));
            float end = definition.Sections[^1].ToStationMeters;
            RoadProfileField field = new(definition, end);
            Assert.NotNull(definition.Variation);
            RoadProfilePatchDefinition[] patches = Assert.IsType<RoadProfilePatchDefinition[]>(definition.Patches);
            Assert.NotEmpty(patches);
            Assert.All(patches, p => Assert.Contains(p.Placement, new[] { "ribbons", "estimation" }));
            loaded++;
        }
        Assert.True(loaded >= 4, $"{loaded} fichiers lus");
    }
}
