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
        if (string.IsNullOrEmpty(text)) return result;
        Span<byte> bytes = result;
        int length = 0;
        foreach (Rune rune in text.EnumerateRunes())
        {
            int size = rune.Utf8SequenceLength;
            if (length + size > bytes.Length - 1) break;
            rune.EncodeToUtf8(bytes[length..]);
            length += size;
        }
        return result;
    }

    /// <summary>Texte jusqu'au premier 0.</summary>
    public readonly string Text()
    {
        ReadOnlySpan<byte> bytes = this;
        int end = bytes.IndexOf((byte)0);
        return Encoding.UTF8.GetString(end < 0 ? bytes : bytes[..end]);
    }
}

public enum HostEventKind { Action = 0, Notice = 1, Cockpit = 2, SimulationFault = 3, QuitRequested = 4 }

/// <summary>Événement plat de l'hôte vers le client : action sortante (<see cref="Action"/>), avis ou message de cockpit (<see cref="Text"/>).</summary>
public struct HostEvent
{
    public int Kind;
    public int Action;
    public float Value;
    public Utf8Text64 Text;
}

/// <summary>
/// File des événements de l'hôte vers le client (contrat-entrees.md) : actions des panneaux et du tableau de bord, avis (caméra,
/// réglages, rejeu) et messages du cockpit, dans l'ordre de production. Les durées d'affichage restent dans le client. Tampon fixe :
/// au-delà de <see cref="Capacity"/> événements non lus, le plus ancien est perdu. Thread du moteur uniquement ; aucune allocation.
/// </summary>
public sealed class HostEvents
{
    public const int Capacity = 64;

    private readonly HostEvent[] _ring = new HostEvent[Capacity];
    private int _head, _count;

    internal HostEvents() { }

    /// <summary>Lit le plus ancien événement ; faux si la file est vide.</summary>
    public bool TryDequeueEvent(out HostEvent e)
    {
        if (_count == 0)
        {
            e = default;
            return false;
        }
        e = _ring[_head];
        _head = (_head + 1) % Capacity;
        _count--;
        return true;
    }

    internal void EnqueueAction(HostAction action) => Enqueue(new HostEvent { Kind = (int)HostEventKind.Action, Action = (int)action });

    internal void EnqueueNotice(string message) => Enqueue(new HostEvent { Kind = (int)HostEventKind.Notice, Text = Utf8Text64.From(message) });

    internal void EnqueueCockpit(string message) => Enqueue(new HostEvent { Kind = (int)HostEventKind.Cockpit, Text = Utf8Text64.From(message) });

    internal void EnqueueQuitRequested() => Enqueue(new HostEvent { Kind = (int)HostEventKind.QuitRequested });

    internal void EnqueueSimulationFault(string message) => Enqueue(new HostEvent { Kind = (int)HostEventKind.SimulationFault, Text = Utf8Text64.From(message) });

    private void Enqueue(in HostEvent e)
    {
        if (_count == Capacity)
        {
            _head = (_head + 1) % Capacity;
            _count--;
        }
        _ring[(_head + _count) % Capacity] = e;
        _count++;
    }
}
