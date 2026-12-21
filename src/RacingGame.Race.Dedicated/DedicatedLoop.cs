using System.Diagnostics;
using RacingGame.Race.Server;

namespace RacingGame.Race.Dedicated;

/// <summary>Ce que la ligne d'état affiche chaque seconde.</summary>
public readonly record struct DedicatedStatus(long Step, int Humans, string Phase, long AbandonedSteps);

/// <summary>
/// Boucle du serveur dédié : avance <see cref="RaceServer.AdvanceStep"/> tant que le pas est en retard sur l'horloge murale (<c>pas &lt; secondes écoulées × hz</c>), dort 1 ms quand il est en avance,
/// et ne fait jamais plus de <c>hz / 10</c> pas d'affilée : au-delà, le retard est abandonné (le temps du jeu ralentit) et compté.
/// </summary>
public sealed class DedicatedLoop(DedicatedServer server)
{
    private long _step;
    private long _abandoned;

    public long Step => _step;

    /// <summary>Pas dont l'horloge murale a pris de l'avance sur la simulation et qui ont été abandonnés.</summary>
    public long AbandonedSteps => _abandoned;

    public DedicatedStatus Status => new(_step, server.Humans, server.Server.Director.Phase.ToString(), _abandoned);

    /// <summary>Tourne jusqu'à l'annulation ; <paramref name="report"/> reçoit l'état une fois par seconde.</summary>
    public void Run(CancellationToken stop, Action<DedicatedStatus>? report = null)
    {
        int hz = server.Config.Hz;
        int burst = Math.Max(1, hz / 10);
        Stopwatch clock = Stopwatch.StartNew();
        long nextReport = 1;
        while (!stop.IsCancellationRequested)
        {
            long due = (long)(clock.Elapsed.TotalSeconds * hz) - _abandoned;
            if (_step >= due)
            {
                Thread.Sleep(1);
            }
            else
            {
                int run = 0;
                while (_step < due && run < burst)
                {
                    server.Server.AdvanceStep(++_step);
                    run++;
                }
                if (_step < due) _abandoned += due - _step;
            }
            if (clock.Elapsed.TotalSeconds >= nextReport)
            {
                nextReport++;
                report?.Invoke(Status);
            }
        }
    }
}
