namespace RacingGame.Race.Protocol;

/// <summary>
/// Code de connexion d'une partie hébergée : <c>adresse:port:clé</c>. La clé de partie (16 octets) est en base32 RFC 4648 majuscules sans remplissage (26 caractères) ;
/// l'adresse est tout ce qui précède les deux derniers « : » (IPv4 ou nom ; IPv6 hors plan).
/// </summary>
public static class ConnectionCode
{
    public const int KeyBytes = JoinPayloads.KeyBytes;
    public const int KeyCharacters = 26;
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string Format(string address, int port, ReadOnlySpan<byte> key)
    {
        ArgumentException.ThrowIfNullOrEmpty(address);
        if (port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
        if (key.Length != KeyBytes) throw new ArgumentException($"La clé fait {KeyBytes} octets.", nameof(key));
        return $"{address}:{port}:{EncodeKey(key)}";
    }

    /// <summary>Clé en base32 (26 caractères).</summary>
    public static string EncodeKey(ReadOnlySpan<byte> key)
    {
        Span<char> text = stackalloc char[KeyCharacters];
        int buffer = 0, bits = 0, at = 0;
        foreach (byte b in key)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                text[at++] = Alphabet[(buffer >> (bits - 5)) & 31];
                bits -= 5;
            }
            buffer &= (1 << bits) - 1;
        }
        if (bits > 0) text[at++] = Alphabet[(buffer << (5 - bits)) & 31];
        return new string(text[..at]);
    }

    /// <summary>Clé de 16 octets lue d'un texte base32 (majuscules ou minuscules) de 26 caractères ; faux sinon.</summary>
    public static bool TryDecodeKey(ReadOnlySpan<char> text, Span<byte> key)
    {
        if (text.Length != KeyCharacters || key.Length < KeyBytes) return false;
        int buffer = 0, bits = 0, at = 0;
        foreach (char c in text)
        {
            int value = c is >= 'A' and <= 'Z' ? c - 'A' : c is >= 'a' and <= 'z' ? c - 'a' : c is >= '2' and <= '7' ? c - '2' + 26 : -1;
            if (value < 0) return false;
            buffer = (buffer << 5) | value;
            bits += 5;
            if (bits >= 8)
            {
                if (at < KeyBytes) key[at++] = (byte)(buffer >> (bits - 8));
                bits -= 8;
                buffer &= (1 << bits) - 1;
            }
        }
        return at == KeyBytes;
    }

    /// <summary>Lit <c>adresse:port:clé</c> ; <paramref name="key"/> reçoit les 16 octets. Faux si le texte est mal formé, le port hors de 1 à 65535 ou la clé invalide.</summary>
    public static bool TryParse(string text, out string address, out int port, byte[] key)
    {
        address = "";
        port = 0;
        if (text is null || key is null || key.Length < KeyBytes) return false;
        text = text.Trim();
        int last = text.LastIndexOf(':');
        if (last <= 0) return false;
        int previous = text.LastIndexOf(':', last - 1);
        if (previous <= 0) return false;
        if (!int.TryParse(text.AsSpan(previous + 1, last - previous - 1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int parsedPort)
            || parsedPort is < 1 or > 65535) return false;
        byte[] decoded = new byte[KeyBytes];
        if (!TryDecodeKey(text.AsSpan(last + 1), decoded)) return false;
        address = text[..previous];
        port = parsedPort;
        decoded.CopyTo(key, 0);
        return true;
    }
}
