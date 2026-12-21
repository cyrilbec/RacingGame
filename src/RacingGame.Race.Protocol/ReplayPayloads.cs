using System.Security.Cryptography;

namespace RacingGame.Race.Protocol;

/// <summary>
/// Charges utiles de l'envoi du replay (contrat-verification.md, section 1) : <see cref="PayloadKind.ReplayChunk"/> = <c>int Offset</c>, <c>int Total</c>, puis les octets ;
/// <see cref="PayloadKind.ReplayDone"/> = SHA-256 du fichier entier.
/// </summary>
public static class ReplayPayloads
{
    /// <summary>Octets de fichier d'un morceau : choisi pour que quatre morceaux par pas tiennent dans l'arène du transport pendant la latence.</summary>
    public const int ChunkBytes = 8192;

    /// <summary>Morceaux postés au plus par pas.</summary>
    public const int MaxChunksPerStep = 4;

    /// <summary>Taille maximale d'un replay accepté (256 Mio).</summary>
    public const int MaxTotalBytes = 256 * 1024 * 1024;

    public const int ChunkHeaderBytes = 8;
    public const int DoneBytes = 32;

    /// <summary>Écrit un morceau ; rend la taille de la charge utile.</summary>
    public static int WriteChunk(Span<byte> destination, int offset, int total, ReadOnlySpan<byte> data)
    {
        PayloadWriter w = new(destination);
        w.WriteInt32(offset);
        w.WriteInt32(total);
        data.CopyTo(destination[ChunkHeaderBytes..]);
        return ChunkHeaderBytes + data.Length;
    }

    /// <summary>Lit un morceau : faux si la charge est trop courte ou si ses nombres sont incohérents (décalage ou total négatif, morceau hors du fichier).</summary>
    public static bool TryReadChunk(ReadOnlySpan<byte> payload, out int offset, out int total, out ReadOnlySpan<byte> data)
    {
        offset = total = 0;
        data = default;
        if (payload.Length < ChunkHeaderBytes) return false;
        PayloadReader r = new(payload);
        offset = r.ReadInt32();
        total = r.ReadInt32();
        data = payload[ChunkHeaderBytes..];
        return offset >= 0 && total > 0 && (long)offset + data.Length <= total;
    }

    /// <summary>SHA-256 du fichier, tel que <see cref="PayloadKind.ReplayDone"/> le porte.</summary>
    public static byte[] Hash(ReadOnlySpan<byte> file) => SHA256.HashData(file);
}
