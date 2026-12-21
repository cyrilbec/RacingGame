using System.Security.Cryptography;

namespace RacingGame.Race.Udp;

/// <summary>
/// Signature des trames fiables (contrat-udp.md, section 4) : clé <c>K = HKDF-SHA256(jeton, sel = clé de partie, info = "rg-msg", 32 octets)</c>,
/// signature <c>HMAC-SHA256(K, trame sans signature)</c> tronquée à 16 octets. Aucune allocation.
/// </summary>
public static class FrameSigner
{
    public const int KeyBytes = 32;

    public const int SignatureBytes = 16;

    private static ReadOnlySpan<byte> Info => "rg-msg"u8;

    /// <summary>Dérive la clé de signature du participant dans <paramref name="key"/> (32 octets).</summary>
    public static void DeriveKey(ReadOnlySpan<byte> token, ReadOnlySpan<byte> sessionKey, Span<byte> key) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, token, key[..KeyBytes], sessionKey, Info);

    /// <summary>Écrit dans <paramref name="signature"/> (16 octets) la signature de <paramref name="frame"/>.</summary>
    public static void Sign(ReadOnlySpan<byte> key, ReadOnlySpan<byte> frame, Span<byte> signature)
    {
        Span<byte> mac = stackalloc byte[32];
        HMACSHA256.HashData(key, frame, mac);
        mac[..SignatureBytes].CopyTo(signature);
    }

    /// <summary>Vrai si <paramref name="signature"/> est celle de <paramref name="frame"/> (comparaison en temps constant).</summary>
    public static bool Verify(ReadOnlySpan<byte> key, ReadOnlySpan<byte> frame, ReadOnlySpan<byte> signature)
    {
        if (signature.Length != SignatureBytes) return false;
        Span<byte> expected = stackalloc byte[SignatureBytes];
        Sign(key, frame, expected);
        return CryptographicOperations.FixedTimeEquals(expected, signature);
    }
}
