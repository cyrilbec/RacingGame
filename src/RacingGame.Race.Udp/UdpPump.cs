using System.Diagnostics;
using LiteNetLib;

namespace RacingGame.Race.Udp;

/// <summary>
/// Thread de fond d'une extrémité UDP (contrat-udp.md, section 3) : seul à toucher LiteNetLib. Boucle : <c>PollEvents</c> (les événements arrivent sur ce thread),
/// <paramref name="drainOutgoing"/> (vide l'anneau sortant vers les pairs ; vrai si quelque chose est parti), puis attente (<c>Sleep(0)</c> si une trame
/// est arrivée ou partie, sinon <c>Sleep(1)</c>). <see cref="Dispose"/> arrête le thread et le <see cref="NetManager"/> (1 s au plus).
/// </summary>
public sealed class UdpPump : IDisposable
{
    private readonly NetManager _manager;
    private readonly Func<bool> _drainOutgoing;
    private readonly Thread _thread;
    private volatile bool _stop;
    private int _arrived;

    internal UdpPump(string name, NetManager manager, Func<bool> drainOutgoing)
    {
        _manager = manager;
        _drainOutgoing = drainOutgoing;
        _thread = new Thread(Run) { Name = name, IsBackground = true };
        _thread.Start();
    }

    /// <summary>Une trame est arrivée dans l'anneau entrant : la pompe ne dort pas ce tour-ci.</summary>
    internal void NoteArrival() => Volatile.Write(ref _arrived, 1);

    private void Run()
    {
        try
        {
            while (!_stop)
            {
                _manager.PollEvents();
                bool sent = _drainOutgoing();
                if (sent) _manager.TriggerUpdate();
                if (sent || Interlocked.Exchange(ref _arrived, 0) != 0) Thread.Sleep(0);
                else Thread.Sleep(1);
            }
        }
        finally
        {
            _manager.Stop(true);
        }
    }

    public void Dispose()
    {
        _stop = true;
        if (_thread.ManagedThreadId != Environment.CurrentManagedThreadId) _thread.Join(1000);
    }

    /// <summary>Attend (par tranches de 1 ms) que <paramref name="condition"/> soit vraie ; faux au bout de <paramref name="timeoutMilliseconds"/>. Pour les tests et les bancs.</summary>
    public static bool WaitUntil(Func<bool> condition, int timeoutMilliseconds)
    {
        long start = Stopwatch.GetTimestamp();
        while (true)
        {
            if (condition()) return true;
            if (Stopwatch.GetElapsedTime(start).TotalMilliseconds >= timeoutMilliseconds) return condition();
            Thread.Sleep(1);
        }
    }
}
