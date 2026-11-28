using RacingGame.Physics.Contracts;

namespace RacingGame.Session;

/// <summary>
/// One physics step of high-passed suspension forces, in newtons (front left, front right, rear left, rear right).
/// The static weight and the slow load transfers are already removed.
/// </summary>
public readonly record struct CabinVibrationSample(
    long Attempt, long Step, float FrontLeft, float FrontRight, float RearLeft, float RearRight)
{
    public float Get(int wheel) => wheel switch { 0 => FrontLeft, 1 => FrontRight, 2 => RearLeft, _ => RearRight };
}

/// <summary>
/// Lock-free, allocation-free single-producer (physics thread) / single-consumer (audio render thread) ring of
/// <see cref="CabinVibrationSample"/> at the simulation rate. When full, the newest sample is dropped and counted.
/// </summary>
public sealed class CabinVibrationQueue
{
    /// <summary>Capacity at the reference rate; <see cref="CapacityFor"/> keeps the same duration (about 10 s) at other rates.</summary>
    public const int DefaultCapacity = 4096;
    public static int CapacityFor(int rateHz) => (int)((long)DefaultCapacity * rateHz / SimulationRate.ReferenceFrequencyHz);
    private readonly CabinVibrationSample[] _items;
    private long _write, _read, _dropped;

    public CabinVibrationQueue(int capacity = DefaultCapacity, int rateHz = SimulationRate.ReferenceFrequencyHz)
    {
        if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity));
        if (rateHz <= 0) throw new ArgumentOutOfRangeException(nameof(rateHz));
        _items = new CabinVibrationSample[capacity];
        RateHz = rateHz;
    }

    /// <summary>Rate at which the producer writes one sample per physics step, in hertz.</summary>
    public int RateHz { get; }
    public int Capacity => _items.Length;
    public long DroppedCount => Interlocked.Read(ref _dropped);
    /// <summary>Samples waiting to be read (exact on the consumer thread, a lower bound elsewhere).</summary>
    public int Count => (int)(Volatile.Read(ref _write) - Volatile.Read(ref _read));

    public bool TryWrite(in CabinVibrationSample value)
    {
        long write = _write;
        if (write - Volatile.Read(ref _read) >= _items.Length) { Interlocked.Increment(ref _dropped); return false; }
        _items[(int)(write % _items.Length)] = value;
        Volatile.Write(ref _write, write + 1);
        return true;
    }

    public bool TryRead(out CabinVibrationSample value)
    {
        long read = _read;
        if (read >= Volatile.Read(ref _write)) { value = default; return false; }
        value = _items[(int)(read % _items.Length)];
        Volatile.Write(ref _read, read + 1);
        return true;
    }

    /// <summary>Consumer side only: looks at the oldest sample without removing it.</summary>
    public bool TryPeek(out CabinVibrationSample value)
    {
        long read = _read;
        if (read >= Volatile.Read(ref _write)) { value = default; return false; }
        value = _items[(int)(read % _items.Length)];
        return true;
    }
}

/// <summary>
/// Physics-thread pre-processing: a second-order Butterworth high-pass per wheel applied to
/// <see cref="WheelTelemetry.SuspensionForceNewtons"/>. Wheels without contact fade their input towards zero at a
/// bounded slew, so lift-off does not release the static load as a click; a landing is a real step and stays one.
/// Allocation free after construction.
/// </summary>
public sealed class CabinVibrationFilter
{
    public const float DefaultHighPassHz = 18f;
    public const float DefaultReleaseSlewNewtonsPerSecond = 30_000f;
    private const double ForceLimitNewtons = 200_000d;

    private readonly double[] _x1 = new double[4], _x2 = new double[4], _y1 = new double[4], _y2 = new double[4], _input = new double[4];
    private double _b0, _b1, _b2, _a1, _a2, _maxRelease;

    public CabinVibrationFilter(int rateHz, float highPassHz = DefaultHighPassHz,
        float releaseSlewNewtonsPerSecond = DefaultReleaseSlewNewtonsPerSecond)
    {
        if (rateHz <= 0) throw new ArgumentOutOfRangeException(nameof(rateHz));
        if (!float.IsFinite(highPassHz) || highPassHz <= 0f || highPassHz >= rateHz * .25f)
            throw new ArgumentOutOfRangeException(nameof(highPassHz));
        double w0 = 2d * Math.PI * highPassHz / rateHz;
        double cos = Math.Cos(w0), alpha = Math.Sin(w0) / (2d * Math.Sqrt(.5d));
        double a0 = 1d + alpha;
        _b0 = (1d + cos) / 2d / a0; _b1 = -(1d + cos) / a0; _b2 = _b0;
        _a1 = -2d * cos / a0; _a2 = (1d - alpha) / a0;
        _maxRelease = Math.Max(0d, releaseSlewNewtonsPerSecond) / rateHz;
    }

    public void Reset()
    {
        Array.Clear(_x1); Array.Clear(_x2); Array.Clear(_y1); Array.Clear(_y2); Array.Clear(_input);
    }

    public CabinVibrationSample Process(long attempt, long step, in PhysicsTelemetry telemetry) => new(attempt, step,
        Run(0, in telemetry.FrontLeft), Run(1, in telemetry.FrontRight), Run(2, in telemetry.RearLeft), Run(3, in telemetry.RearRight));

    private float Run(int wheel, in WheelTelemetry w)
    {
        double force = double.IsFinite(w.SuspensionForceNewtons)
            ? Math.Clamp((double)w.SuspensionForceNewtons, -ForceLimitNewtons, ForceLimitNewtons) : 0d;
        double previous = _input[wheel];
        double x = force;
        if (!w.HasContact) x = previous + Math.Clamp(-previous, -_maxRelease, _maxRelease);
        _input[wheel] = x;
        double y = _b0 * x + _b1 * _x1[wheel] + _b2 * _x2[wheel] - _a1 * _y1[wheel] - _a2 * _y2[wheel];
        _x2[wheel] = _x1[wheel]; _x1[wheel] = x; _y2[wheel] = _y1[wheel]; _y1[wheel] = y;
        return (float)y;
    }
}
