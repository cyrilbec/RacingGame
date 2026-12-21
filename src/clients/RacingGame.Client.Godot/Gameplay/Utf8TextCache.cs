using RacingGame.Host;

namespace RacingGame.Client.Godot.Gameplay;

/// <summary>
/// Texte UTF-8 publié par l'hôte, lu sans allocation : la chaîne rendue est réécrite sur place (<see cref="ReusableText"/>) quand les octets
/// (jusqu'au premier 0) changent, et <see cref="Changed"/> dit si la dernière lecture a changé le texte. Un cache par emplacement d'affichage ;
/// la chaîne rendue se consomme aussitôt (libellé, dessin) et ne se compare jamais par référence.
/// </summary>
internal struct Utf8TextCache
{
    private Utf8Text64 _last;
    private string? _text;
    private ReusableText? _storage;

    /// <summary>Vrai quand la dernière lecture a rendu un texte différent du précédent (toujours vrai à la première).</summary>
    public bool Changed { get; private set; }

    public string Read(in Utf8Text16 value)
    {
        ReadOnlySpan<byte> source = value;
        return Update(source);
    }

    public string Read(in Utf8Text32 value)
    {
        ReadOnlySpan<byte> source = value;
        return Update(source);
    }

    public string Read(in Utf8Text64 value)
    {
        ReadOnlySpan<byte> source = value;
        return Update(source);
    }

    private string Update(ReadOnlySpan<byte> source)
    {
        // Copie zéro-complétée sur 64 octets : une source plus courte ne se distingue que par ses octets utiles.
        Utf8Text64 wide = default;
        Span<byte> buffer = wide;
        source[..Math.Min(source.Length, buffer.Length)].CopyTo(buffer);
        ReadOnlySpan<byte> last = _last;
        if (_text is not null && last.SequenceEqual(buffer))
        {
            Changed = false;
            return _text;
        }
        _last = wide;
        ReadOnlySpan<byte> used = buffer;
        int end = used.IndexOf((byte)0);
        _storage ??= new ReusableText(64);
        _text = _storage.OfUtf8(end < 0 ? used : used[..end]);
        Changed = true;
        return _text;
    }
}
