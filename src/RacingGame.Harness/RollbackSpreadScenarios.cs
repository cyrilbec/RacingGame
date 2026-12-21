using System.Numerics;
using RacingGame.Physics;
using RacingGame.Session;
using RacingGame.Session.Rollback;

namespace RacingGame.Harness;

/// <summary>
/// Rollback étalé sur le thread de travail (contrat-rollback.md, sections 4 et 9) : mêmes courses A (corrections à l'heure) et B (corrections reçues plus tard)
/// que <see cref="RollbackScenarios"/>, les pas de B cadencés à la période pendant le travail pour que la copie fantôme rattrape comme en temps réel.
/// La bascule tombe au pas où la copie a rattrapé le présent : les états de A et de B se comparent à ce pas, puis 2 000 pas plus tard.
/// </summary>
public static class RollbackSpreadScenarios
{
    /// <param name="SwitchStep">Pas de bascule de B (0 : aucune dans la seconde qui suit).</param>
    /// <param name="Lag"><c>k</c> : pas entre la réception de la première correction et la bascule.</param>
    public sealed record SpreadResult(int Hz, int Depth, long SwitchStep, long Lag, bool EqualAtSwitch, bool EqualLater, long FirstDifferentStep,
        int FirstDifferentByte, long Spread, long Restarts, long AtPresent, long Immediate, long Switches);

    /// <summary>Une correction et le pas de B où elle est reçue.</summary>
    public readonly record struct Delivery(ContactCorrection Correction, long ReceivedByB);

    /// <summary>Une correction du contrat à 5 s, reçue par B D pas après le début du pas qu'elle vise.</summary>
    public static SpreadResult Equality(int hz, int depth)
    {
        ContactCorrection c = RollbackScenarios.Correction(hz);
        return Run(hz, depth, [new Delivery(c, c.FirstStep + depth)]);
    }

    /// <summary>
    /// Deux corrections : la première (5 s) reçue D pas plus tard, la seconde (10 pas plus tôt) un pas après : plus ancienne que le départ du travail, elle le relance.
    /// </summary>
    public static SpreadResult Restart(int hz, int depth)
    {
        ContactCorrection first = RollbackScenarios.Correction(hz);
        ContactCorrection second = new(first.ContactStep - 10, new Vector3(0f, -.8f, 0f), new Vector3(0f, 0f, -.2f), Vector3.Zero);
        long receivedFirst = first.FirstStep + depth;
        return Run(hz, depth, [new Delivery(first, receivedFirst), new Delivery(second, receivedFirst + 1)]);
    }

    private static SpreadResult Run(int hz, int depth, Delivery[] deliveries)
    {
        var (a, playerA) = RollbackScenarios.Compose(hz);
        var (b, playerB) = RollbackScenarios.Compose(hz);
        byte[] bytesA = new byte[playerA.StateSizeBytes], bytesB = new byte[playerB.StateSizeBytes];
        long firstReceived = deliveries.Min(d => d.ReceivedByB);
        long cap = firstReceived + hz;
        RollbackPacer pacer = new(hz);
        bool atSwitch = false, later = false, paced = false;
        long switchStep = 0, differentStep = 0, last = long.MaxValue;
        int differentByte = -1;
        try
        {
            for (long n = 1; n <= last && n <= cap + RollbackScenarios.AfterSteps + 1; n++)
            {
                foreach (Delivery d in deliveries)
                {
                    if (n == d.Correction.FirstStep) a.InjectLateCorrection(d.Correction);
                    if (n == d.ReceivedByB) b.InjectLateCorrection(d.Correction);
                }
                a.Advance();
                b.Advance();
                if (n >= firstReceived && switchStep == 0)
                {
                    if (!paced) { pacer.Restart(); paced = true; }
                    pacer.Wait();
                }
                if (switchStep == 0 && b.RollbackSwitches > 0) { switchStep = n; last = n + RollbackScenarios.AfterSteps; }
                else if (switchStep == 0 && n >= cap) break;
                if (switchStep == 0) continue;
                playerA.SaveState(bytesA);
                playerB.SaveState(bytesB);
                bool equal = bytesA.AsSpan().SequenceEqual(bytesB);
                if (n == switchStep) atSwitch = equal;
                if (n == last) later = equal;
                if (!equal && differentStep == 0)
                {
                    differentStep = n;
                    differentByte = bytesA.AsSpan().CommonPrefixLength(bytesB);
                }
            }
            return new SpreadResult(hz, depth, switchStep, switchStep == 0 ? 0 : b.RollbackLagMax, atSwitch, later, differentStep, differentByte,
                b.RollbackSpread, b.RollbackRestarts, b.RollbackAtPresent, b.RollbackImmediate, b.RollbackSwitches);
        }
        finally
        {
            a.Dispose();
            b.Dispose();
        }
    }

    /// <param name="Bytes">Octets alloués par le thread de simulation pendant les pas de la fenêtre mesurée.</param>
    public sealed record SpreadAllocationResult(long Bytes, long Steps, long Rollbacks, long SpreadSwitches);

    /// <summary>Vingt rollbacks étalés (D = 200), un par fenêtre de 100 pas cadencés, après 2 s d'échauffement : octets alloués par les pas de la simulation.</summary>
    public static SpreadAllocationResult Allocations(int hz, int rollbacks = 20, int depth = 200)
    {
        var (session, _) = RollbackScenarios.Compose(hz);
        try
        {
            long warm = 2L * hz;
            for (long n = 1; n <= warm; n++) session.Advance();
            RollbackPacer pacer = new(hz);
            long allocated = 0, steps = 0;
            for (int k = 0; k < rollbacks; k++)
            {
                pacer.Restart();
                for (int i = 0; i < 100; i++)
                {
                    long tick = warm + steps + 1;
                    if (i == 10) session.InjectLateCorrection(new ContactCorrection(tick - 1 - depth, new Vector3(0f, .5f, 0f), new Vector3(0f, 0f, .1f), Vector3.Zero));
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    session.Advance();
                    allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                    steps++;
                    pacer.Wait();
                }
            }
            return new SpreadAllocationResult(allocated, steps, session.RollbackSwitches, session.RollbackSpreadSwitches);
        }
        finally { session.Dispose(); }
    }

    /// <param name="AliveBefore">Le thread « Rollback shadow » tourne avant <c>Dispose</c>.</param>
    /// <param name="AliveAfter">Il tourne encore après.</param>
    public sealed record StopResult(bool AliveBefore, bool AliveAfter);

    /// <summary>Un rollback étalé en cours (le thread travaille) puis <c>Dispose</c> : le thread s'arrête.</summary>
    public static StopResult Stop(int hz)
    {
        var (session, _) = RollbackScenarios.Compose(hz);
        long warm = 2L * hz;
        for (long n = 1; n <= warm; n++) session.Advance();
        session.InjectLateCorrection(new ContactCorrection(warm - 200, new Vector3(0f, .5f, 0f), Vector3.Zero, Vector3.Zero));
        session.Advance();
        bool before = session.RollbackWorkerAlive;
        session.Dispose();
        return new StopResult(before, session.RollbackWorkerAlive);
    }
}
