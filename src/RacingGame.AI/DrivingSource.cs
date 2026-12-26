using System.Text.Json;

namespace RacingGame.AI;

/// <summary>
/// Part des fichiers de contenu qui change la conduite d'une IA, réécrite sous une forme unique : noms triés, nombres en valeur, sans blancs. Les
/// empreintes des lignes et des enveloppes en sortent. Une clé inconnue compte toujours : seul un chemin cité ici est ignoré.
/// </summary>
internal static class DrivingSource
{
    /// <summary>
    /// Chemins de <c>vehicle.json</c> que le solveur ne lit pas quand une IA conduit : dégâts (jamais actifs sur ses efforts), limiteur de stand
    /// (jamais demandé), poids du volant (retour de force), bornes du répartiteur (décalage nul), alarmes et jauge de l'écran de bord.
    /// <c>EmpreinteNeutreTests</c> prouve chacun au bit près sur le solveur.
    /// </summary>
    internal static readonly string[] NeutralVehiclePaths =
    [
        "physics.damage", "physics.pitLimiter", "physics.cockpit.steeringWeight",
        "physics.cockpit.brakeBias.minimumOffsetPercent", "physics.cockpit.brakeBias.maximumOffsetPercent", "physics.cockpit.brakeBias.stepPercent",
        "physics.engineThermal.waterAlarmC", "physics.engineThermal.oilAlarmC", "physics.fuel.lowFuelLiters", "physics.fuel.densityKgPerLiter",
    ];

    /// <summary>Clés de <c>stage.json</c> sans effet sur la conduite : le nom affiché et le modèle 3D.</summary>
    private static readonly string[] NeutralStagePaths = ["displayName", "visual"];

    /// <summary><c>physicsModel</c> puis <c>physics</c>, seuls blocs du véhicule que l'IA conduit ; un bloc absent compte pour <c>null</c>.</summary>
    public static byte[] Vehicle(JsonElement root) => Write(writer =>
    {
        writer.WriteStartArray();
        foreach (string name in (ReadOnlySpan<string>)["physicsModel", "physics"])
        {
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out JsonElement node)) WriteValue(writer, node, name, NeutralVehiclePaths);
            else writer.WriteNullValue();
        }
        writer.WriteEndArray();
    });

    public static byte[] Stage(JsonElement root) => Write(writer => WriteValue(writer, root, "", NeutralStagePaths));

    /// <summary>Lit un document avec ou sans marque d'ordre des octets, que le chargeur du véhicule (lecture en flux) accepte.</summary>
    public static JsonDocument Parse(byte[] bytes)
    {
        ReadOnlyMemory<byte> text = bytes;
        if (text.Span.StartsWith(System.Text.Encoding.UTF8.Preamble)) text = text[System.Text.Encoding.UTF8.Preamble.Length..];
        return JsonDocument.Parse(text);
    }

    private static byte[] Write(Action<Utf8JsonWriter> content)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer)) content(writer);
        return buffer.ToArray();
    }

    private static void WriteValue(Utf8JsonWriter writer, JsonElement value, string path, string[] neutral)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (JsonProperty property in value.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    string child = path.Length == 0 ? property.Name : path + "." + property.Name;
                    if (Array.IndexOf(neutral, child) >= 0) continue;
                    writer.WritePropertyName(property.Name);
                    WriteValue(writer, property.Value, child, neutral);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (JsonElement item in value.EnumerateArray()) WriteValue(writer, item, path + "[]", neutral);
                writer.WriteEndArray();
                break;
            // 1300, 1300.0 et 1.3e3 donnent la même voiture.
            case JsonValueKind.Number when value.TryGetDouble(out double number) && double.IsFinite(number):
                writer.WriteNumberValue(number);
                break;
            default:
                value.WriteTo(writer);
                break;
        }
    }
}
