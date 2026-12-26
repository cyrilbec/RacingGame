using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Numerics;

namespace RacingGame.AI.Limit;

/// <summary>Empreintes SHA-256 (hexadécimal minuscule) qui disent si une ligne « pilote à la limite » reste valable (<c>contrat-fichiers.md</c>, § 3).</summary>
public static class LimitFingerprint
{
    /// <summary>
    /// Empreinte de ce que <c>physicsModel</c> et <c>physics</c> de <c>vehicle.json</c> changent à la conduite d'une IA (<see cref="DrivingSource"/>) : la mise en
    /// forme, le son, l'écran de bord et les blocs neutres n'y entrent pas.
    /// </summary>
    public static string Physics(string vehicleJsonPath)
    {
        using JsonDocument document = DrivingSource.Parse(File.ReadAllBytes(vehicleJsonPath));
        return Convert.ToHexString(SHA256.HashData(DrivingSource.Vehicle(document.RootElement))).ToLowerInvariant();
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
}
