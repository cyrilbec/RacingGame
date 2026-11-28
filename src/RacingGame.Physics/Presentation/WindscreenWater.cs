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

    private readonly WindscreenWaterSpecs _specs;
    private readonly int _bladeCount, _sectors;
    private readonly float[] _coverage, _film, _previousAngle;
    private bool _hasPrevious;
    private float _lastMin, _lastMax;
    private float _unswept;
    private Vector2 _flow = new(0f, -1f);
    private readonly float[] _angle;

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
    }

    public void Reset()
    {
        Array.Clear(_coverage);
        Array.Clear(_film);
        _hasPrevious = false;
        _unswept = 0f;
        _flow = new Vector2(0f, -1f);
    }

    /// <param name="dt">Step (s).</param>
    /// <param name="rainRateMmPerH">Rain rate (mm/h).</param>
    /// <param name="airVelocityBodyMps">Air velocity relative to the vehicle, body frame (X forward).</param>
    /// <param name="bladeAnglesRad">Displayed angle of each blade.</param>
    /// <param name="sweepMinRad">Start of the sweep.</param>
    /// <param name="sweepMaxRad">End of the sweep.</param>
    /// <param name="sprayKgPerM2PerS">Spray received (kg/m²/s, 1 kg/m² = 1 mm).</param>
    public void Step(float dt, float rainRateMmPerH, in Vector3 airVelocityBodyMps,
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
                        _coverage[k] = MathF.Min(_coverage[k], _specs.ResidualAfterWipe);
                        _film[k] = MathF.Min(_film[k], FilmAfterWipe * _unswept);
                    }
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
        _flow = new Vector2(0f, blowing ? 1f : -1f);
    }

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
}
