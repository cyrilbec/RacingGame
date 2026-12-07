using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Scene;

namespace RacingGame.Frontend.Wildlife;

/// <summary>Seul lecteur de <c>wildlife/species.json</c>, <c>wildlife/&lt;id&gt;/rig.json</c> et <c>wildlife.json</c> d'une spéciale.</summary>
public static class WildlifeData
{
    private const string Library = "wildlife";
    private const string StageFileName = "wildlife.json";
    private const int SchemaVersion = 1;

    /// <summary>Oiseaux de la spéciale ; null sans <c>wildlife.json</c>.</summary>
    /// <exception cref="InvalidDataException">Fichier illisible, version inconnue, espèce inconnue ou valeur incohérente.</exception>
    public static BirdWorldDefinition? TryLoad(IContentStore content, string stageId)
    {
        string stagePath = $"{StageCatalog.PackageDirectory(stageId)}/{StageFileName}";
        if (!content.FileExists(stagePath)) return null;
        List<BirdSpecies> registry = ReadSpecies(content);
        return Parse(stagePath, () =>
        {
            using JsonDocument document = SceneJson.Open(content, stageId, StageFileName) ?? throw new InvalidDataException("JSON illisible.");
            JsonElement root = Versioned(document);
            List<(string Id, int Species, BirdSite Home, BirdSite? Alternate)> groups = [];
            foreach (JsonElement g in Items(root, "groups"))
            {
                string id = Text(g, "id");
                int species = Find(registry, Text(g, "species"), soar: false);
                BirdSite home = Site(g.GetProperty("home"));
                BirdSite? alternate = g.TryGetProperty("alternate", out JsonElement a) ? Site(a) : null;
                if (alternate is not null && alternate.Spots.Count != home.Spots.Count)
                    throw new InvalidDataException($"Groupe '{id}' : alternate doit avoir {home.Spots.Count} points.");
                groups.Add((id, species, home, alternate));
            }
            List<(int Species, Vector3 Center, float Radius, int Count)> soar = [];
            foreach (JsonElement s in Items(root, "soar"))
            {
                int species = Find(registry, Text(s, "species"), soar: true);
                float radius = Number(s, "radiusMeters");
                int count = s.GetProperty("count").GetInt32();
                if (radius <= 0f || count <= 0) throw new InvalidDataException("Zone de vol plané : rayon et effectif positifs.");
                soar.Add((species, Position(s), radius, count));
            }
            // Indices du registre vers ceux des seules espèces utilisées.
            int[] used = [.. groups.Select(g => g.Species).Concat(soar.Select(s => s.Species)).Distinct().Order()];
            return new BirdWorldDefinition(
                [.. used.Select(i => registry[i] with { Rig = ReadRig(content, registry[i].Id) })],
                [.. groups.Select(g => new BirdGroup(g.Id, Array.IndexOf(used, g.Species), g.Home, g.Alternate))],
                [.. soar.Select(s => new SoarArea(Array.IndexOf(used, s.Species), s.Center, s.Radius, s.Count))],
                root.GetProperty("seed").GetInt32());
        });
    }

    private static List<BirdSpecies> ReadSpecies(IContentStore content)
    {
        const string path = Library + "/species.json";
        return Parse(path, () =>
        {
            using Stream stream = content.OpenRead(path);
            using JsonDocument document = JsonDocument.Parse(stream);
            List<BirdSpecies> species = [];
            foreach (JsonElement s in Items(Versioned(document), "species"))
            {
                string id = Text(s, "id");
                BirdKind kind = Text(s, "kind") switch
                {
                    "ground" => BirdKind.Ground,
                    "perch" => BirdKind.Perch,
                    "soar" => BirdKind.Soar,
                    string other => throw new InvalidDataException($"Espèce '{id}' : kind '{other}' inconnu."),
                };
                if (species.Any(x => x.Id == id)) throw new InvalidDataException($"Espèce '{id}' en double.");
                species.Add(new BirdSpecies(id, kind, Number(s, "flushHorizonSeconds"), Number(s, "flushRadiusMeters"),
                    Number(s, "nearRadiusMeters"), Number(s, "cruiseMps"), Number(s, "climbMeters"), Number(s, "staggerSeconds"),
                    Number(s, "calmMinSeconds"), Number(s, "calmMaxSeconds"), Number(s, "flapHz"), Number(s, "glide01"),
                    Number(s, "rainShelterPercent"), Number(s, "wingspanMeters"), Number(s, "lengthMeters")));
            }
            return species;
        });
    }

    private static BirdRig ReadRig(IContentStore content, string id)
    {
        string path = $"{Library}/{id}/rig.json";
        if (!content.FileExists(path)) return default;
        return Parse(path, () =>
        {
            using Stream stream = content.OpenRead(path);
            using JsonDocument document = JsonDocument.Parse(stream);
            JsonElement r = document.RootElement;
            return new BirdRig(Number(r, "shoulderHalfWidthMeters"), Number(r, "shoulderHeightMeters"), Number(r, "halfSpanMeters"),
                Number(r, "neckForwardMeters"), Number(r, "neckHeightMeters"), Number(r, "headPitchDownDeg"));
        });
    }

    private static T Parse<T>(string path, Func<T> read)
    {
        try
        {
            return read();
        }
        catch (Exception e) when (e is InvalidDataException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException($"{path} : {e.Message}", e);
        }
    }

    private static JsonElement Versioned(JsonDocument document)
    {
        int version = document.RootElement.GetProperty("schemaVersion").GetInt32();
        return version == SchemaVersion ? document.RootElement : throw new InvalidDataException($"schemaVersion {version} inconnue.");
    }

    // Liste absente : vide.
    private static IEnumerable<JsonElement> Items(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out JsonElement items) ? items.EnumerateArray() : [];

    private static string Text(JsonElement parent, string name) =>
        parent.GetProperty(name).GetString() ?? throw new InvalidDataException($"'{name}' nul.");

    private static float Number(JsonElement parent, string name)
    {
        float value = parent.GetProperty(name).GetSingle();
        return float.IsFinite(value) ? value : throw new InvalidDataException($"'{name}' non fini.");
    }

    private static Vector3 Position(JsonElement e) => new(Number(e, "x"), Number(e, "y"), Number(e, "z"));

    private static BirdSite Site(JsonElement site)
    {
        BirdSpot[] spots = [.. site.GetProperty("spots").EnumerateArray().Select(s => new BirdSpot(Position(s), Number(s, "yaw")))];
        return spots.Length > 0 ? new BirdSite(spots) : throw new InvalidDataException("Site sans point.");
    }

    private static int Find(List<BirdSpecies> registry, string id, bool soar)
    {
        int index = registry.FindIndex(s => s.Id == id);
        if (index < 0) throw new InvalidDataException($"Espèce '{id}' inconnue.");
        if (registry[index].Kind == BirdKind.Soar != soar)
            throw new InvalidDataException($"Espèce '{id}' : {(soar ? "seule une espèce soar vole en zone" : "une espèce soar ne forme pas de groupe")}.");
        return index;
    }
}
