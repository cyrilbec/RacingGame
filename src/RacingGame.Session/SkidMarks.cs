using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

public readonly record struct SkidMarkSample(long Attempt, int Wheel, Vector3 PositionMeters, Vector3 NormalUp,
    Vector2 HeadingXY, float WidthMeters, float Intensity01, bool OnCurb, bool StartsStrip);

/// <summary>Bounded single-producer, single-consumer queue; a full queue drops the new sample.</summary>
public sealed class SkidMarkQueue
{
    public const int DefaultCapacity = 16384;
    private readonly SkidMarkSample[] _items;
    private long _write, _read, _dropped;
    public SkidMarkQueue(int capacity = DefaultCapacity)
    {
        if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity));
        _items = new SkidMarkSample[capacity];
    }
    public long Dropped => Interlocked.Read(ref _dropped);
    public bool TryEnqueue(in SkidMarkSample sample)
    {
        long write = _write;
        if (write - Volatile.Read(ref _read) >= _items.Length) { Interlocked.Increment(ref _dropped); return false; }
        _items[(int)(write % _items.Length)] = sample;
        Volatile.Write(ref _write, write + 1);
        return true;
    }
    public bool TryDequeue(out SkidMarkSample sample)
    {
        long read = _read;
        if (read >= Volatile.Read(ref _write)) { sample = default; return false; }
        sample = _items[(int)(read % _items.Length)];
        Volatile.Write(ref _read, read + 1);
        return true;
    }
}

public sealed record SkidMarkSettings
{
    public float SpacingMeters { get; init; } = 0.05f;
    public float StartWatts { get; init; } = 4_000f;
    public float FullWatts { get; init; } = 30_000f;
    public float FrontWidthMeters { get; init; } = 0.30f;
    public float RearWidthMeters { get; init; } = 0.33f;
}

internal sealed class SkidMarkEmitter
{
    private struct WheelState { public bool Active, StartsStrip; public Vector3 Previous; public float Distance; }
    private readonly WheelState[] _wheels = new WheelState[4];
    private readonly SkidMarkSettings _settings;
    private readonly SkidMarkQueue _queue;
    private readonly ITrackQuery? _track;

    public SkidMarkEmitter(SkidMarkSettings settings, SkidMarkQueue queue, ITrackQuery? track)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!float.IsFinite(settings.SpacingMeters) || settings.SpacingMeters <= 0f ||
            !float.IsFinite(settings.StartWatts) || settings.StartWatts < 0f ||
            !float.IsFinite(settings.FullWatts) || settings.FullWatts <= settings.StartWatts ||
            !float.IsFinite(settings.FrontWidthMeters) || settings.FrontWidthMeters <= 0f ||
            !float.IsFinite(settings.RearWidthMeters) || settings.RearWidthMeters <= 0f)
            throw new ArgumentOutOfRangeException(nameof(settings));
        _settings = settings; _queue = queue; _track = track;
    }
    public void Reset() => Array.Clear(_wheels);
    public void Process(long attempt, in PhysicsTelemetry telemetry)
    {
        ProcessWheel(attempt, 0, telemetry.FrontLeft, telemetry.SpeedMps);
        ProcessWheel(attempt, 1, telemetry.FrontRight, telemetry.SpeedMps);
        ProcessWheel(attempt, 2, telemetry.RearLeft, telemetry.SpeedMps);
        ProcessWheel(attempt, 3, telemetry.RearRight, telemetry.SpeedMps);
    }
    private void ProcessWheel(long attempt, int wheel, in WheelTelemetry w, float speed)
    {
        ref WheelState state = ref _wheels[wheel];
        float power = (MathF.Abs(w.LongitudinalForceNewtons) * MathF.Abs(w.LongitudinalSlipRatio) +
            MathF.Abs(w.LateralForceNewtons) * MathF.Abs(MathF.Tan(w.SlipAngleRadians))) * MathF.Abs(speed);
        float intensity = Math.Clamp((power - _settings.StartWatts) / (_settings.FullWatts - _settings.StartWatts), 0f, 1f);
        if (!w.HasContact || !float.IsFinite(intensity) || intensity <= 0f) { state = default; return; }
        Vector3 position = w.ContactPositionMeters;
        if (!state.Active) { state.Active = true; state.StartsStrip = true; state.Previous = position; return; }
        Vector3 delta = position - state.Previous;
        float distance = delta.Length();
        Vector2 xy = new(delta.X, delta.Y);
        if (!float.IsFinite(distance) || xy.LengthSquared() < 1e-12f) { state.Previous = position; return; }
        Vector2 heading = Vector2.Normalize(xy);
        float next = _settings.SpacingMeters - state.Distance;
        while (next <= distance)
        {
            Vector3 point = state.Previous + delta * (next / distance);
            Vector3 normal = Vector3.UnitZ;
            bool curb = false;
            if (_track is not null && _track.TryQuery(in point, out TrackSurfaceSample surface))
            { normal = surface.Normal; curb = surface.MaterialId == SurfaceMaterialId.Curb; }
            SkidMarkSample sample = new(attempt, wheel, point, normal, heading,
                wheel < 2 ? _settings.FrontWidthMeters : _settings.RearWidthMeters, intensity, curb, state.StartsStrip);
            if (_queue.TryEnqueue(in sample)) state.StartsStrip = false;
            else state.StartsStrip = true;
            next += _settings.SpacingMeters;
        }
        state.Distance = distance - (next - _settings.SpacingMeters);
        state.Previous = position;
    }
}
