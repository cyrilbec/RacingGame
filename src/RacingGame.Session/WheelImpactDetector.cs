using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

/// <summary>
/// Turns the per-wheel suspension telemetry into <see cref="SimulationAudioEventKind.WheelImpact"/> events: bump-stop
/// strike, landing after a lift, kerb entry. Reads telemetry only; no allocation, lock or I/O after construction.
/// </summary>
public sealed class WheelImpactDetector
{
    public const int WheelCount = 4;
    public const float BumpStopMinSpeedMps = .25f, BumpStopSpeedRefMps = 1.5f;
    public const float LandingMinSpeedMps = .3f, LandingSpeedRefMps = 2f;
    public const float KerbMinSpeedMps = .3f, KerbSpeedRefMps = 1.2f, KerbScale = .7f;
    public const double AirSeconds = .08, RefractorySeconds = .12;
    private const double Epsilon = 1e-9;
    private const float FallbackEngagementFraction = .95f;

    private readonly float[] _engagement = new float[WheelCount];
    private readonly float[] _previousCompression = new float[WheelCount];
    private readonly double[] _airSince = new double[WheelCount];
    private readonly double[] _lastEmitted = new double[WheelCount];
    private readonly bool[] _wasAir = new bool[WheelCount];
    private readonly bool[] _wasCurb = new bool[WheelCount];
    private bool _hasPrevious;

    /// <param name="travelMeters">Suspension travel of FL, FR, RL, RR.</param>
    /// <param name="bumpStopEngagementMeters">Compression where the bump stop engages, per wheel; 0 or less falls back to 0.95 of the travel.</param>
    public WheelImpactDetector(ReadOnlySpan<float> travelMeters, ReadOnlySpan<float> bumpStopEngagementMeters)
    {
        for (int w = 0; w < WheelCount; w++)
        {
            float travel = w < travelMeters.Length ? travelMeters[w] : 0f;
            float engagement = w < bumpStopEngagementMeters.Length ? bumpStopEngagementMeters[w] : 0f;
            _engagement[w] = engagement > 0f && float.IsFinite(engagement) ? engagement : FallbackEngagementFraction * travel;
        }
        Reset();
    }

    public void Reset()
    {
        _hasPrevious = false;
        for (int w = 0; w < WheelCount; w++)
        {
            _previousCompression[w] = 0f; _airSince[w] = 0d; _lastEmitted[w] = double.NegativeInfinity;
            _wasAir[w] = false; _wasCurb[w] = false;
        }
    }

    /// <summary>Writes at most one event per wheel and step; a full queue drops it. Returns the number of events written.</summary>
    public int Process(double timeSeconds, in PhysicsTelemetry telemetry, long attempt, long tick, SimulationAudioEventQueue queue)
    {
        int written = 0;
        written += ProcessWheel(0, in telemetry.FrontLeft, timeSeconds, attempt, tick, queue);
        written += ProcessWheel(1, in telemetry.FrontRight, timeSeconds, attempt, tick, queue);
        written += ProcessWheel(2, in telemetry.RearLeft, timeSeconds, attempt, tick, queue);
        written += ProcessWheel(3, in telemetry.RearRight, timeSeconds, attempt, tick, queue);
        _hasPrevious = true;
        return written;
    }

    private int ProcessWheel(int wheel, in WheelTelemetry w, double t, long attempt, long tick, SimulationAudioEventQueue queue)
    {
        float c = float.IsFinite(w.SuspensionCompressionMeters) ? w.SuspensionCompressionMeters : 0f;
        // SuspensionSpeedMps is already positive in compression (VehicleSimulator.Suspension.cs): no sign change.
        float v = float.IsFinite(w.SuspensionSpeedMps) ? w.SuspensionSpeedMps : 0f;
        bool contact = w.HasContact;
        bool curb = contact && w.Surface == SurfaceType.Curb;
        float previous = _previousCompression[wheel];
        bool wasAir = _wasAir[wheel], wasCurb = _wasCurb[wheel];
        double airSince = _airSince[wheel];
        bool known = _hasPrevious;

        _previousCompression[wheel] = c;
        _wasCurb[wheel] = curb;
        _wasAir[wheel] = !contact;
        if (!contact && !wasAir) _airSince[wheel] = t;
        if (!known) { if (!contact) _airSince[wheel] = t; return 0; }

        ImpactCause cause = default;
        float strength = 0f;
        bool candidate = false;
        if (contact && wasAir && t - airSince >= AirSeconds - Epsilon && v >= LandingMinSpeedMps)
        {
            cause = ImpactCause.Landing; strength = Math.Clamp(v / LandingSpeedRefMps, 0f, 1f); candidate = true;
        }
        else if (previous < _engagement[wheel] && _engagement[wheel] <= c && v >= BumpStopMinSpeedMps)
        {
            cause = ImpactCause.BumpStop; strength = Math.Clamp(v / BumpStopSpeedRefMps, 0f, 1f); candidate = true;
        }
        else if (curb && !wasCurb && v >= KerbMinSpeedMps)
        {
            cause = ImpactCause.KerbStrike; strength = KerbScale * Math.Clamp(v / KerbSpeedRefMps, 0f, 1f); candidate = true;
        }
        if (!candidate || t - _lastEmitted[wheel] < RefractorySeconds - Epsilon) return 0;
        _lastEmitted[wheel] = t;
        SimulationAudioEvent e = new(attempt, tick, SimulationAudioEventKind.WheelImpact, strength)
        {
            Detail = new ImpactDetail(DamageZone.Floor, (byte)wheel, cause, w.ContactPositionMeters, v)
        };
        return queue.TryWrite(in e) ? 1 : 0;
    }
}
