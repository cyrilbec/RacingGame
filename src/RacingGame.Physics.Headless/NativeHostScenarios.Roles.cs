using System.Text.Json;
using RacingGame.Host.Native;

namespace RacingGame.Physics.Headless;

internal static unsafe partial class NativeHostScenarios
{
    private static readonly string[] RoleKeys =
        ["opaque", "road", "fullDetail", "soilLook", "matte", "water", "walls", "posters", "streaks", "underpassCasters", "hiddenNodes", "flagNodes"];

    private static readonly string[] ValueKeys =
        ["grass", "soilOverrides", "walls", "streakStrength", "familiesMinQuality", "roadLook", "multilayer", "slabs", "fountainJets", "lights", "vegetationAlphaFloor"];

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

    private static string Opt(JsonElement e, string key) =>
        e.TryGetProperty(key, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? FrontiereMateriauxScenarios.N(v.GetSingle()) : "-";

    private static string Tunings(JsonElement array) => string.Join(" ", array.EnumerateArray().Select(e => e.GetProperty("material").GetString() + "{"
        + string.Join(";", e.GetProperty("values").EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => p.Name + "=" + Floats(p.Value))) + "}"));

    /// <summary>Même forme canonique que <c>FrontiereMateriauxScenarios.Canon</c>, lue depuis le JSON.</summary>
    private static string CanonJson(string key, JsonElement v)
    {
        static string Number(JsonElement e) => e.ValueKind == JsonValueKind.Null ? "null" : FrontiereMateriauxScenarios.N(e.GetSingle());
        switch (key)
        {
            case "grass":
                return $"{v.GetProperty("style").GetInt32()}|{Number(v.GetProperty("tint"))}|{Number(v.GetProperty("maxLuma"))}|{Number(v.GetProperty("backlight"))}";
            case "soilOverrides":
                return string.Join(";", v.EnumerateArray().Select(o => $"{o.GetProperty("material").GetString()}:{Opt(o, "tile")},{Opt(o, "relief")},{Opt(o, "pebble")},{Opt(o, "tintScale")}"));
            case "walls":
                return v.ValueKind == JsonValueKind.Null ? "null"
                    : $"{Number(v.GetProperty("albedoMax"))}|{Number(v.GetProperty("jointSpacing"))}|{Number(v.GetProperty("top"))}|{Number(v.GetProperty("wear"))}";
            case "streakStrength":
            case "vegetationAlphaFloor":
                return Number(v);
            case "familiesMinQuality":
                return v.ValueKind == JsonValueKind.Null ? "null" : v.GetString() ?? "null";
            case "roadLook":
            case "multilayer":
                return Tunings(v);
            case "slabs":
                return v.ValueKind == JsonValueKind.Null ? "null" : Number(v.GetProperty("tint")) + "|"
                    + string.Join(";", v.GetProperty("cells").EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => p.Name + "=" + Floats(p.Value)));
            case "fountainJets":
                return string.Join(";", v.EnumerateArray().Select(j => Floats(j.GetProperty("at")) + "," + Number(j.GetProperty("height")) + "," + Floats(j.GetProperty("lean"))));
            case "lights":
                return string.Join(";", v.EnumerateArray().Select(l => Floats(l.GetProperty("position")) + "," + Floats(l.GetProperty("color")) + ","
                    + Number(l.GetProperty("range")) + "," + Number(l.GetProperty("energy"))));
            default:
                throw new ArgumentException(key);
        }
    }
}
