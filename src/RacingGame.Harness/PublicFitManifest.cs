using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;

namespace RacingGame.Harness;

/// <summary>
/// Manifeste d'un véhicule vu comme un texte dont certains nombres (les chemins des paramètres libres) sont remplacés. L'édition est textuelle :
/// la mise en forme du fichier et toutes les autres clés restent à l'identique, ce qui permet à <c>--apply</c> d'écrire <c>vehicle.json</c> sans le reformater.
/// Chemins séparés par « / » ; un segment numérique indexe un tableau, « * » parcourt tous les éléments d'un tableau.
/// </summary>
public sealed class PublicFitManifest
{
    /// <summary>Un nombre du manifeste : position et longueur en octets de son texte, valeur d'origine.</summary>
    public readonly record struct Slot(string Path, int Start, int Length, double Original);

    private readonly byte[] _bytes;
    private readonly IReadOnlyList<PublicFitParameterDef> _definitions;
    private readonly Slot[][] _slots;

    /// <summary>Lit <paramref name="manifestBytes"/> et résout les chemins des paramètres (jokers étendus) ; refuse un chemin absent, non numérique ou partagé.</summary>
    public PublicFitManifest(byte[] manifestBytes, IReadOnlyList<PublicFitParameterDef> definitions)
    {
        ArgumentNullException.ThrowIfNull(manifestBytes);
        ArgumentNullException.ThrowIfNull(definitions);
        bool hasBom = manifestBytes.Length >= 3 && manifestBytes[0] == 0xEF && manifestBytes[1] == 0xBB && manifestBytes[2] == 0xBF;
        _bytes = hasBom ? manifestBytes[3..] : manifestBytes;
        _definitions = definitions;
        JsonNode root = JsonNode.Parse(_bytes, documentOptions: ReaderDocumentOptions) ?? throw new InvalidDataException("Manifeste vide.");
        _slots = new Slot[definitions.Count][];
        HashSet<string> used = new(StringComparer.Ordinal);
        for (int p = 0; p < definitions.Count; p++)
        {
            List<Slot> slots = [];
            foreach (string pattern in definitions[p].Paths)
            {
                List<string> concrete = [];
                Expand(root, pattern.Split('/'), 0, "", concrete);
                if (concrete.Count == 0) throw new InvalidDataException($"Paramètre {definitions[p].Id} : chemin « {pattern} » absent du manifeste.");
                foreach (string path in concrete)
                {
                    if (!used.Add(path)) throw new InvalidDataException($"Chemin « {path} » utilisé par deux paramètres ou deux fois.");
                    slots.Add(Locate(_bytes, path));
                }
            }
            _slots[p] = slots.ToArray();
            if (definitions[p].Mode == "set")
            {
                double initial = definitions[p].Initial;
                foreach (Slot slot in _slots[p])
                    if (Math.Abs(slot.Original - initial) > 1e-9 * Math.Max(1.0, Math.Abs(initial)))
                        throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture,
                            $"Paramètre {definitions[p].Id} : initial {initial:G7} différent de la valeur du manifeste {slot.Original:G7} ({slot.Path}) ; mettre le fichier de calage à jour."));
            }
        }
    }

    private static readonly JsonDocumentOptions ReaderDocumentOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private static readonly JsonReaderOptions ReaderOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>Nombres résolus du paramètre <paramref name="parameter"/>.</summary>
    public IReadOnlyList<Slot> SlotsOf(int parameter) => _slots[parameter];

    /// <summary>Valeur écrite pour chaque nombre du paramètre <paramref name="parameter"/> quand sa valeur est <paramref name="value"/>.</summary>
    public double WrittenValue(int parameter, int slot, double value)
        => _definitions[parameter].Mode == "scale" ? _slots[parameter][slot].Original * value : value;

    /// <summary>Texte du manifeste avec les paramètres posés à <paramref name="theta"/> (sans BOM).</summary>
    public byte[] Build(double[] theta)
    {
        List<(int Start, int Length, byte[] Text)> edits = [];
        for (int p = 0; p < _slots.Length; p++)
            for (int s = 0; s < _slots[p].Length; s++)
                edits.Add((_slots[p][s].Start, _slots[p][s].Length, Encoding.UTF8.GetBytes(WrittenValue(p, s, theta[p]).ToString("R", CultureInfo.InvariantCulture))));
        return Splice(_bytes, edits);
    }

    /// <summary>Configuration physique du manifeste posé à <paramref name="theta"/> ; <c>null</c> si le chargeur le refuse (valeur hors des limites de validation).</summary>
    public VehicleConfiguration? Configuration(double[] theta)
    {
        try
        {
            using MemoryStream stream = new(Build(theta));
            return VehicleConfigLoader.LoadPackage(stream).Physics;
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Remplace des nombres de <paramref name="manifestBytes"/> (BOM compris) sans toucher au reste du fichier.</summary>
    public static byte[] Replace(byte[] manifestBytes, IReadOnlyList<(string Path, double Expected, double Value)> changes, out IReadOnlyList<string> mismatches)
    {
        bool hasBom = manifestBytes.Length >= 3 && manifestBytes[0] == 0xEF && manifestBytes[1] == 0xBB && manifestBytes[2] == 0xBF;
        byte[] body = hasBom ? manifestBytes[3..] : manifestBytes;
        List<(int Start, int Length, byte[] Text)> edits = [];
        List<string> wrong = [];
        foreach ((string path, double expected, double value) in changes)
        {
            Slot slot = Locate(body, path);
            if (Math.Abs(slot.Original - expected) > 1e-6 * Math.Max(1.0, Math.Abs(expected)))
            {
                wrong.Add(string.Create(CultureInfo.InvariantCulture, $"{path} : {slot.Original:G7} au lieu de {expected:G7}"));
                continue;
            }
            edits.Add((slot.Start, slot.Length, Encoding.UTF8.GetBytes(PublicFitProblem.Format(value))));
        }
        mismatches = wrong;
        byte[] result = Splice(body, edits);
        return hasBom ? [.. new byte[] { 0xEF, 0xBB, 0xBF }, .. result] : result;
    }

    private static byte[] Splice(byte[] source, List<(int Start, int Length, byte[] Text)> edits)
    {
        edits.Sort((a, b) => a.Start.CompareTo(b.Start));
        using MemoryStream output = new(source.Length + 64);
        int position = 0;
        foreach ((int start, int length, byte[] text) in edits)
        {
            output.Write(source, position, start - position);
            output.Write(text, 0, text.Length);
            position = start + length;
        }
        output.Write(source, position, source.Length - position);
        return output.ToArray();
    }

    private static void Expand(JsonNode? node, string[] segments, int depth, string prefix, List<string> output)
    {
        if (node is null) return;
        if (depth == segments.Length)
        {
            if (node is JsonValue) output.Add(prefix);
            return;
        }
        string segment = segments[depth];
        if (node is JsonArray array)
        {
            if (segment == "*")
            {
                for (int i = 0; i < array.Count; i++) Expand(array[i], segments, depth + 1, Join(prefix, i.ToString(CultureInfo.InvariantCulture)), output);
            }
            else if (int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out int index) && index < array.Count)
            {
                Expand(array[index], segments, depth + 1, Join(prefix, segment), output);
            }
        }
        else if (node is JsonObject obj)
        {
            if (segment == "*")
            {
                foreach (KeyValuePair<string, JsonNode?> property in obj) Expand(property.Value, segments, depth + 1, Join(prefix, property.Key), output);
            }
            else if (obj.TryGetPropertyValue(segment, out JsonNode? child))
            {
                Expand(child, segments, depth + 1, Join(prefix, segment), output);
            }
        }
    }

    private static string Join(string prefix, string segment) => prefix.Length == 0 ? segment : prefix + "/" + segment;

    /// <summary>Position du nombre désigné par le chemin concret <paramref name="path"/> ; échoue si le chemin n'existe pas ou n'est pas un nombre.</summary>
    public static Slot Locate(byte[] bytes, string path)
    {
        Utf8JsonReader reader = new(bytes, ReaderOptions);
        if (!reader.Read() || !Seek(ref reader, path.Split('/'), 0))
            throw new InvalidDataException($"Chemin « {path} » absent du manifeste.");
        if (reader.TokenType != JsonTokenType.Number)
            throw new InvalidDataException($"Chemin « {path} » : la valeur n'est pas un nombre.");
        return new Slot(path, (int)reader.TokenStartIndex, reader.ValueSpan.Length, reader.GetDouble());
    }

    private static bool Seek(ref Utf8JsonReader reader, string[] segments, int depth)
    {
        if (depth == segments.Length) return true;
        if (reader.TokenType == JsonTokenType.StartObject)
        {
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                string name = reader.GetString()!;
                reader.Read();
                if (name == segments[depth]) return Seek(ref reader, segments, depth + 1);
                reader.Skip();
            }
            return false;
        }
        if (reader.TokenType == JsonTokenType.StartArray && int.TryParse(segments[depth], NumberStyles.None, CultureInfo.InvariantCulture, out int wanted))
        {
            int index = 0;
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                if (index == wanted) return Seek(ref reader, segments, depth + 1);
                reader.Skip();
                index++;
            }
        }
        return false;
    }
}
