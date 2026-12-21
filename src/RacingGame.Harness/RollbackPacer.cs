using System.Diagnostics;

namespace RacingGame.Harness;

/// <summary>Cadence les pas d'un scénario de rollback à la période de la simulation (attente active) : le thread de travail rattrape comme en temps réel.</summary>
internal sealed class RollbackPacer(int hz)
{
    private readonly long _period = Stopwatch.Frequency / hz;
    private long _next = Stopwatch.GetTimestamp();

    /// <summary>Repart de maintenant : à appeler quand la cadence reprend après des pas non cadencés.</summary>
    public void Restart() => _next = Stopwatch.GetTimestamp();

    /// <summary>Attend la fin de la période du pas qui vient de se terminer.</summary>
    public void Wait()
    {
        _next += _period;
        while (Stopwatch.GetTimestamp() < _next) Thread.SpinWait(4);
    }
}
