using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CarWorkshop;

/// <summary>Nombres d'un JSON désignés par un chemin (<c>physics.suspension.front.kinematics.upperOuter[0]</c>).</summary>
public static class JsonPath
{
    private static readonly JsonReaderOptions Lenient = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    public static double? Read(JsonNode? root, string path)
    {
        foreach (object part in Split(path))
        {
            root = (part, root) switch
            {
                (string key, JsonObject o) => o[key],
                (int index, JsonArray a) when index < a.Count => a[index],
                _ => null
            };
            if (root is null) return null;
        }
        return root is JsonValue v && v.GetValueKind() == JsonValueKind.Number ? v.GetValue<double>() : null;
    }

    /// <summary>Écrit la valeur ; les objets manquants sont créés, jamais les éléments d'un tableau.</summary>
    public static void Write(JsonNode root, string path, double value)
    {
        object[] parts = [.. Split(path)];
        JsonNode at = root;
        for (int i = 0; i < parts.Length - 1; i++)
            at = parts[i] switch
            {
                string key when at is JsonObject o => o[key] ?? (o[key] = new JsonObject()),
                int index when at is JsonArray a && index < a.Count => a[index]!,
                _ => throw new InvalidDataException($"{path} : chemin absent du véhicule.")
            };
        if (parts[^1] is string last && at is JsonObject parent) parent[last] = value;
        else if (parts[^1] is int slot && at is JsonArray list && slot < list.Count) list[slot] = value;
        else throw new InvalidDataException($"{path} : chemin absent du véhicule.");
    }

    /// <summary>
    /// Même écriture dans le texte du fichier : seuls les nombres changés bougent, le reste (mise en page, commentaires) est gardé.
    /// </summary>
    public static string Edit(string text, string path, double value)
    {
        string number = Format(value);
        object[] parts = [.. Split(path)];
        byte[] utf8 = Encoding.UTF8.GetBytes(text);
        for (int depth = parts.Length; depth >= 0; depth--)
        {
            if (Locate(utf8, parts.AsSpan(0, depth)) is not { } found) continue;
            if (depth == parts.Length) return Splice(utf8, found.Start, found.End, number);
            // Clé absente : insérée en tête du premier parent présent, avec les objets intermédiaires.
            if (utf8[found.Start] != (byte)'{' || parts[depth..].Any(p => p is not string)) break;
            string json = number;
            for (int i = parts.Length - 1; i >= depth; i--) json = i == parts.Length - 1 ? $"\"{parts[i]}\": {json}" : $"\"{parts[i]}\": {{ {json} }}";
            int after = found.Start + 1;
            string rest = Encoding.UTF8.GetString(utf8, after, found.End - after);
            string blank = rest[..(rest.Length - rest.TrimStart().Length)];
            return Splice(utf8, after, after, blank + json + (rest.TrimStart().StartsWith('}') ? "" : ","));
        }
        throw new InvalidDataException($"{path} : chemin absent du véhicule.");
    }

    public static string Format(double value) => Math.Round(value, 9).ToString("0.#########", CultureInfo.InvariantCulture) is var s && value != 0 && Math.Abs(value) < 1e-4
        ? value.ToString("G4", CultureInfo.InvariantCulture) : s;

    private static string Splice(byte[] utf8, int start, int end, string with) =>
        Encoding.UTF8.GetString(utf8, 0, start) + with + Encoding.UTF8.GetString(utf8, end, utf8.Length - end);

    private static (int Start, int End)? Locate(byte[] utf8, ReadOnlySpan<object> parts)
    {
        Utf8JsonReader reader = new(utf8, Lenient);
        if (!reader.Read()) return null;
        foreach (object part in parts)
        {
            if (part is string key)
            {
                if (reader.TokenType != JsonTokenType.StartObject) return null;
                while (true)
                {
                    reader.Read();
                    if (reader.TokenType != JsonTokenType.PropertyName) return null;
                    bool match = reader.ValueTextEquals(key);
                    reader.Read();
                    if (match) break;
                    reader.Skip();
                }
            }
            else
            {
                if (reader.TokenType != JsonTokenType.StartArray) return null;
                for (int i = 0; ; i++)
                {
                    reader.Read();
                    if (reader.TokenType == JsonTokenType.EndArray) return null;
                    if (i == (int)part) break;
                    reader.Skip();
                }
            }
        }
        int start = (int)reader.TokenStartIndex;
        reader.Skip();
        return (start, (int)reader.BytesConsumed);
    }

    private static IEnumerable<object> Split(string path)
    {
        foreach (string piece in path.Split('.'))
        {
            int open = piece.IndexOf('[');
            if (open != 0) yield return open < 0 ? piece : piece[..open];
            while (open >= 0)
            {
                int close = piece.IndexOf(']', open);
                yield return int.Parse(piece.AsSpan(open + 1, close - open - 1), CultureInfo.InvariantCulture);
                open = piece.IndexOf('[', close);
            }
        }
    }
}
