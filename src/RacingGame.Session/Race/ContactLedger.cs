using System.Numerics;

namespace RacingGame.Session.Race;

/// <summary>
/// Register of the impulses exchanged between the local player and the cars of the server, for the checks of the rule "one resolver per pair":
/// per target car and per step, how many impulses the resolver sent and how many the target applied (at most one each), and the sums in double.
/// Preallocated; the sent side is written by the session thread, the applied side by the thread of the server.
/// </summary>
public sealed class ContactLedger
{
    // Two halves, each written by one thread only (the pipeline of the AI world runs the server in a thread of its own): the sent side by the session,
    // the applied side by the server. The reads that combine them (imbalance, in flight) are for the end of a run.
    private sealed class SentSide
    {
        public readonly long[] Step = new long[CarWorld.MaxCars];
        public readonly int[] Count = new int[CarWorld.MaxCars];
        public double X, Y, Z, LocalX, LocalY, LocalZ;
        public long Total;
        public int MaxPerStep;
        public double LocalNorm;

        public void Reset()
        {
            Array.Fill(Step, -1L);
            Array.Clear(Count);
            Total = 0;
            MaxPerStep = 0;
            LocalNorm = 0;
            X = Y = Z = LocalX = LocalY = LocalZ = 0;
        }
    }

    private sealed class AppliedSide
    {
        public readonly long[] Step = new long[CarWorld.MaxCars];
        public readonly int[] Count = new int[CarWorld.MaxCars];
        public double X, Y, Z;
        public long Total;
        public int MaxPerStep;

        public void Reset()
        {
            Array.Fill(Step, -1L);
            Array.Clear(Count);
            Total = 0;
            MaxPerStep = 0;
            X = Y = Z = 0;
        }
    }

    private readonly SentSide _sent = new();
    private readonly AppliedSide _applied = new();

    public ContactLedger() => Reset();

    /// <summary>Impulses sent to the cars of the server.</summary>
    public long Sent => _sent.Total;

    /// <summary>Impulses the cars of the server applied.</summary>
    public long Applied => _applied.Total;

    /// <summary>Largest number of impulses sent to one car in one step. Must stay at most 1.</summary>
    public int MaxSentPerStep => _sent.MaxPerStep;

    /// <summary>Largest number of impulses applied by one car in one step. Must stay at most 1.</summary>
    public int MaxAppliedPerStep => _applied.MaxPerStep;

    /// <summary>Sum, over the steps, of the norm of the impulse the local car received in the step (N·s).</summary>
    public double LocalImpulseNormNs => _sent.LocalNorm;

    /// <summary>Sum of the linear impulses sent to the cars of the server (N·s).</summary>
    public Vector3 SentNs => new((float)_sent.X, (float)_sent.Y, (float)_sent.Z);

    /// <summary>Sum of the linear impulses the cars of the server applied (N·s).</summary>
    public Vector3 AppliedNs => new((float)_applied.X, (float)_applied.Y, (float)_applied.Z);

    /// <summary>Sum of the linear impulses the local car received (N·s).</summary>
    public Vector3 LocalNs => new((float)_sent.LocalX, (float)_sent.LocalY, (float)_sent.LocalZ);

    /// <summary>Largest component of (sent + received by the local car): the momentum the pair gained, in N·s. Zero for an exchange without loss.</summary>
    public double PairImbalanceNs => Math.Max(Math.Abs(_sent.X + _sent.LocalX), Math.Max(Math.Abs(_sent.Y + _sent.LocalY), Math.Abs(_sent.Z + _sent.LocalZ)));

    /// <summary>Largest component of (sent − applied): what is still in flight, or lost.</summary>
    public double InFlightNs => Math.Max(Math.Abs(_sent.X - _applied.X), Math.Max(Math.Abs(_sent.Y - _applied.Y), Math.Abs(_sent.Z - _applied.Z)));

    public void Reset()
    {
        ResetSent();
        ResetApplied();
    }

    /// <summary>The session's half (sent and local impulses): with a server in another thread, the session resets this one and the server resets the other.</summary>
    public void ResetSent() => _sent.Reset();

    /// <summary>The server's half (applied impulses).</summary>
    public void ResetApplied() => _applied.Reset();

    public void RecordSent(int slot, long step, in Vector3 linearNs)
    {
        _sent.Total++;
        _sent.X += linearNs.X; _sent.Y += linearNs.Y; _sent.Z += linearNs.Z;
        _sent.MaxPerStep = Math.Max(_sent.MaxPerStep, Count(_sent.Step, _sent.Count, slot, step));
    }

    public void RecordApplied(int slot, long step, in Vector3 linearNs)
    {
        _applied.Total++;
        _applied.X += linearNs.X; _applied.Y += linearNs.Y; _applied.Z += linearNs.Z;
        _applied.MaxPerStep = Math.Max(_applied.MaxPerStep, Count(_applied.Step, _applied.Count, slot, step));
    }

    /// <summary>The impulse the local car received in the step (sum of its contact impulses).</summary>
    public void RecordLocal(in Vector3 linearNs)
    {
        _sent.LocalX += linearNs.X; _sent.LocalY += linearNs.Y; _sent.LocalZ += linearNs.Z;
        _sent.LocalNorm += linearNs.Length();
    }

    private static int Count(long[] steps, int[] counts, int slot, long step)
    {
        if ((uint)slot >= (uint)steps.Length) return 0;
        if (steps[slot] != step) { steps[slot] = step; counts[slot] = 0; }
        return ++counts[slot];
    }
}
