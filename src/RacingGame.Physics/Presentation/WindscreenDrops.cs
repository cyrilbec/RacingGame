using System.Numerics;

namespace RacingGame.Physics.Presentation;

/// <summary>
/// Persistent drops on the windscreen (Lagrangian) over an Eulerian film. Pure, no Godot, no allocation per step.
/// Skeleton: pool, RNG, substeps, order of the stages, removal and compaction; the stages themselves are empty.
/// </summary>
public sealed partial class WindscreenDrops
{
    private const float MaxApparentGravityMps2 = 60f;

    private readonly WindscreenDropSpecs _specs;
    private readonly float _width, _height, _sinTheta, _cosTheta, _substep;
    private readonly float[] _x, _y, _vx, _vy, _volume, _radius;
    private readonly bool[] _pinned;
    private readonly float[] _beadVolume, _previousAngle, _angle;
    private readonly WindscreenFilm _film;
    private readonly WindscreenAirflow _airflow;
    private int _count;
    private uint _rng;
    private float _accumulator;
    private bool _hasPrevious;
    private double _impactAccumulator;
    private Vector2 _apparentGravity;
    private float _vibration;
    private Vector3 _forceLow;
    private bool _forceLowReady;

    public WindscreenDrops(WindscreenGlass glass, WindscreenDropSpecs specs)
    {
        ArgumentNullException.ThrowIfNull(glass);
        ArgumentNullException.ThrowIfNull(specs);
        if (specs.Capacity < 1) throw new ArgumentOutOfRangeException(nameof(specs), "Capacity must be positive.");
        if (!(specs.SubstepSeconds > 0f) || !float.IsFinite(specs.SubstepSeconds)) throw new ArgumentOutOfRangeException(nameof(specs), "Substep must be positive.");
        _specs = specs;
        _width = glass.WidthMeters;
        _height = glass.HeightMeters;
        float theta = float.IsFinite(glass.InclinationRad) ? Math.Clamp(glass.InclinationRad, .05f, MathF.PI / 2f - .05f) : .5f;
        _sinTheta = MathF.Sin(theta);
        _cosTheta = MathF.Cos(theta);
        _substep = specs.SubstepSeconds;
        int capacity = specs.Capacity;
        _x = new float[capacity]; _y = new float[capacity];
        _vx = new float[capacity]; _vy = new float[capacity];
        _volume = new float[capacity]; _radius = new float[capacity];
        _pinned = new bool[capacity];
        InitializeCoalescenceGrid(capacity);
        int blades = Math.Min(glass.Blades.Length, 4);
        _beadVolume = new float[blades];
        _previousAngle = new float[blades];
        _angle = new float[blades];
        _film = new WindscreenFilm(glass, specs);
        _airflow = new WindscreenAirflow(glass);
        InitializeFilmFlow();
        Reset();
    }

    public void Reset()
    {
        _count = 0;
        ClearChecked();
        _rng = _specs.Seed == 0 ? 0x9E3779B9u : _specs.Seed;
        _accumulator = 0f;
        _hasPrevious = false;
        _impactAccumulator = 0;
        _apparentGravity = new Vector2(0f, -WindscreenDropPhysics.Gravity * _sinTheta);
        _vibration = 0f;
        _forceLowReady = false;
        Array.Clear(_beadVolume);
        Array.Clear(_previousAngle);
        Array.Clear(_angle);
        _film.Clear();
        ImpactCount = 0;
        ImpactVolume = SplashLostVolume = EdgeLostVolume = DryingLostVolume = 0;
    }

    public int Count => _count;
    public ReadOnlySpan<float> X => _x.AsSpan(0, _count);
    public ReadOnlySpan<float> Y => _y.AsSpan(0, _count);
    public ReadOnlySpan<float> VelocityX => _vx.AsSpan(0, _count);
    public ReadOnlySpan<float> VelocityY => _vy.AsSpan(0, _count);
    public ReadOnlySpan<float> Volume => _volume.AsSpan(0, _count);
    public ReadOnlySpan<float> ContactRadius => _radius.AsSpan(0, _count);
    public ReadOnlySpan<bool> Pinned => _pinned.AsSpan(0, _count);
    public WindscreenFilm Film => _film;
    public long ImpactCount { get; private set; }
    public double ImpactVolume { get; private set; }
    public double SplashLostVolume { get; private set; }
    public double EdgeLostVolume { get; private set; }
    /// <summary>Volume evaporated by drying (m³, cumulated since Reset; decision 2026-11-29).</summary>
    public double DryingLostVolume { get; private set; }
    /// <summary>Normal vibration level of the glass (m/s²), filled with the inertia prompt.</summary>
    internal float VibrationMps2 => _vibration;

    public float BladeBeadVolume(int blade) => (uint)blade < (uint)_beadVolume.Length ? _beadVolume[blade] : 0f;

    /// <summary>Radial classes (m³) of the blade bead; empty until prompt 11.</summary>
    internal ReadOnlySpan<float> BeadBins(int blade) => ReadOnlySpan<float>.Empty;

    public double VolumeOnGlass()
    {
        double sum = _film.Volume();
        for (int i = 0; i < _count; i++) sum += _volume[i];
        for (int b = 0; b < _beadVolume.Length; b++) sum += _beadVolume[b];
        return sum;
    }

    /// <summary>Test hook: adds a pinned drop; −1 when the pool is full.</summary>
    internal int Add(Vector2 positionGlass, float volume)
    {
        if (_count >= _x.Length) return -1;
        int i = _count++;
        _x[i] = positionGlass.X; _y[i] = positionGlass.Y;
        _vx[i] = 0f; _vy[i] = 0f;
        _volume[i] = volume;
        _radius[i] = WindscreenDropPhysics.ContactRadiusMeters(volume, _specs.ContactAngleRad);
        _pinned[i] = true;
        return i;
    }

    internal float Next01()
    {
        uint x = _rng;
        x ^= x << 13; x ^= x >> 17; x ^= x << 5;
        _rng = x;
        return (x >> 8) * (1f / (1 << 24));
    }

    public void Step(float dt, float rainRateMmPerH, in Vector3 airVelocityBodyMps, in Vector3 specificForceBodyMps2,
        ReadOnlySpan<float> bladeAnglesRad, float sprayKgPerM2PerS)
    {
        if (!(dt > 0f) || !float.IsFinite(dt)) return;
        dt = MathF.Min(dt, .1f);
        float rain = float.IsFinite(rainRateMmPerH) ? MathF.Max(0f, rainRateMmPerH) : 0f;
        Vector3 air = Finite(airVelocityBodyMps) ? airVelocityBodyMps : Vector3.Zero;
        Vector3 force = Finite(specificForceBodyMps2) ? specificForceBodyMps2 : new Vector3(0f, 0f, WindscreenDropPhysics.Gravity);
        float spray = float.IsFinite(sprayKgPerM2PerS) ? MathF.Max(0f, sprayKgPerM2PerS) : 0f;

        _accumulator += dt;
        int n = (int)MathF.Floor(_accumulator / _substep + 1e-3f);
        _accumulator = MathF.Max(0f, _accumulator - n * _substep);
        int blades = Math.Min(_angle.Length, bladeAnglesRad.Length);
        MarkBeadCandidates();
        for (int k = 0; k < n; k++)
        {
            float t = (k + 1f) / n;
            for (int b = 0; b < blades; b++)
            {
                float now = float.IsFinite(bladeAnglesRad[b]) ? bladeAnglesRad[b] : 0f;
                float prev = _hasPrevious ? _previousAngle[b] : now;
                _angle[b] = prev + (now - prev) * t;
            }
            ApplyGlassInputs(_substep, force);
            StepImpacts(_substep, rain, air);
            StepForces(_substep, air);
            StepBlades(_substep);
            StepCoalescence();
            RemoveOutside();
        }
        for (int b = 0; b < blades; b++) _previousAngle[b] = float.IsFinite(bladeAnglesRad[b]) ? bladeAnglesRad[b] : 0f;
        _hasPrevious = true;
        StepFilm(dt, rain, air, spray);
    }

    private static bool Finite(in Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    /// <summary>Apparent gravity on the glass (capped load) and vibrations (prompt 07).</summary>
    private void ApplyGlassInputs(float h, in Vector3 specificForce)
    {
        Vector3 load = -specificForce;
        float norm = load.Length();
        if (norm > MaxApparentGravityMps2) load *= MaxApparentGravityMps2 / norm;
        _apparentGravity = new Vector2(-load.Y, -load.X * _cosTheta + load.Z * _sinTheta);
        StepVibration(h, specificForce);
    }

    /// <summary>Normal vibrations: high-passed specific force (0,05 s), envelope with a 0,2 s decay (contract forces).</summary>
    private void StepVibration(float h, in Vector3 specificForce)
    {
        if (!_forceLowReady)
        {
            _forceLow = specificForce;
            _forceLowReady = true;
        }
        _forceLow += (specificForce - _forceLow) * (1f - MathF.Exp(-h / 0.05f));
        Vector3 residual = specificForce - _forceLow;
        float e = MathF.Abs(residual.X * _sinTheta + residual.Z * _cosTheta);
        _vibration = MathF.Max(e, _vibration * MathF.Exp(-h / 0.2f));
    }

    /// <summary>Blade bead, transport and deposit (prompt 11).</summary>
    private void StepBlades(float h) { _ = _angle; }

    /// <summary>Drops out of the glass, or emptied into the film (zero volume), leave the pool; the last one takes the slot.</summary>
    private void RemoveOutside()
    {
        for (int i = _count - 1; i >= 0; i--)
        {
            bool inside = _x[i] >= 0f && _x[i] <= _width && _y[i] >= 0f && _y[i] <= _height;
            if (inside && _volume[i] > 0f) continue;
            EdgeLostVolume += _volume[i];
            int last = --_count;
            if (i != last)
            {
                _x[i] = _x[last]; _y[i] = _y[last];
                _vx[i] = _vx[last]; _vy[i] = _vy[last];
                _volume[i] = _volume[last]; _radius[i] = _radius[last];
                _pinned[i] = _pinned[last];
            }
        }
    }
}
