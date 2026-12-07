using System.Text.Json;
using RacingGame.Host.Native;

namespace RacingGame.Physics.Headless;

internal static unsafe partial class NativeHostScenarios
{
    // Clés hors vocabulaire : les autres rôles et valeurs sont exigés sur Look (VocabulaireScenarios).
    private static readonly string[] RoleKeys = ["road", "soilLook", "hiddenNodes"];

    private static readonly string[] ValueKeys = ["multilayer"];

    /// <summary>Plan 74 : <c>roles</c> et <c>values</c> du JSON de rg_content_describe_stage (Sebring, Road Atlanta) égaux aux listes et valeurs en dur, version 1, libération sans fuite.</summary>
    public static void VerifyRolesAndValues()
    {
        var describeStage = (delegate* unmanaged[Cdecl]<byte*, byte*, Exports.RgBlob*, int>)&Exports.ContentDescribeStage;
        string root = GameHostScenarios.FindClientRoot();
        using Utf8 s = new();
        foreach (string id in new[] { "sebring", "road_atlanta" })
        {
            using JsonDocument doc = Describe(describeStage, s, root, id, out _);
            JsonElement r = doc.RootElement;
            Require(r.GetProperty("version").GetInt32() == 1, $"{id} : version 1 attendue");
            JsonElement roles = default, values = default;
            Require(r.TryGetProperty("roles", out roles) && r.TryGetProperty("values", out values), $"{id} : clés roles et values absentes");
            foreach (string key in RoleKeys)
            {
                Require(roles.TryGetProperty(key, out JsonElement list) && list.ValueKind == JsonValueKind.Array, $"{id} : roles.{key} absent");
                string[] actual = [.. list.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.Object ? $"{e.GetProperty("material").GetString()}|{e.GetProperty("kind").GetString()}" : e.GetString() ?? "")];
                Require(actual.SequenceEqual(FrontiereMateriauxAttendus.Roles[id][key]), $"{id} : roles.{key} égal à la liste en dur ({actual.Length} noms)");
            }
            foreach (string key in ValueKeys)
            {
                Require(values.TryGetProperty(key, out JsonElement value), $"{id} : values.{key} absent");
                string actual = CanonJson(key, value);
                Require(actual == FrontiereMateriauxAttendus.Values[id][key], $"{id} : values.{key} « {actual} » au lieu de « {FrontiereMateriauxAttendus.Values[id][key]} »");
            }
        }
    }

    private static string Floats(JsonElement array) => string.Join(",", array.EnumerateArray().Select(e => FrontiereMateriauxScenarios.N(e.GetSingle())));

    private static string Tunings(JsonElement array) => string.Join(" ", array.EnumerateArray().Select(e => e.GetProperty("material").GetString() + "{"
        + string.Join(";", e.GetProperty("values").EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => p.Name + "=" + Floats(p.Value))) + "}"));

    /// <summary>Même forme canonique que <c>FrontiereMateriauxScenarios.Canon</c>, lue depuis le JSON.</summary>
    private static string CanonJson(string key, JsonElement v) => key switch
    {
        "multilayer" => Tunings(v),
        _ => throw new ArgumentException(key),
    };
}
