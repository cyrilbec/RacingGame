using RacingGame.Physics;
using System.Collections;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using RacingGame.Frontend.Content;
using RacingGame.Host;

namespace RacingGame.Harness;

/// <summary>
/// Plan 80 : vocabulaire générique de la description de spéciale (<c>StageSceneInfo.Look</c>). L'équivalence compare, matériau par
/// matériau, ce vocabulaire aux anciennes valeurs de <see cref="FrontiereMateriauxAttendus"/> ; « tous les clients » exige que chaque valeur
/// de chaque énumération soit traitée par chaque client du registre. Les types du vocabulaire sont lus par réflexion.
/// </summary>
public static class VocabulaireScenarios
{
    private static readonly string[] Enums =
        ["GltfAlphaMode", "ShadowMode", "SurfaceLayerKind", "GroundStyle", "WaterKind", "NodeBehaviorKind", "TracksideBehaviorKind", "EmitterKind", "LightKind"];

    /// <summary>Catégories dont l'ordre compte (jets et lumières, publiés dans l'ordre du fichier).</summary>
    private static readonly string[] Ordered = ["emitters", "lights"];

    // ---- équivalence ----

    public static void VerifyEquivalence()
    {
        IContentStore store = new FrozenLookStore(GameHostScenarios.FindClientRoot());
        System.Reflection.PropertyInfo property = typeof(StageSceneInfo).GetProperty("Look")
            ?? throw new InvalidOperationException("StageSceneInfo.Look absent : la description ne publie pas le vocabulaire générique");
        List<string> errors = [];
        foreach (string id in FrontiereMateriauxAttendus.Roles.Keys)
        {
            StageSceneInfo scene = SessionInfoBuilder.StageScene(store, id) ?? throw new InvalidOperationException($"{id} : description illisible");
            object look = property.GetValue(scene) ?? throw new InvalidOperationException($"{id} : StageSceneInfo.Look est null");
            errors.AddRange(Differences(id, look));
        }
        Require(errors.Count == 0, string.Join(" ; ", errors));
        Console.WriteLine($"    vocabulaire : {FrontiereMateriauxAttendus.Roles.Count} circuits, écart zéro");
    }

    /// <summary>
    /// <c>WindSway</c> prend chaque nœud pour un seul drapeau et met l'ondulation à l'échelle de sa longueur : un nœud qui regroupe des
    /// drapeaux éloignés les projette à des dizaines de mètres de leurs mâts.
    /// </summary>
    public static void VerifyFlagSize()
    {
        const float maxMeters = 10f;
        IContentStore store = new DirectoryContentStore(GameHostScenarios.FindClientRoot());
        List<string> errors = [];
        int flags = 0;
        foreach (string id in FrontiereMateriauxAttendus.Roles.Keys)
        {
            StageSceneInfo scene = SessionInfoBuilder.StageScene(store, id) ?? throw new InvalidOperationException($"{id} : description illisible");
            HashSet<string> names = [.. scene.Look!.Nodes.Where(n => n.Kind == NodeBehaviorKind.WindSway).SelectMany(n => n.Nodes)];
            if (names.Count == 0) continue;
            using Stream stream = store.OpenRead($"stages/{id}/{id}.glb");
            byte[] header = new byte[20];
            stream.ReadExactly(header);
            byte[] json = new byte[BitConverter.ToInt32(header, 12)];
            stream.ReadExactly(json);
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            foreach (JsonElement node in root.GetProperty("nodes").EnumerateArray())
            {
                if (!node.TryGetProperty("mesh", out JsonElement mesh) || !node.TryGetProperty("name", out JsonElement name)
                    || !names.Contains(name.GetString()!)) continue;
                Vector3 min = new(float.MaxValue), max = new(float.MinValue);
                foreach (JsonElement primitive in root.GetProperty("meshes")[mesh.GetInt32()].GetProperty("primitives").EnumerateArray())
                {
                    JsonElement accessor = root.GetProperty("accessors")[primitive.GetProperty("attributes").GetProperty("POSITION").GetInt32()];
                    min = Vector3.Min(min, Corner(accessor.GetProperty("min")));
                    max = Vector3.Max(max, Corner(accessor.GetProperty("max")));
                }
                flags++;
                float span = MathF.Max(max.X - min.X, max.Z - min.Z);
                if (span > maxMeters) errors.Add($"{id} : {name.GetString()} s'étend sur {span:0} m");
            }
        }
        Require(flags > 0, "aucun drapeau au vent trouvé");
        Require(errors.Count == 0, string.Join(" ; ", errors));
        Console.WriteLine($"    drapeaux au vent : {flags}, tous de {maxMeters:0} m au plus");

        static Vector3 Corner(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
    }

    /// <summary>Écarts entre les attendus et un vocabulaire : l'objet du cœur ou l'objet <c>look</c> du JSON natif.</summary>
    internal static List<string> Differences(string id, object look)
    {
        List<string> errors = [];
        Dictionary<string, List<string>> expected = Expected(id), actual = Actual(look);
        foreach (string key in expected.Keys.Union(actual.Keys))
        {
            List<string> e = expected.GetValueOrDefault(key, []), a = actual.GetValueOrDefault(key, []);
            if (!Ordered.Contains(key))
            {
                e.Sort(StringComparer.Ordinal);
                a.Sort(StringComparer.Ordinal);
            }
            if (e.SequenceEqual(a)) continue;
            errors.Add($"{id} : {key} ({a.Count} au lieu de {e.Count} ; manque « {e.Except(a).FirstOrDefault()} », en trop « {a.Except(e).FirstOrDefault()} »)");
        }
        return errors;
    }

    private static void Add(Dictionary<string, List<string>> into, string key, string line)
    {
        if (!into.TryGetValue(key, out List<string>? lines)) into[key] = lines = [];
        lines.Add(line);
    }

    /// <summary>Anciennes valeurs traduites selon contrat-correspondance.md.</summary>
    private static Dictionary<string, List<string>> Expected(string id)
    {
        Dictionary<string, string[]> roles = FrontiereMateriauxAttendus.Roles[id];
        Dictionary<string, string> values = FrontiereMateriauxAttendus.Values[id];
        Dictionary<string, List<string>> result = [];
        foreach (string m in roles["opaque"]) Add(result, "materials.AlphaMode", $"{m}=Opaque");
        foreach (string m in roles["matte"])
        {
            Add(result, "materials.RoughnessFactor", $"{m}=1");
            Add(result, "materials.SpecularFactor", $"{m}=0");
        }
        foreach (string m in roles["posters"]) Add(result, "materials.Anisotropic", $"{m}=True");
        foreach (string m in roles["underpassCasters"]) Add(result, "materials.Shadows", $"{m}=TwoSided");

        // Calques issus des familles (coulures, murs) : MinQuality reprend familiesMinQuality (défaut de Godot : Ultra seul).
        string quality = values["familiesMinQuality"] == "Haut" ? nameof(HostRenderQuality.High) : nameof(HostRenderQuality.Ultra);
        foreach (string m in roles["streaks"]) Add(result, "layers.Streaks", $"{m}|{quality}|{values["streakStrength"]}");
        foreach (string m in roles["walls"]) Add(result, "layers.WallBlocks", $"{m}|{quality}|{values["walls"].Replace('|', ',')}");
        if (values["slabs"] != "null")
        {
            string[] slabs = values["slabs"].Split('|');
            foreach (string[] cell in slabs[1].Split(';').Select(c => c.Split('=')))
                Add(result, "layers.SlabTint", $"{cell[0]}|{slabs[0]}|{cell[1]}");
        }
        foreach (string[] soil in values["soilOverrides"].Split(';', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Split(':')))
            Add(result, "layers.SoilDetail", $"{soil[0]}|{soil[1]}");
        foreach (Match road in Regex.Matches(values["roadLook"], @"\s*([^{}]+)\{([^}]*)\}"))
        {
            Dictionary<string, string> tone = road.Groups[2].Value.Split(';').Select(p => p.Split('=')).ToDictionary(p => p[0], p => p[1]);
            Add(result, "layers.RoadTone", $"{road.Groups[1].Value}|{Diagonal(tone.GetValueOrDefault("color"))},{tone.GetValueOrDefault("roughness", "-")}");
        }

        Add(result, "ground", values["grass"]);
        if (values["vegetationAlphaFloor"] != "null") Add(result, "vegetation", values["vegetationAlphaFloor"]);
        foreach (string water in roles["water"]) Add(result, "water", water);
        foreach (string n in roles["flagNodes"]) Add(result, "nodes.WindSway", n);
        foreach (string n in roles["fullDetail"]) Add(result, "nodes.KeepFullDetail", n);
        foreach (string jet in values["fountainJets"].Split(';', StringSplitOptions.RemoveEmptyEntries)) Add(result, "emitters", "WaterJet," + jet);
        foreach (string light in values["lights"].Split(';', StringSplitOptions.RemoveEmptyEntries)) Add(result, "lights", "Point," + light);
        return result;
    }

    private static Dictionary<string, List<string>> Actual(object look)
    {
        Dictionary<string, List<string>> result = [];
        foreach (object entry in Items(look, "Materials"))
        {
            string[] match = Names(entry, "Match");
            foreach (string field in new[] { "AlphaMode", "AlphaCutoff", "RoughnessFactor", "SpecularFactor", "DoubleSided", "Shadows", "Anisotropic" })
                if (Get(entry, field) is { } value)
                    foreach (string m in match) Add(result, "materials." + field, $"{m}={Text(value)}");
        }
        foreach (object layer in Items(look, "Layers"))
        {
            string kind = Text(Get(layer, "Kind"));
            string values = kind switch
            {
                "Streaks" => $"{Text(Get(layer, "MinQuality"))}|{Text(Get(layer, "Strength"))}",
                "WallBlocks" => $"{Text(Get(layer, "MinQuality"))}|{Fields(layer, "AlbedoMax", "JointSpacing", "Top", "Wear")}",
                "SlabTint" => $"{Text(Get(layer, "Tint"))}|{Text(Get(layer, "Cells"))}",
                "SoilDetail" => Fields(layer, "Tile", "Relief", "Pebble", "TintScale"),
                "RoadTone" => Fields(layer, "Color", "Roughness"),
                _ => "?",
            };
            foreach (string m in Names(layer, "Match")) Add(result, "layers." + kind, $"{m}|{values}");
        }
        if (Get(look, "Ground") is { } ground)
            Add(result, "ground", $"{StyleNumber(Get(ground, "Style"))}|{Text(Get(ground, "Tint"))}|{Text(Get(ground, "MaxLuma"))}|{Text(Get(ground, "Backlight"))}");
        if (Get(look, "Vegetation") is { } vegetation)
        {
            if (Get(vegetation, "AlphaCutoffFloor") is { } floor) Add(result, "vegetation", Text(floor));
            foreach (string name in new[] { "Grass", "Foliage" })
                if (Get(vegetation, name) is { } matrix) Add(result, "vegetation." + name, Text(matrix));
        }
        foreach (object water in Items(look, "Water"))
            foreach (string m in Names(water, "Match")) Add(result, "water", $"{m}|{Text(Get(water, "Kind")).ToLowerInvariant()}");
        foreach (object behavior in Items(look, "Nodes"))
            foreach (string n in Names(behavior, "Nodes")) Add(result, "nodes." + Text(Get(behavior, "Kind")), n);
        foreach (object emitter in Items(look, "Emitters")) Add(result, "emitters", Fields(emitter, "Kind", "At", "Height", "Lean"));
        foreach (object light in Items(look, "Lights")) Add(result, "lights", Fields(light, "Kind", "Position", "Color", "Range", "Energy"));
        return result;
    }

    /// <summary>Le JSON natif écrit le nom du style, le cœur porte l'énumération ; les attendus, son numéro.</summary>
    private static int StyleNumber(object? style) => Convert.ToInt32(style is string name ? Enum.Parse<GroundStyle>(name) : style);

    /// <summary>Matrice diagonale (facteur linéaire) en neuf nombres ; sans valeur : « - » (matrice absente).</summary>
    private static string Diagonal(string? factor) => factor is null ? "-" : factor.Contains(',') ? factor : string.Join(",", Enumerable.Range(0, 9).Select(i => i % 4 == 0 ? factor : "0"));

    /// <summary>Clés omises du JSON natif quand elles sont nulles (matrices de couleur).</summary>
    private static readonly string[] OmittedWhenNull = ["Color", "Grass", "Foliage", "ColorFactor"];

    private static object? Get(object target, string name)
    {
        if (target is JsonElement json)
            return json.TryGetProperty(JsonNamingPolicy.CamelCase.ConvertName(name), out JsonElement member) ? FromJson(member)
                : OmittedWhenNull.Contains(name) ? null : throw new InvalidOperationException($"clé JSON {name} absente");
        return (target.GetType().GetProperty(name) ?? throw new InvalidOperationException($"propriété {target.GetType().Name}.{name} absente")).GetValue(target);
    }

    internal static object? FromJson(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null => null,
        JsonValueKind.Number => value.GetSingle(),
        JsonValueKind.String => value.GetString(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Array => value.EnumerateArray().Select(FromJson).ToList(),
        _ => value,
    };

    private static IEnumerable<object> Items(object target, string name) =>
        Get(target, name) is IEnumerable list ? list.Cast<object>() : throw new InvalidOperationException($"{target.GetType().Name}.{name} n'est pas une liste");

    private static string[] Names(object target, string name) => [.. Items(target, name).Cast<string>()];

    private static string Fields(object target, params string[] names) => string.Join(",", names.Select(n => Text(Get(target, n))));

    /// <summary>Même forme que les attendus : nombre, vecteur, couple ou liste séparés par des virgules ; absent : « - ».</summary>
    internal static string Text(object? value) => value switch
    {
        null => "-",
        float f => MateriauxLecture.N(f),
        Vector2 v => $"{Text(v.X)},{Text(v.Y)}",
        Vector3 v => $"{Text(v.X)},{Text(v.Y)},{Text(v.Z)}",
        ColorMatrix m => string.Join(",", new[] { m.M00, m.M01, m.M02, m.M10, m.M11, m.M12, m.M20, m.M21, m.M22 }.Select(f => Text(f))),
        ITuple t => string.Join(",", Enumerable.Range(0, t.Length).Select(i => Text(t[i]))),
        string s => s,
        IEnumerable list => string.Join(",", list.Cast<object>().Select(Text)),
        _ => value.ToString() ?? "-",
    };

    // ---- tous les clients ----

    /// <summary>Chaque valeur de chaque énumération est traitée par chaque client du registre (<see cref="IClientReader.VocabularyErrors"/>).</summary>
    public static void VerifyAllClients()
    {
        List<string> errors = [], absent = [];
        List<(string Name, string[] Values)> vocabulary = [];
        Type contract = typeof(StageSceneInfo);
        foreach (string name in Enums)
        {
            if (contract.Assembly.GetType($"{contract.Namespace}.{name}") is { IsEnum: true } type) vocabulary.Add((name, Enum.GetNames(type)));
            else absent.Add(name);
        }
        if (absent.Count > 0) errors.Add($"énumération(s) absente(s) du contrat : {string.Join(", ", absent)}");
        foreach (ClientSource client in ClientRegistry.All)
            errors.AddRange(ClientReader.For(client).VocabularyErrors(vocabulary).Select(e => $"{client.Name} : {e}"));
        Require(errors.Count == 0, string.Join(" ; ", errors));
        Console.WriteLine($"    vocabulaire : {Enums.Length} énumérations traitées par {string.Join(", ", ClientRegistry.All.Select(c => c.Name))}");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
