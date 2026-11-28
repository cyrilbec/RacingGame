using RacingGame.Physics.Presentation;

namespace RacingGame.Session;

/// <summary>Excitation of one blade at one physics step: what the DSP shapes into the friction sound.</summary>
public readonly record struct WiperAudioBlade(float SlipSpeedMps, float NormalForceNewtons, float StickSlip01);

/// <summary>
/// One physics step of the wiper system, as published to the audio thread: the motor block, then one block per blade (up to
/// <see cref="WiperSpecs.MaxBlades"/>, <see cref="BladeCount"/> in use). Physical quantities only; the timbre is made by the DSP.
/// </summary>
public readonly record struct WiperAudioSample(
    long Attempt, long Step, int BladeCount, float RotorRpm, float CurrentAmps, WiperMotorState MotorState, WiperEvents Events,
    WiperAudioBlade Blade0, WiperAudioBlade Blade1, WiperAudioBlade Blade2, WiperAudioBlade Blade3)
{
    public WiperAudioBlade Get(int blade) => blade switch { 0 => Blade0, 1 => Blade1, 2 => Blade2, _ => Blade3 };

    /// <summary>Reads the state of <paramref name="system"/> after a step. Allocation free.</summary>
    public static WiperAudioSample From(long attempt, long step, WiperSystem system)
    {
        int count = system.BladeCount;
        return new(attempt, step, count, system.RotorRpm, system.CurrentAmps, system.MotorState, system.Events,
            Block(system, 0, count), Block(system, 1, count), Block(system, 2, count), Block(system, 3, count));
    }

    private static WiperAudioBlade Block(WiperSystem system, int index, int count)
    {
        if (index >= count) return default;
        ref readonly WiperBladeState b = ref system.Blade(index);
        return new(b.SlipSpeedMps, b.NormalForceNewtons, b.StickSlip01);
    }
}

/// <summary>
/// Lock-free, allocation-free single-producer (physics thread) / single-consumer (audio render thread) ring of
/// <see cref="WiperAudioSample"/> at the simulation rate, the twin of <see cref="CabinVibrationQueue"/>. When full, the newest
/// sample is dropped and counted.
/// </summary>
public sealed class WiperAudioQueue
{
    /// <summary>Capacity at the reference rate; <see cref="CapacityFor"/> keeps the same duration (about 10 s) at other rates.</summary>
    public const int DefaultCapacity = 4096;
    public static int CapacityFor(int rateHz) => (int)((long)DefaultCapacity * rateHz / SimulationRate.ReferenceFrequencyHz);
    private readonly WiperAudioSample[] _items;
    private long _write, _read, _dropped;

    public WiperAudioQueue(int capacity = DefaultCapacity, int rateHz = SimulationRate.ReferenceFrequencyHz)
    {
        if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity));
        if (rateHz <= 0) throw new ArgumentOutOfRangeException(nameof(rateHz));
        _items = new WiperAudioSample[capacity];
        RateHz = rateHz;
    }

    /// <summary>Rate at which the producer writes one sample per physics step, in hertz.</summary>
    public int RateHz { get; }
    public int Capacity => _items.Length;
    public long DroppedCount => Interlocked.Read(ref _dropped);
    /// <summary>Samples waiting to be read (exact on the consumer thread, a lower bound elsewhere).</summary>
    public int Count => (int)(Volatile.Read(ref _write) - Volatile.Read(ref _read));

    public bool TryWrite(in WiperAudioSample value)
    {
        long write = _write;
        if (write - Volatile.Read(ref _read) >= _items.Length) { Interlocked.Increment(ref _dropped); return false; }
        _items[(int)(write % _items.Length)] = value;
        Volatile.Write(ref _write, write + 1);
        return true;
    }

    public bool TryRead(out WiperAudioSample value)
    {
        long read = _read;
        if (read >= Volatile.Read(ref _write)) { value = default; return false; }
        value = _items[(int)(read % _items.Length)];
        Volatile.Write(ref _read, read + 1);
        return true;
    }

    /// <summary>Consumer side only: looks at the oldest sample without removing it.</summary>
    public bool TryPeek(out WiperAudioSample value)
    {
        long read = _read;
        if (read >= Volatile.Read(ref _write)) { value = default; return false; }
        value = _items[(int)(read % _items.Length)];
        return true;
    }
}
