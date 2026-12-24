using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Numerics;

namespace RacingGame.AI.Limit;

/// <summary>Empreintes SHA-256 (hexadécimal minuscule) qui disent si une ligne « pilote à la limite » reste valable (<c>contrat-fichiers.md</c>, § 3).</summary>
public static class LimitFingerprint
{
    /// <summary>
    /// Empreinte de <c>physicsModel</c> puis <c>physics</c> de <c>vehicle.json</c>, réécrits sans blancs (un nœud absent compte pour <c>null</c>).
    /// <c>dashboardDisplay</c> et les blancs n'y entrent pas.
    /// </summary>
    public static string Physics(string vehicleJsonPath)
    {
        // Un document lu en mémoire refuse la marque d'ordre des octets, que le chargeur du véhicule (lecture en flux) accepte.
        ReadOnlyMemory<byte> bytes = File.ReadAllBytes(vehicleJsonPath);
        if (bytes.Span.StartsWith(System.Text.Encoding.UTF8.Preamble)) bytes = bytes[System.Text.Encoding.UTF8.Preamble.Length..];
        using JsonDocument document = JsonDocument.Parse(bytes);
        JsonElement root = document.RootElement;
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            writer.WriteStartArray();
            WriteNode(writer, root, "physicsModel");
            WriteNode(writer, root, "physics");
            writer.WriteEndArray();
        }
        return Convert.ToHexString(SHA256.HashData(buffer.ToArray())).ToLowerInvariant();
    }

    /// <summary>
    /// Empreinte du couloir rebâti : <c>Count</c>, <c>SpacingMeters</c>, puis nœud par nœud le centre, les deux limites, la pente, le dévers et la courbure
    /// verticale. Elle capte le relief, les vibreurs et les murs.
    /// </summary>
    public static string Course(DrivableCorridor corridor)
    {
        ArgumentNullException.ThrowIfNull(corridor);
        using IncrementalHash sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<int> count = stackalloc int[1] { corridor.Count };
        sha.AppendData(MemoryMarshal.AsBytes(count));
        Span<float> spacing = stackalloc float[1] { corridor.SpacingMeters };
        sha.AppendData(MemoryMarshal.AsBytes(spacing));
        Span<float> node = stackalloc float[7];
        for (int i = 0; i < corridor.Count; i++)
        {
            Vector2 centre = corridor.Centre(i);
            node[0] = centre.X;
            node[1] = centre.Y;
            node[2] = corridor.LowerOffset(i);
            node[3] = corridor.UpperOffset(i);
            node[4] = corridor.Grade(i);
            node[5] = corridor.Bank(i);
            node[6] = corridor.VerticalCurvature(i);
            sha.AppendData(MemoryMarshal.AsBytes(node));
        }
        return Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
    }

    /// <summary>Empreinte du texte JSON des données de l'enveloppe (<see cref="LimitEnvelopeFile"/>), celle que <see cref="LimitLine.EnvelopeHash"/> garde.</summary>
    public static string Envelope(LimitEnvelopeData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(LimitEnvelopeFile.SerializeData(data)))).ToLowerInvariant();
    }

    /// <summary>Marque des révisions et empreintes courantes, écrite à la fin d'un verdict de génération : un verdict qui la porte est à jour (<c>AiLimitGenerator.Stamp</c>).
    /// <paramref name="courseHash"/> est l'empreinte du couloir libre (vibreurs et murs, sans marge).</summary>
    public static string Stamp(string physicsHash, string envelopeHash, string courseHash)
    {
        static string Short(string hash) => hash.Length > 12 ? hash[..12] : hash;
        LimitRevisions r = LimitRevisions.Current;
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"[révisions {r.Probe}.{r.Optimizer}.{r.Pilot} physique {Short(physicsHash)} enveloppe {Short(envelopeHash)} circuit {Short(courseHash)}]");
    }

    private static void WriteNode(Utf8JsonWriter writer, JsonElement root, string name)
    {
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out JsonElement node)) node.WriteTo(writer);
        else writer.WriteNullValue();
    }
}
