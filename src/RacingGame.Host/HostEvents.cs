namespace RacingGame.Host;

/// <summary>
/// File des événements de l'hôte vers le client : actions des panneaux et du tableau de bord, avis (caméra,
/// réglages, rejeu) et messages du cockpit, dans l'ordre de production. Les durées d'affichage restent dans le client. Tampon fixe :
/// au-delà de <see cref="Capacity"/> événements non lus, le plus ancien est perdu. Thread du moteur uniquement ; aucune allocation.
/// </summary>
public sealed class HostEvents : IHostEvents
{
    public const int Capacity = HostBufferLimits.EventCapacity;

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

    internal void EnqueueReportCapture(int serial) => Enqueue(new HostEvent { Kind = (int)HostEventKind.ReportCapture, Value = serial });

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
