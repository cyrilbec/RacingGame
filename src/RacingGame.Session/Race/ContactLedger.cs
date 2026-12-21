using System.Numerics;

namespace RacingGame.Session.Race;

/// <summary>
/// Register of the impulses exchanged between the local player and the cars of the server, for the checks of the rule "one resolver per pair":
/// per target car and per step, how many impulses the resolver sent and how many the target applied (at most one each), and the sums in double.
/// Preallocated, written by the simulation thread only (the local server runs in it).
/// </summary>
public sealed class ContactLedger
{
    private readonly long[] _sentStep = new long[CarWorld.MaxCars], _appliedStep = new long[CarWorld.MaxCars];
    private readonly int[] _sentCount = new int[CarWorld.MaxCars], _appliedCount = new int[CarWorld.MaxCars];
    private double _sentX, _sentY, _sentZ, _appliedX, _appliedY, _appliedZ, _localX, _localY, _localZ;

    public ContactLedger() => Reset();

    /// <summary>Impulses sent to the cars of the server.</summary>
    public long Sent { get; private set; }

    /// <summary>Impulses the cars of the server applied.</summary>
    public long Applied { get; private set; }

    /// <summary>Largest number of impulses sent to one car in one step. Must stay at most 1.</summary>
    public int MaxSentPerStep { get; private set; }

    /// <summary>Largest number of impulses applied by one car in one step. Must stay at most 1.</summary>
    public int MaxAppliedPerStep { get; private set; }

    /// <summary>Sum, over the steps, of the norm of the impulse the local car received in the step (N·s).</summary>
    public double LocalImpulseNormNs { get; private set; }

    /// <summary>Sum of the linear impulses sent to the cars of the server (N·s).</summary>
    public Vector3 SentNs => new((float)_sentX, (float)_sentY, (float)_sentZ);

    /// <summary>Sum of the linear impulses the cars of the server applied (N·s).</summary>
    public Vector3 AppliedNs => new((float)_appliedX, (float)_appliedY, (float)_appliedZ);

    /// <summary>Sum of the linear impulses the local car received (N·s).</summary>
    public Vector3 LocalNs => new((float)_localX, (float)_localY, (float)_localZ);

    /// <summary>Largest component of (sent + received by the local car): the momentum the pair gained, in N·s. Zero for an exchange without loss.</summary>
    public double PairImbalanceNs => Math.Max(Math.Abs(_sentX + _localX), Math.Max(Math.Abs(_sentY + _localY), Math.Abs(_sentZ + _localZ)));

    /// <summary>Largest component of (sent − applied): what is still in flight, or lost.</summary>
    public double InFlightNs => Math.Max(Math.Abs(_sentX - _appliedX), Math.Max(Math.Abs(_sentY - _appliedY), Math.Abs(_sentZ - _appliedZ)));

    public void Reset()
    {
        Array.Fill(_sentStep, -1L);
        Array.Fill(_appliedStep, -1L);
        Array.Clear(_sentCount);
        Array.Clear(_appliedCount);
        Sent = Applied = 0;
        MaxSentPerStep = MaxAppliedPerStep = 0;
        LocalImpulseNormNs = 0;
        _sentX = _sentY = _sentZ = _appliedX = _appliedY = _appliedZ = _localX = _localY = _localZ = 0;
    }

    public void RecordSent(int slot, long step, in Vector3 linearNs)
    {
        Sent++;
        _sentX += linearNs.X; _sentY += linearNs.Y; _sentZ += linearNs.Z;
        MaxSentPerStep = Math.Max(MaxSentPerStep, Count(_sentStep, _sentCount, slot, step));
    }

    public void RecordApplied(int slot, long step, in Vector3 linearNs)
    {
        Applied++;
        _appliedX += linearNs.X; _appliedY += linearNs.Y; _appliedZ += linearNs.Z;
        MaxAppliedPerStep = Math.Max(MaxAppliedPerStep, Count(_appliedStep, _appliedCount, slot, step));
    }

    /// <summary>The impulse the local car received in the step (sum of its contact impulses).</summary>
    public void RecordLocal(in Vector3 linearNs)
    {
        _localX += linearNs.X; _localY += linearNs.Y; _localZ += linearNs.Z;
        LocalImpulseNormNs += linearNs.Length();
    }

    private static int Count(long[] steps, int[] counts, int slot, long step)
    {
        if ((uint)slot >= (uint)steps.Length) return 0;
        if (steps[slot] != step) { steps[slot] = step; counts[slot] = 0; }
        return ++counts[slot];
    }
}
