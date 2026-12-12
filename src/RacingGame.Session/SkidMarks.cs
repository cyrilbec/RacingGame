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
    /// <summary>Brush saturation (<c>WheelTelemetry.TireSaturation</c>, 1 = the whole patch slides) at which a mark starts.</summary>
    public float OnsetSaturation { get; init; } = 1.2f;
    /// <summary>Brush saturation of a full mark.</summary>
    public float FullSaturation { get; init; } = 2.5f;
    /// <summary>
    /// Réglages d'une voiture. Le mode nouveau publie la saturation plafonnée à 1 (<c>min(u, 1)</c>, contrat C4) : un pneu qui glisse sur
    /// toute son empreinte atteint 1 sans jamais le dépasser, d'où un départ et une marque pleine à 0,97 et 1 (comme le crissement de ses
    /// montes) ; avec les seuils du mode historique (1,2 et 2,5) cette voiture ne laisserait aucune trace.
    /// </summary>
    /// <param name="saturationCappedAtOne">Vrai pour une voiture du mode nouveau (<c>VehicleSpecs.PhysicsModel</c> non nul).</param>
    public static SkidMarkSettings For(bool saturationCappedAtOne) =>
        saturationCappedAtOne ? new SkidMarkSettings { OnsetSaturation = .97f, FullSaturation = 1f } : new SkidMarkSettings();

    /// <summary>Friction power of the tread (W) at which a sliding tyre starts to mark, then marks fully.</summary>
    public float StartWatts { get; init; } = 4_000f;
    public float FullWatts { get; init; } = 30_000f;
    public float FrontWidthMeters { get; init; } = 0.30f;
    public float RearWidthMeters { get; init; } = 0.33f;

    /// <summary>Friction power of the tread over the road (W): slip force times sliding speed on each axis.</summary>
    public static float SlipPowerWatts(in WheelTelemetry w, float speedMps) =>
        (MathF.Abs(w.LongitudinalForceNewtons) * MathF.Abs(w.LongitudinalSlipRatio) +
            MathF.Abs(w.LateralForceNewtons) * MathF.Abs(MathF.Tan(w.SlipAngleRadians))) * MathF.Abs(speedMps);

    /// <summary>
    /// Mark intensity in [0,1]. A tyre marks the road once it slides past its peak: the intensity rises with the brush saturation
    /// beyond the onset and with the friction power. A tyre that still holds leaves nothing, whatever the grip it uses.
    /// </summary>
    public float Intensity(in WheelTelemetry w, float speedMps)
    {
        if (!w.HasContact) return 0f;
        float intensity = Math.Clamp((w.TireSaturation - OnsetSaturation) / (FullSaturation - OnsetSaturation), 0f, 1f) *
            Math.Clamp((SlipPowerWatts(in w, speedMps) - StartWatts) / (FullWatts - StartWatts), 0f, 1f);
        return float.IsFinite(intensity) ? intensity : 0f;
    }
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
            !float.IsFinite(settings.OnsetSaturation) || settings.OnsetSaturation < 0f ||
            !float.IsFinite(settings.FullSaturation) || settings.FullSaturation <= settings.OnsetSaturation ||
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
        float intensity = _settings.Intensity(in w, speed);
        if (intensity <= 0f) { state = default; return; }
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
