using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace RacingGame.Harness.References;

public static class ReferenceFile
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static ReferenceTrace Read(string path)
    {
        string[] lines = File.ReadAllText(path, new UTF8Encoding(false)).Split('\n');
        int at = 0;
        string Next() => at < lines.Length ? lines[at++].TrimEnd('\r') : throw new InvalidDataException($"{path} : fin de fichier inattendue.");
        string Field(string key)
        {
            string line = Next();
            if (!line.StartsWith(key + " ", StringComparison.Ordinal))
                throw new InvalidDataException($"{path} : « {key} » attendu, trouvé « {line} ».");
            return line[(key.Length + 1)..];
        }
        if (Next() != "rgref 1") throw new InvalidDataException($"{path} : format inconnu.");
        string id = Field("id");
        string description = Field("description");
        int hz = int.Parse(Field("hz"), Inv);
        int sampleHz = int.Parse(Field("sample_hz"), Inv);
        int samples = int.Parse(Field("samples"), Inv);
        var channels = new List<ReferenceChannel>();
        while (at < lines.Length && lines[at].TrimEnd('\r').Length > 0)
        {
            string[] head = Field("channel").Split(' ');
            if (head.Length != 4) throw new InvalidDataException($"{path} : ligne de canal invalide.");
            string[] values = Next().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (values.Length != samples) throw new InvalidDataException($"{path} : canal {head[0]} : {values.Length} valeurs pour {samples} échantillons.");
            channels.Add(new ReferenceChannel(head[0], head[1], double.Parse(head[2], Inv), double.Parse(head[3], Inv),
                values.Select(v => double.Parse(v, NumberStyles.Float, Inv)).ToArray()));
        }
        return new ReferenceTrace(id, description, hz, sampleHz, channels.ToArray());
    }

    public static void Write(string path, ReferenceTrace trace)
    {
        int samples = trace.Channels.Length == 0 ? 0 : trace.Channels[0].Values.Length;
        var text = new StringBuilder();
        text.Append("rgref 1\n");
        text.Append("id ").Append(trace.Id).Append('\n');
        text.Append("description ").Append(trace.Description).Append('\n');
        text.Append("hz ").Append(trace.Hz.ToString(Inv)).Append('\n');
        text.Append("sample_hz ").Append(trace.SampleHz.ToString(Inv)).Append('\n');
        text.Append("samples ").Append(samples.ToString(Inv)).Append('\n');
        foreach (ReferenceChannel c in trace.Channels)
        {
            text.Append("channel ").Append(c.Name).Append(' ').Append(c.Unit).Append(' ')
                .Append(c.Abs.ToString("R", Inv)).Append(' ').Append(c.Rel.ToString("R", Inv)).Append('\n');
            text.Append(string.Join(' ', c.Values.Select(v => v.ToString("R", Inv)))).Append('\n');
        }
        File.WriteAllBytes(path, new UTF8Encoding(false).GetBytes(text.ToString()));
    }

    public static string Sha256(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
}
