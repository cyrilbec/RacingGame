using System.Security.Cryptography;
using System.Text;

namespace RacingGame.Session.Replay;

/// <summary>Empreintes SHA-256 en hexadécimal minuscule (64 caractères), pour la configuration d'un véhicule ou d'un circuit.</summary>
public static class ReplayHash
{
    public static string Sha256Hex(ReadOnlySpan<byte> data) => Convert.ToHexStringLower(SHA256.HashData(data));

    public static string Sha256Hex(Stream stream) => Convert.ToHexStringLower(SHA256.HashData(stream));

    /// <summary>Empreinte du texte encodé en UTF-8.</summary>
    public static string Sha256Hex(string text) => Sha256Hex(Encoding.UTF8.GetBytes(text));

    /// <summary>Empreinte du contenu d'un fichier (par exemple <c>vehicle.json</c> ou <c>stage.json</c>).</summary>
    public static string OfFile(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return Sha256Hex(stream);
    }

    internal static bool IsHex64(string value) =>
        value.Length == 64 && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
}
