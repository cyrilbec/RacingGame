using RacingGame.Physics;
using System.Collections;
using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;
using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Harness;

public static unsafe partial class NativeHostScenarios
{
    // Clés hors vocabulaire : les autres rôles et valeurs sont dans l'objet look.
    private static readonly string[] RoleKeys = ["road", "soilLook", "hiddenNodes"];

    private static readonly string[] ValueKeys = ["multilayer"];

    /// <summary>
    /// Plans 74 et 80 : <c>roles</c>, <c>values</c> et vocabulaire <c>look</c> du JSON de rg_content_describe_stage égaux à ceux du cœur,
    /// version 1, libération sans fuite. Les valeurs du cœur sont comparées aux listes en dur par le palier architecture (FrontiereMateriauxScenarios).
    /// </summary>
    public static void VerifyRolesAndValues()
    {
        var describeStage = (delegate* unmanaged[Cdecl]<byte*, byte*, Exports.RgBlob*, int>)&Exports.ContentDescribeStage;
        string root = GameHostScenarios.FindClientRoot();
        using Utf8 s = new();
        IContentStore store = new DirectoryContentStore(root);
        List<string> errors = [];
        foreach (string id in FrontiereMateriauxAttendus.Roles.Keys)
        {
            using JsonDocument doc = Describe(describeStage, s, root, id, out _);
            JsonElement r = doc.RootElement;
            Require(r.GetProperty("version").GetInt32() == 1, $"{id} : version 1 attendue");
            JsonElement roles = default, values = default;
            Require(r.TryGetProperty("roles", out roles) && r.TryGetProperty("values", out values), $"{id} : clés roles et values absentes");
            StageSceneInfo scene = SessionInfoBuilder.StageScene(store, id) ?? throw new InvalidOperationException($"{id} : description illisible");
            Dictionary<string, IReadOnlyList<string>> coreRoles = new()
            {
                ["road"] = scene.Roles.Road, ["soilLook"] = scene.Roles.SoilLook, ["hiddenNodes"] = scene.Roles.HiddenNodes,
            };
            foreach (string key in RoleKeys)
            {
                Require(roles.TryGetProperty(key, out JsonElement list) && list.ValueKind == JsonValueKind.Array, $"{id} : roles.{key} absent");
                string[] actual = [.. list.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.Object ? $"{e.GetProperty("material").GetString()}|{e.GetProperty("kind").GetString()}" : e.GetString() ?? "")];
                Require(actual.SequenceEqual(coreRoles[key]), $"{id} : roles.{key} égal à la liste du cœur ({actual.Length} noms)");
            }
            foreach (string key in ValueKeys)
            {
                Require(values.TryGetProperty(key, out JsonElement value), $"{id} : values.{key} absent");
                string actual = CanonJson(key, value);
                string expected = Tunings(scene.Values.Multilayer.Select(t => (t.Material, t.Values.Select(v => (v.Key, string.Join(",", v.Value.Select(MateriauxLecture.N)))))));
                Require(actual == expected, $"{id} : values.{key} « {actual} » au lieu de « {expected} »");
            }
            JsonElement look = r.GetProperty("look");
            foreach (System.Reflection.PropertyInfo property in typeof(StageLook).GetProperties())
                SameAsCore(property.GetValue(scene.Look), look.GetProperty(JsonNamingPolicy.CamelCase.ConvertName(property.Name)),
                    $"{id} : look.{property.Name}", errors);
        }
        Require(errors.Count == 0, string.Join(" ; ", errors.Take(10)));
    }

    /// <summary>Chaque propriété de chaque objet du vocabulaire, sans clé en moins ni en trop dans le JSON.</summary>
    private static void SameAsCore(object? core, JsonElement json, string path, List<string> errors)
    {
        if (core is null || core is string || core is Vector2 || core is Vector3 || core is ColorMatrix || core.GetType().IsPrimitive || core.GetType().IsEnum)
        {
            string expected = VocabulaireScenarios.Text(core), actual = VocabulaireScenarios.Text(VocabulaireScenarios.FromJson(json));
            if (expected != actual) errors.Add($"{path} « {actual} » au lieu de « {expected} »");
        }
        else if (core is IEnumerable list)
        {
            object[] items = [.. list.Cast<object>()];
            if (json.ValueKind != JsonValueKind.Array || json.GetArrayLength() != items.Length) errors.Add($"{path} : {items.Length} éléments attendus");
            else for (int i = 0; i < items.Length; i++) SameAsCore(items[i], json[i], $"{path}[{i}]", errors);
        }
        else
        {
            System.Reflection.PropertyInfo[] properties = core.GetType().GetProperties();
            if (json.ValueKind != JsonValueKind.Object || json.EnumerateObject().Count() > properties.Length)
            {
                errors.Add($"{path} : objet à {properties.Length} clés attendu");
                return;
            }
            foreach (System.Reflection.PropertyInfo property in properties)
            {
                if (json.TryGetProperty(JsonNamingPolicy.CamelCase.ConvertName(property.Name), out JsonElement member))
                    SameAsCore(property.GetValue(core), member, $"{path}.{property.Name}", errors);
                else if (property.GetValue(core) is not null) errors.Add($"{path}.{property.Name} absent");
            }
        }
    }

    private static string Floats(JsonElement array) => string.Join(",", array.EnumerateArray().Select(e => MateriauxLecture.N(e.GetSingle())));

    private static string Tunings(IEnumerable<(string Material, IEnumerable<(string Key, string Numbers)> Values)> entries) => string.Join(" ", entries.Select(e =>
        e.Material + "{" + string.Join(";", e.Values.OrderBy(v => v.Key, StringComparer.Ordinal).Select(v => v.Key + "=" + v.Numbers)) + "}"));

    /// <summary>Même forme canonique que <c>FrontiereMateriauxScenarios.Canon</c>, lue depuis le JSON.</summary>
    private static string CanonJson(string key, JsonElement v) => key switch
    {
        "multilayer" => Tunings(v.EnumerateArray().Select(e => (e.GetProperty("material").GetString()!,
            e.GetProperty("values").EnumerateObject().Select(p => (p.Name, Floats(p.Value)))))),
        _ => throw new ArgumentException(key),
    };
}
