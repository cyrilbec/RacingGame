using RacingGame.Host;

namespace RacingGame.Client.Godot.Gameplay;

/// <summary>
/// Texte UTF-8 publié par l'hôte, lu sans allocation : la même instance de chaîne est rendue tant que les octets
/// (jusqu'au premier 0) ne changent pas. Un cache par emplacement d'affichage.
/// </summary>
internal struct Utf8TextCache
{
    private Utf8Text64 _last;
    private string? _text;

    /// <summary>Même instance de chaîne tant que les octets (jusqu'au premier 0) ne changent pas.</summary>
    public string Read(in Utf8Text32 value)
    {
        ReadOnlySpan<byte> source = value;
        return Update(source);
    }

    /// <summary>Même instance de chaîne tant que les octets (jusqu'au premier 0) ne changent pas.</summary>
    public string Read(in Utf8Text64 value)
    {
        ReadOnlySpan<byte> source = value;
        return Update(source);
    }

    /// <summary>Réaffecte un libellé seulement si la chaîne n'est pas la même instance que celle déjà affichée.</summary>
    internal static bool Changed(ref string? shown, string text)
    {
        if (ReferenceEquals(shown, text)) return false;
        shown = text;
        return true;
    }

    private string Update(ReadOnlySpan<byte> source)
    {
        // Copie zéro-complétée sur 64 octets : une source plus courte ne se distingue que par ses octets utiles.
        Utf8Text64 wide = default;
        Span<byte> buffer = wide;
        source[..Math.Min(source.Length, buffer.Length)].CopyTo(buffer);
        ReadOnlySpan<byte> last = _last;
        if (_text is not null && last.SequenceEqual(buffer)) return _text;
        _last = wide;
        _text = wide.Text();
        return _text;
    }
}
