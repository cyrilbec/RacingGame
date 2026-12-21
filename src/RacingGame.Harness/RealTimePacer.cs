using System.Diagnostics;

namespace RacingGame.Harness;

/// <summary>
/// Cadence un temps simulé (µs) sur l'horloge murale : <see cref="Wait"/> rend la main quand l'horloge murale a avancé de <c>(t − départ) / vitesse</c>. Sert aux bancs UDP,
/// où les trames traversent de vrais sockets : sans lui, le banc court bien plus vite que le réseau et la latence réelle se compte en dizaines de pas.
/// </summary>
internal sealed class RealTimePacer
{
    private long _wall;
    private double _sim;

    /// <summary>Vitesse du temps simulé par rapport au temps mural (1 : temps réel).</summary>
    public double Speed { get; set; } = 1;

    /// <summary>Plus grand retard du banc sur l'horloge murale (ms) et nombre de reprises à zéro de la cadence ; relevé de diagnostic.</summary>
    public double MaxLagMilliseconds { get; private set; }
    public int Rebases { get; private set; }
    public long Waits { get; private set; }

    public void Start(double simMicros)
    {
        _wall = Stopwatch.GetTimestamp();
        _sim = simMicros;
    }

    public void Wait(double simMicros)
    {
        long target = (long)((simMicros - _sim) / 1e6 / Speed * Stopwatch.Frequency);
        long millisecond = Stopwatch.Frequency / 1000;
        while (true)
        {
            long left = target - (Stopwatch.GetTimestamp() - _wall);
            if (left <= 0)
            {
                Waits++;
                MaxLagMilliseconds = Math.Max(MaxLagMilliseconds, -left * 1000.0 / Stopwatch.Frequency);
                if (left < -20 * millisecond) Rebases++;
                // En retard de plus de 20 ms : on repart de maintenant plutôt que de courir pour rattraper.
                if (left < -20 * millisecond) _wall -= left;
                return;
            }
            if (left > 2 * millisecond) Thread.Sleep(1);
            else Thread.SpinWait(40);
        }
    }
}

/// <summary>Banc UDP : les pompes des extrémités attendent 0,5 ms par la minuterie à haute résolution de la session (<c>Sleep(1)</c> dure 15 ms sous Windows).</summary>
internal static class UdpBench
{
    private static readonly long HalfMillisecond = Stopwatch.Frequency / 2000;

    public static void UseHighResolutionPumps() =>
        RacingGame.Race.Udp.UdpPump.IdleWaitFactory ??= () =>
        {
            RacingGame.Session.CadenceTimer timer = new();
            long deadline = Stopwatch.GetTimestamp();
            return () => timer.WaitForNext(ref deadline, HalfMillisecond);
        };
}
