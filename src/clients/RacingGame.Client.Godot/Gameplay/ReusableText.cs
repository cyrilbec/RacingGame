using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace RacingGame.Client.Godot.Gameplay;

/// <summary>
/// Chaînes réutilisées pour les textes d'affichage : une instance par longueur, réécrite sur place. Le résultat ne vaut que jusqu'au
/// prochain appel de la même instance et doit être consommé aussitôt (<c>Label.Text</c>, <c>DrawString</c> copient la chaîne vers le moteur) ;
/// jamais conservé, ni comparé par référence. La première apparition d'une longueur alloue, ensuite plus rien : un texte affiché image
/// après image (chrono, régime, angle du volant) ne produit plus aucun déchet.
/// </summary>
internal sealed class ReusableText
{
    private readonly string?[] _byLength;

    public ReusableText(int maxLength = 128) => _byLength = new string?[maxLength + 1];

    /// <summary>Chaîne de la longueur demandée, contenu à écrire aussitôt par l'appelant.</summary>
    private string Slot(int length)
    {
        if (length == 0) return "";
        if (length >= _byLength.Length) return new string('\0', length);
        return _byLength[length] ??= new string('\0', length);
    }

    private static Span<char> Writable(string text) => MemoryMarshal.CreateSpan(ref Unsafe.AsRef(in text.GetPinnableReference()), text.Length);

    public string Of(ReadOnlySpan<char> chars)
    {
        string text = Slot(chars.Length);
        chars.CopyTo(Writable(text));
        return text;
    }

    public string Of(TextComposer composer) => Of(composer.Span);

    public string OfUtf8(ReadOnlySpan<byte> bytes)
    {
        string text = Slot(Encoding.UTF8.GetCharCount(bytes));
        Encoding.UTF8.GetChars(bytes, Writable(text));
        return text;
    }
}

/// <summary>
/// Tampon de caractères réutilisable pour composer un texte sans chaîne intermédiaire. Les nombres passent par <c>TryFormat</c> (appel direct :
/// ni boxing ni chaîne, même sans optimisation du JIT, ce que les gestionnaires d'interpolation génériques ne garantissent pas).
/// Culture : celle du fournisseur donné, sinon la culture courante, comme une interpolation de chaîne.
/// </summary>
internal sealed class TextComposer
{
    private char[] _buffer = new char[160];
    private int _length;

    public int Length => _length;
    public ReadOnlySpan<char> Span => _buffer.AsSpan(0, _length);

    public TextComposer Clear()
    {
        _length = 0;
        return this;
    }

    public TextComposer Append(string text)
    {
        Reserve(text.Length);
        text.CopyTo(_buffer.AsSpan(_length));
        _length += text.Length;
        return this;
    }

    public TextComposer Append(char c)
    {
        Reserve(1);
        _buffer[_length++] = c;
        return this;
    }

    public TextComposer Append(float value, string? format = null, IFormatProvider? provider = null)
    {
        int written;
        while (!value.TryFormat(_buffer.AsSpan(_length), out written, format, provider)) Reserve(_buffer.Length);
        _length += written;
        return this;
    }

    public TextComposer Append(int value, string? format = null, IFormatProvider? provider = null)
    {
        int written;
        while (!value.TryFormat(_buffer.AsSpan(_length), out written, format, provider)) Reserve(_buffer.Length);
        _length += written;
        return this;
    }

    private void Reserve(int extra)
    {
        if (_length + extra > _buffer.Length) Array.Resize(ref _buffer, Math.Max(_buffer.Length * 2, _length + extra));
    }
}
