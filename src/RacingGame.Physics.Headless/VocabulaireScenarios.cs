using System.Collections;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using RacingGame.Frontend.Content;
using RacingGame.Host;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Plan 80 : vocabulaire générique de la description de spéciale (<c>StageSceneInfo.Look</c>). L'équivalence compare, matériau par
/// matériau, ce vocabulaire aux anciennes valeurs de <see cref="FrontiereMateriauxAttendus"/> ; « deux clients » exige que chaque valeur
/// de chaque énumération soit traitée par Godot et par l'import Unreal. Les types du vocabulaire sont lus par réflexion.
/// </summary>
internal static class VocabulaireScenarios
{
    private static readonly string[] Enums =
        ["GltfAlphaMode", "ShadowMode", "SurfaceLayerKind", "GroundStyle", "WaterKind", "NodeBehaviorKind", "EmitterKind", "LightKind"];

    /// <summary>Catégories dont l'ordre compte (jets et lumières, publiés dans l'ordre du fichier).</summary>
    private static readonly string[] Ordered = ["emitters", "lights"];

    // ---- équivalence ----

    public static void VerifyEquivalence()
    {
        IContentStore store = new DirectoryContentStore(GameHostScenarios.FindClientRoot());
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
            Add(result, "layers.RoadTone", $"{road.Groups[1].Value}|{tone.GetValueOrDefault("albedo", "-")},{tone.GetValueOrDefault("roughness", "-")}");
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
                "RoadTone" => Fields(layer, "Albedo", "Roughness"),
                _ => "?",
            };
            foreach (string m in Names(layer, "Match")) Add(result, "layers." + kind, $"{m}|{values}");
        }
        if (Get(look, "Ground") is { } ground)
            Add(result, "ground", $"{StyleNumber(Get(ground, "Style"))}|{Text(Get(ground, "Tint"))}|{Text(Get(ground, "MaxLuma"))}|{Text(Get(ground, "Backlight"))}");
        if (Get(look, "Vegetation") is { } vegetation && Get(vegetation, "AlphaCutoffFloor") is { } floor) Add(result, "vegetation", Text(floor));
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

    private static object? Get(object target, string name)
    {
        if (target is JsonElement json)
            return json.TryGetProperty(JsonNamingPolicy.CamelCase.ConvertName(name), out JsonElement member) ? FromJson(member)
                : throw new InvalidOperationException($"clé JSON {name} absente");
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
        float f => FrontiereMateriauxScenarios.N(f),
        Vector2 v => $"{Text(v.X)},{Text(v.Y)}",
        Vector3 v => $"{Text(v.X)},{Text(v.Y)},{Text(v.Z)}",
        ITuple t => string.Join(",", Enumerable.Range(0, t.Length).Select(i => Text(t[i]))),
        string s => s,
        IEnumerable list => string.Join(",", list.Cast<object>().Select(Text)),
        _ => value.ToString() ?? "-",
    };

    // ---- deux clients ----

    /// <summary>
    /// Godot : un <c>case Enum.Valeur</c> par valeur. Unreal : une clé <c>("Enum", "Valeur")</c> dans <c>HANDLERS</c>.
    /// <c>tools/unreal/rg_vocab.py</c> : une entrée <c>"Enum": ("Valeur", …)</c> par énumération, dans l'ordre de déclaration.
    /// </summary>
    public static void VerifyBothClients()
    {
        string unreal = Path.Combine(FrontiereMateriauxScenarios.RepoRoot(), "tools", "unreal");
        string vocabFile = Path.Combine(unreal, "rg_vocab.py");
        string sources = GameHostScenarios.FindClientSources();
        string godot = string.Join('\n', Directory.GetFiles(sources, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Replace('\\', '/').Contains("/obj/") && !f.Replace('\\', '/').Contains("/bin/"))
            .SelectMany(f => FrontiereMateriauxScenarios.CodeLines(f, "//")));
        string handlers = string.Join('\n', Directory.GetFiles(unreal, "*.py").Where(f => Path.GetFileName(f) != "rg_vocab.py")
            .Select(f => string.Join('\n', FrontiereMateriauxScenarios.CodeLines(f, "#")))
            .Where(code => code.Contains("HANDLERS", StringComparison.Ordinal)));
        Dictionary<string, string[]> vocab = [];
        if (File.Exists(vocabFile))
            foreach (Match entry in Regex.Matches(string.Join('\n', FrontiereMateriauxScenarios.CodeLines(vocabFile, "#")), @"[""'](\w+)[""']\s*:\s*[\(\[]([^\)\]]*)[\)\]]"))
                vocab[entry.Groups[1].Value] = [.. Regex.Matches(entry.Groups[2].Value, @"\w+").Select(m => m.Value)];

        List<string> errors = [];
        if (!File.Exists(vocabFile)) errors.Add("tools/unreal/rg_vocab.py absent");
        List<string> absent = [], noCase = [], noHandler = [];
        Type contract = typeof(StageSceneInfo);
        foreach (string name in Enums)
        {
            if (contract.Assembly.GetType($"{contract.Namespace}.{name}") is not { IsEnum: true } type)
            {
                absent.Add(name);
                continue;
            }
            string[] values = Enum.GetNames(type);
            if (File.Exists(vocabFile) && (!vocab.TryGetValue(name, out string[]? listed) || !listed.SequenceEqual(values)))
                errors.Add($"rg_vocab.py périmé pour {name}");
            foreach (string value in values)
            {
                if (!Regex.IsMatch(godot, $@"\bcase\b[^:\n]*\b{name}\.{value}\b")) noCase.Add($"{name}.{value}");
                if (!Regex.IsMatch(handlers, $@"\(\s*[""']{name}[""']\s*,\s*[""']{value}[""']\s*\)\s*(:|\]\s*=)")) noHandler.Add($"{name}.{value}");
            }
        }
        string[] stale = [.. vocab.Keys.Except(Enums)];
        if (stale.Length > 0) errors.Add($"rg_vocab.py : énumération(s) hors vocabulaire : {string.Join(", ", stale)}");
        if (absent.Count > 0) errors.Add($"énumération(s) absente(s) du contrat : {string.Join(", ", absent)}");
        if (noCase.Count > 0) errors.Add($"sans case dans Godot : {string.Join(", ", noCase)}");
        if (noHandler.Count > 0) errors.Add($"sans entrée HANDLERS dans l'import Unreal : {string.Join(", ", noHandler)}");
        Require(errors.Count == 0, string.Join(" ; ", errors));
        Console.WriteLine($"    vocabulaire : {Enums.Length} énumérations traitées par Godot et Unreal");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
