using System.Runtime.CompilerServices;
using System.Text;

namespace RacingGame.Host;

/// <summary>Texte UTF-8 de 64 octets, terminé par 0 (les avis du conducteur dépassent 32 octets, par exemple les rétroviseurs).</summary>
[InlineArray(64)]
public struct Utf8Text64
{
    private byte _element0;

    /// <summary>Écrit <paramref name="text"/> tronqué à 63 octets sur une frontière de caractère, sans allocation.</summary>
    public static Utf8Text64 From(string? text)
    {
        Utf8Text64 result = default;
        Utf8Text.Write(text, result);
        return result;
    }

    /// <summary>Texte jusqu'au premier 0.</summary>
    public readonly string Text() => Utf8Text.Read(this);
}

/// <summary>Texte UTF-8 de 128 octets, terminé par 0 : motifs de refus de rapport (jusqu'à 67 octets).</summary>
[InlineArray(128)]
public struct Utf8Text128
{
    private byte _element0;

    /// <summary>Écrit <paramref name="text"/> tronqué à 127 octets sur une frontière de caractère, sans allocation.</summary>
    public static Utf8Text128 From(string? text)
    {
        Utf8Text128 result = default;
        Utf8Text.Write(text, result);
        return result;
    }

    /// <summary>Texte jusqu'au premier 0.</summary>
    public readonly string Text() => Utf8Text.Read(this);
}

/// <summary>Écriture et lecture communes des textes UTF-8 de taille fixe.</summary>
internal static class Utf8Text
{
    /// <summary>Écrit dans un tampon à zéro, tronqué sur une frontière de caractère ; le dernier octet reste nul.</summary>
    public static void Write(string? text, Span<byte> bytes)
    {
        if (string.IsNullOrEmpty(text)) return;
        int length = 0;
        foreach (Rune rune in text.EnumerateRunes())
        {
            int size = rune.Utf8SequenceLength;
            if (length + size > bytes.Length - 1) break;
            rune.EncodeToUtf8(bytes[length..]);
            length += size;
        }
    }

    public static string Read(ReadOnlySpan<byte> bytes)
    {
        int end = bytes.IndexOf((byte)0);
        return Encoding.UTF8.GetString(end < 0 ? bytes : bytes[..end]);
    }
}

public enum HostEventKind
{
    Action = 0, Notice = 1, Cockpit = 2, SimulationFault = 3, QuitRequested = 4,
    /// <summary>Bouton « signaler » : le client enregistre son image dans <c>SessionInfo.ReportDirectory</c>, fichier <c>.capture-N.png</c> (N : <see cref="HostEvent.Value"/>).</summary>
    ReportCapture = 5,
}

/// <summary>Événement plat de l'hôte vers le client : action sortante (<see cref="Action"/>), avis ou message de cockpit (<see cref="Text"/>).</summary>
public struct HostEvent
{
    public int Kind;
    public int Action;
    public float Value;
    public Utf8Text64 Text;
}
