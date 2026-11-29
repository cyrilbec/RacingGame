using System.Numerics;

namespace RacingGame.Physics.Presentation;

/// <summary>Water on the windscreen: the sectors the blades sweep, the rest of the glass, the drops' flow.</summary>
public sealed record WindscreenWaterSpecs
{
    /// <summary>Angular sectors over the sweep of each blade. Default 32.</summary>
    public int SectorsPerBlade { get; init; } = 32;
    /// <summary>Coverage gained per mm of rain received. Default 2.5.</summary>
    public float CoveragePerMm { get; init; } = 2.5f;
    /// <summary>Air speed above which the air pushes the drops upward (m/s). Default 25.</summary>
    public float BlowOffSpeedMps { get; init; } = 25f;
    /// <summary>Coverage left on a sector the blade has just crossed. Default 0.05.</summary>
    public float ResidualAfterWipe { get; init; } = .05f;
    /// <summary>Drying time constant without rain (s). Default 90.</summary>
    public float DryingSeconds { get; init; } = 90f;
    /// <summary>Inclination of the glass above the horizontal (rad), bounded to [0.05 ; π/2 − 0.05]; not finite → 0.5. Default 0.5.</summary>
    public float InclinationRad { get; init; } = .5f;
    /// <summary>Acceleration that unpins a large drop (r ≈ 2 mm, m/s²). Default 3.</summary>
    public float PinningMps2 { get; init; } = 3f;
    /// <summary>Terminal speed per m/s² above the pinning (s). Default 0.05.</summary>
    public float MobilitySeconds { get; init; } = .05f;
    /// <summary>Maximum speed of a drop (m/s). Default 2.</summary>
    public float MaxDropSpeedMps { get; init; } = 2f;
}

/// <summary>
/// Water on the windscreen, pure presentation, no Godot, no allocation per step. Each blade owns <c>SectorsPerBlade</c>
/// angular sectors over its sweep; a blade that crosses a sector between two steps (not only one that sits on it) wipes it.
/// The coverage (0 to 1) is what the viewer shows; the film (0 to 1) is the water the rubber slides on
/// (<see cref="WetnessUnderBlade"/>). The glass outside the swept zone is a single <see cref="UnsweptCoverage"/>.
/// </summary>
public sealed class WindscreenWater
{
    /// <summary>Share of the water of the glass left as a film on a freshly wiped sector.</summary>
    private const float FilmAfterWipe = .7f;
    /// <summary>Speed at which a rain rate under this value (mm/h) counts as no rain: the glass dries.</summary>
    private const float NoRainMmPerHour = .01f;
    /// <summary>Coverage lost per second outside the swept zone when the air speed is twice the blow-off speed.</summary>
    private const float BlowOffPerSecond = .25f;
    private const float RainSpeedScaleMps = 15f;
    private const float GravityMps2 = 9.80665f;
    private const float SmallDropScale = .4f;
    private const float DropLagSeconds = .12f;
    private const float MaxApparentGravityMps2 = 60f;
    private const float RenewBaseHz = .02f;
    private const float RenewPerMmPerSecond = 20f;
    private const float WrapPeriod = 1000f;
    /// <summary>Share of the coverage above the residual that a blade takes on its load when it wipes a sector.</summary>
    private const float LoadPerCoverage = .25f;
    private const float LoadDecaySeconds = 2f;
    private const float EdgeDecaySeconds = 6f;
    private const float EdgeBlowOffPerSecond = .25f;
    private const float FillSeconds = .6f;
    private const float SinceWipeCapSeconds = 10f;

    private readonly WindscreenWaterSpecs _specs;
    private readonly int _bladeCount, _sectors;
    private readonly float[] _coverage, _film, _previousAngle;
    private bool _hasPrevious;
    private float _lastMin, _lastMax;
    private float _unswept;
    private Vector2 _flow = new(0f, -1f);
    private readonly float[] _angle;
    private readonly float _sinTheta, _cosTheta, _aeroGain;
    private Vector2 _dropVelocity, _smallVelocity, _dropOffset, _smallOffset;
    private float _renewPhase;
    private readonly float[] _load, _direction, _edge, _sinceWipe;

    public WindscreenWater(WindscreenWaterSpecs specs, int bladeCount)
    {
        ArgumentNullException.ThrowIfNull(specs);
        if (specs.SectorsPerBlade < 2) throw new ArgumentException("A blade needs at least two sectors.", nameof(specs));
        if (bladeCount < 1) throw new ArgumentOutOfRangeException(nameof(bladeCount));
        _specs = specs;
        _bladeCount = bladeCount;
        _sectors = specs.SectorsPerBlade;
        _coverage = new float[bladeCount * _sectors];
        _film = new float[bladeCount * _sectors];
        _previousAngle = new float[bladeCount];
        _angle = new float[bladeCount];
        _load = new float[bladeCount];
        _direction = new float[bladeCount];
        Array.Fill(_direction, 1f);
        _edge = new float[bladeCount * 2];
        _sinceWipe = new float[bladeCount * _sectors];
        Array.Fill(_sinceWipe, SinceWipeCapSeconds);
        float theta = float.IsFinite(specs.InclinationRad) ? Math.Clamp(specs.InclinationRad, .05f, MathF.PI / 2f - .05f) : .5f;
        _sinTheta = MathF.Sin(theta);
        _cosTheta = MathF.Cos(theta);
        float denominator = MathF.Max(specs.BlowOffSpeedMps, 1f) * _cosTheta;
        _aeroGain = (GravityMps2 * _sinTheta + specs.PinningMps2) / (denominator * denominator);
    }

    /// <summary>Water with simulated drops over the same glass (<see cref="Drops"/>); the analytic model is unchanged.</summary>
    public WindscreenWater(WindscreenWaterSpecs specs, int bladeCount, WindscreenGlass glass, WindscreenDropSpecs dropSpecs)
        : this(specs, bladeCount)
    {
        Drops = new WindscreenDrops(glass, dropSpecs);
    }

    /// <summary>Simulated drops, null with the constructor without glass.</summary>
    public WindscreenDrops? Drops { get; }

    public void Reset()
    {
        Drops?.Reset();
        Array.Clear(_coverage);
        Array.Clear(_film);
        _hasPrevious = false;
        _unswept = 0f;
        _flow = new Vector2(0f, -1f);
        _dropVelocity = _smallVelocity = _dropOffset = _smallOffset = Vector2.Zero;
        _renewPhase = 0f;
        Array.Clear(_load);
        Array.Fill(_direction, 1f);
        Array.Clear(_edge);
        Array.Fill(_sinceWipe, SinceWipeCapSeconds);
    }

    /// <summary>Step with the vehicle at rest: the specific force is gravity alone.</summary>
    /// <param name="dt">Step (s).</param>
    /// <param name="rainRateMmPerH">Rain rate (mm/h).</param>
    /// <param name="airVelocityBodyMps">Air velocity relative to the vehicle, body frame (X forward).</param>
    /// <param name="bladeAnglesRad">Displayed angle of each blade.</param>
    /// <param name="sweepMinRad">Start of the sweep.</param>
    /// <param name="sweepMaxRad">End of the sweep.</param>
    /// <param name="sprayKgPerM2PerS">Spray received (kg/m²/s, 1 kg/m² = 1 mm).</param>
    public void Step(float dt, float rainRateMmPerH, in Vector3 airVelocityBodyMps,
        ReadOnlySpan<float> bladeAnglesRad, float sweepMinRad, float sweepMaxRad, float sprayKgPerM2PerS)
        => Step(dt, rainRateMmPerH, airVelocityBodyMps, new Vector3(0f, 0f, GravityMps2), bladeAnglesRad, sweepMinRad, sweepMaxRad, sprayKgPerM2PerS);

    /// <summary>Step with the specific force of the vehicle: the drops slide on the glass and the air shears them.</summary>
    /// <param name="dt">Step (s).</param>
    /// <param name="rainRateMmPerH">Rain rate (mm/h).</param>
    /// <param name="airVelocityBodyMps">Air velocity relative to the vehicle, body frame (X forward).</param>
    /// <param name="specificForceBodyMps2">Specific force, body frame (m/s², (0, 0, g) at rest).</param>
    /// <param name="bladeAnglesRad">Displayed angle of each blade.</param>
    /// <param name="sweepMinRad">Start of the sweep.</param>
    /// <param name="sweepMaxRad">End of the sweep.</param>
    /// <param name="sprayKgPerM2PerS">Spray received (kg/m²/s, 1 kg/m² = 1 mm).</param>
    public void Step(float dt, float rainRateMmPerH, in Vector3 airVelocityBodyMps, in Vector3 specificForceBodyMps2,
        ReadOnlySpan<float> bladeAnglesRad, float sweepMinRad, float sweepMaxRad, float sprayKgPerM2PerS)
    {
        if (!(dt > 0f) || !float.IsFinite(dt)) return;
        float rain = float.IsFinite(rainRateMmPerH) ? MathF.Max(0f, rainRateMmPerH) : 0f;
        float spray = float.IsFinite(sprayKgPerM2PerS) ? MathF.Max(0f, sprayKgPerM2PerS) : 0f;
        float speed = float.IsFinite(airVelocityBodyMps.X) ? MathF.Abs(airVelocityBodyMps.X) : 0f;
        float lo = MathF.Min(sweepMinRad, sweepMaxRad), hi = MathF.Max(sweepMinRad, sweepMaxRad);
        if (!float.IsFinite(lo) || !float.IsFinite(hi)) return;
        _lastMin = lo;
        _lastMax = hi;

        float received = (rain / 3600f * (1f + speed / RainSpeedScaleMps) + spray) * dt;   // mm
        float gain = received * _specs.CoveragePerMm;
        float dry = rain < NoRainMmPerHour && spray <= 0f ? MathF.Exp(-dt / MathF.Max(_specs.DryingSeconds, 1e-3f)) : 1f;

        // Rain and drying on every sector, then the wipe.
        for (int i = 0; i < _coverage.Length; i++)
        {
            _coverage[i] = Math.Clamp((_coverage[i] + gain) * dry, 0f, 1f);
            _film[i] = Math.Clamp((_film[i] + gain) * dry, 0f, 1f);
        }

        for (int i = 0; i < _sinceWipe.Length; i++) _sinceWipe[i] = MathF.Min(_sinceWipe[i] + dt, SinceWipeCapSeconds);

        float width = (hi - lo) / _sectors;
        for (int b = 0; b < _bladeCount; b++)
        {
            float angle = b < bladeAnglesRad.Length && float.IsFinite(bladeAnglesRad[b]) ? bladeAnglesRad[b] : _previousAngle[b];
            if (_hasPrevious && angle != _previousAngle[b] && width > 0f)
            {
                float from = MathF.Min(angle, _previousAngle[b]), to = MathF.Max(angle, _previousAngle[b]);
                int first = Math.Clamp((int)MathF.Floor((from - lo) / width), 0, _sectors - 1);
                int last = Math.Clamp((int)MathF.Floor((to - lo) / width), 0, _sectors - 1);
                if (to >= lo && from <= hi)
                {
                    for (int s = first; s <= last; s++)
                    {
                        int k = b * _sectors + s;
                        _load[b] += MathF.Max(0f, _coverage[k] - _specs.ResidualAfterWipe) * LoadPerCoverage;
                        _sinceWipe[k] = 0f;
                        _coverage[k] = MathF.Min(_coverage[k], _specs.ResidualAfterWipe);
                        _film[k] = MathF.Min(_film[k], FilmAfterWipe * _unswept);
                    }
                    _load[b] = MathF.Min(_load[b], 1f);
                }
            }

            // Reversal: the water the blade carried is dropped on the edge of the side it was heading to.
            float delta = angle - _previousAngle[b];
            if (delta == 0f)
            {
                _load[b] *= MathF.Exp(-dt / LoadDecaySeconds);
            }
            else
            {
                float sign = delta > 0f ? 1f : -1f;
                if (sign != _direction[b])
                {
                    int side = 2 * b + (_direction[b] > 0f ? 1 : 0);
                    _edge[side] = MathF.Min(1f, _edge[side] + _load[b]);
                    _load[b] = 0f;
                    _direction[b] = sign;
                }
            }
            _previousAngle[b] = angle;
            _angle[b] = angle;
        }
        _hasPrevious = true;

        // Glass outside the swept zone: rain, drying, and the air that blows the drops up.
        float unswept = (_unswept + gain) * dry;
        float blow = _specs.BlowOffSpeedMps;
        bool blowing = speed > blow;
        if (blowing) unswept -= BlowOffPerSecond * (speed / blow - 1f) * dt;
        _unswept = Math.Clamp(unswept, 0f, 1f);

        // Edges: slow drying, and the air blows the water off them above the blow-off speed.
        float edgeDecay = MathF.Exp(-dt / EdgeDecaySeconds);
        float edgeBlow = blowing ? EdgeBlowOffPerSecond * (speed / blow - 1f) * dt : 0f;
        for (int i = 0; i < _edge.Length; i++) _edge[i] = Math.Clamp(_edge[i] * edgeDecay - edgeBlow, 0f, 1f);

        // Drops: gravity and air shear in the glass frame, pinned under the threshold, then a lag toward the terminal speed.
        Vector3 force = specificForceBodyMps2;
        bool forceFinite = float.IsFinite(force.X) && float.IsFinite(force.Y) && float.IsFinite(force.Z);
        Vector3 load = forceFinite ? -force : new Vector3(0f, 0f, -GravityMps2);
        float loadLength = load.Length();
        if (loadLength > MaxApparentGravityMps2) load *= MaxApparentGravityMps2 / loadLength;
        Vector2 gravity = new(-load.Y, -load.X * _cosTheta + load.Z * _sinTheta);

        float ax = float.IsFinite(airVelocityBodyMps.X) ? airVelocityBodyMps.X : 0f;
        float ay = float.IsFinite(airVelocityBodyMps.Y) ? airVelocityBodyMps.Y : 0f;
        float az = float.IsFinite(airVelocityBodyMps.Z) ? airVelocityBodyMps.Z : 0f;
        Vector2 shear = new(-ay, -ax * _cosTheta + az * _sinTheta);
        Vector2 aero = shear * (_aeroGain * shear.Length());

        float pin = _specs.PinningMps2, mob = _specs.MobilitySeconds;
        float smallPin = pin / (SmallDropScale * SmallDropScale), smallMob = mob * SmallDropScale * SmallDropScale;
        Vector2 bigTarget = Terminal(gravity + aero, pin, mob);
        Vector2 smallTarget = Terminal(gravity + aero / SmallDropScale, smallPin, smallMob);

        float lag = 1f - MathF.Exp(-dt / DropLagSeconds);
        _dropVelocity += (bigTarget - _dropVelocity) * lag;
        _smallVelocity += (smallTarget - _smallVelocity) * lag;
        _dropOffset = new Vector2(Wrap(_dropOffset.X + _dropVelocity.X * dt), Wrap(_dropOffset.Y + _dropVelocity.Y * dt));
        _smallOffset = new Vector2(Wrap(_smallOffset.X + _smallVelocity.X * dt), Wrap(_smallOffset.Y + _smallVelocity.Y * dt));
        _renewPhase = Wrap(_renewPhase + dt * RenewBaseHz + RenewPerMmPerSecond * received);

        float dropSpeed = _dropVelocity.Length();
        if (dropSpeed > 1e-3f) _flow = _dropVelocity / dropSpeed;

        // Refill of the glass outside the swept zone by the flow of the drops; the film is left alone.
        float fill = dropSpeed * _unswept * dt / FillSeconds;
        for (int k = 0; k < _coverage.Length; k++)
            _coverage[k] += MathF.Min(MathF.Max(0f, _unswept - _coverage[k]), fill);

        Drops?.Step(dt, rainRateMmPerH, airVelocityBodyMps, specificForceBodyMps2, bladeAnglesRad, sprayKgPerM2PerS);
    }

    /// <summary>Terminal velocity of a drop: zero while the drive stays under the pinning, then linear in the excess, capped.</summary>
    private Vector2 Terminal(Vector2 drive, float pinning, float mobility)
    {
        float magnitude = drive.Length();
        if (magnitude <= pinning) return Vector2.Zero;
        return drive * (MathF.Min((magnitude - pinning) * mobility, _specs.MaxDropSpeedMps) / magnitude);
    }

    private static float Wrap(float x) => x - WrapPeriod * MathF.Floor(x / WrapPeriod);

    /// <summary>Coverage of each sector of a blade, 0 to 1.</summary>
    public ReadOnlySpan<float> Coverage(int blade) => _coverage.AsSpan(blade * _sectors, _sectors);

    /// <summary>Coverage of the glass outside the swept zone.</summary>
    public float UnsweptCoverage => _unswept;

    /// <summary>Wetness of the glass under a blade: 0 dry, 1 wet.</summary>
    public float WetnessUnderBlade(int blade)
    {
        if ((uint)blade >= (uint)_bladeCount) return 0f;
        float range = _lastMax - _lastMin;
        int s = range > 0f ? Math.Clamp((int)((_angle[blade] - _lastMin) / range * _sectors), 0, _sectors - 1) : 0;
        int k = blade * _sectors + s;
        return MathF.Max(_film[k], _coverage[k]);
    }

    /// <summary>Direction the drops run, in the glass frame (X right, Y up): down at low speed, up above the blow-off speed.</summary>
    public Vector2 FlowDirectionGlass => _flow;

    /// <summary>Velocity of the large drops in the glass frame (m/s, X right, Y up).</summary>
    public Vector2 DropVelocityGlass => _dropVelocity;

    /// <summary>Velocity of the small drops in the glass frame (m/s, X right, Y up).</summary>
    public Vector2 SmallDropVelocityGlass => _smallVelocity;

    /// <summary>Displacement of the large drops in the glass frame (m, wrapped every 1000 m).</summary>
    public Vector2 DropOffsetGlass => _dropOffset;

    /// <summary>Displacement of the small drops in the glass frame (m, wrapped every 1000 m).</summary>
    public Vector2 SmallDropOffsetGlass => _smallOffset;

    /// <summary>Phase of the renewal of the drops (cycles, wrapped every 1000).</summary>
    public float RenewPhase => _renewPhase;

    /// <summary>Time since the last wipe of each sector of a blade (s, capped at 10).</summary>
    public ReadOnlySpan<float> SinceWipe(int blade) => _sinceWipe.AsSpan(blade * _sectors, _sectors);

    /// <summary>Water carried by a blade, 0 to 1.</summary>
    public float BladeLoad(int blade) => (uint)blade < (uint)_bladeCount ? _load[blade] : 0f;

    /// <summary>Direction of a blade: +1 when its angle grows, −1 when it falls, 0 outside the blades.</summary>
    public float BladeDirection(int blade) => (uint)blade < (uint)_bladeCount ? _direction[blade] : 0f;

    /// <summary>Water dropped by a blade outside its sweep, on the sweepMax side (<paramref name="maxSide"/>) or the sweepMin side, 0 to 1.</summary>
    public float EdgeWater(int blade, bool maxSide) => (uint)blade < (uint)_bladeCount ? _edge[2 * blade + (maxSide ? 1 : 0)] : 0f;
}
