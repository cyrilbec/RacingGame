using System.Text.Json;
using RacingGame.Physics.Presentation;
using RacingGame.Session;

namespace RacingGame.Audio;

/// <summary>
/// Sound of the wipers (the optional <c>audio.wipers</c> section of <c>vehicle.json</c>). Only the timbre is declared here:
/// the physical values (preload, radius, friction coefficients, torque) belong to <c>visual.wipers</c>. A vehicle without the
/// section has the layer disabled.
/// </summary>
public sealed record WiperAudioSpec(
    float FrictionGain, float FrictionBandHz, float FrictionBandQ, float SqueakGain, float ReferenceNewtons, float ReferenceSpeedMps,
    float MotorGain, int MotorTeeth, float HumGainPerAmp, float MotorLowPassHz, float ClackLevel,
    float ExteriorGain, float LimiterCeiling, float LatencyMilliseconds, float FadeSeconds)
{
    public const float DefaultLimiterCeiling = .5f;
    public const float DefaultLatencyMilliseconds = 6f;
    public const float DefaultFadeSeconds = .15f;
    public const int MaxTeeth = 40;

    /// <summary>Reads the section; absent or <c>enabled: false</c> gives null; unknown fields and out-of-range values throw <see cref="InvalidDataException"/>.</summary>
    public static WiperAudioSpec? Parse(JsonElement section)
    {
        if (section.ValueKind != JsonValueKind.Object) throw new InvalidDataException("audio.wipers must be an object.");
        CheckKeys(section, "audio.wipers", "enabled", "friction", "motor", "exteriorGain", "limiterCeiling", "latencyMs", "fadeSeconds");
        if (section.TryGetProperty("enabled", out JsonElement enabled) && enabled.ValueKind == JsonValueKind.False) return null;
        JsonElement friction = Child(section, "friction"), motor = Child(section, "motor");
        CheckKeys(friction, "audio.wipers.friction", "gain", "bandHz", "bandQ", "squeakGain", "referenceNewtons", "referenceSpeedMps");
        CheckKeys(motor, "audio.wipers.motor", "gain", "teeth", "humGainPerAmp", "lowPassHz", "clackLevel");
        WiperAudioSpec spec = new(
            Read(friction, "gain", .5f), Read(friction, "bandHz", 2000f), Read(friction, "bandQ", 1.5f), Read(friction, "squeakGain", .25f),
            Read(friction, "referenceNewtons", 10f), Read(friction, "referenceSpeedMps", .4f),
            Read(motor, "gain", .35f), (int)Read(motor, "teeth", 9f), Read(motor, "humGainPerAmp", .012f), Read(motor, "lowPassHz", 900f),
            Read(motor, "clackLevel", .8f),
            Read(section, "exteriorGain", 0f), Read(section, "limiterCeiling", DefaultLimiterCeiling),
            Read(section, "latencyMs", DefaultLatencyMilliseconds), Read(section, "fadeSeconds", DefaultFadeSeconds));
        spec.Validate();
        return spec;
    }

    /// <summary>Throws <see cref="InvalidDataException"/> when a value is outside its documented range.</summary>
    public void Validate()
    {
        bool ok = In(FrictionGain, 0f, 4f) && In(FrictionBandHz, 200f, 8000f) && In(FrictionBandQ, .3f, 10f) && In(SqueakGain, 0f, 4f) &&
            In(ReferenceNewtons, 1f, 50f) && In(ReferenceSpeedMps, .05f, 3f) && In(MotorGain, 0f, 4f) && MotorTeeth is >= 1 and <= MaxTeeth &&
            In(HumGainPerAmp, 0f, .2f) && In(MotorLowPassHz, 100f, 4000f) && In(ClackLevel, 0f, 4f) && In(ExteriorGain, 0f, 4f) &&
            In(LimiterCeiling, .1f, 1.5f) && In(LatencyMilliseconds, 1f, 50f) && In(FadeSeconds, .01f, 2f);
        if (!ok) throw new InvalidDataException("audio.wipers values are outside their valid ranges (friction: gain 0-4, bandHz 200-8000, bandQ 0.3-10, " +
            "squeakGain 0-4, referenceNewtons 1-50, referenceSpeedMps 0.05-3; motor: gain 0-4, teeth 1-40, humGainPerAmp 0-0.2, lowPassHz 100-4000, " +
            "clackLevel 0-4; exteriorGain 0-4, limiterCeiling 0.1-1.5, latencyMs 1-50, fadeSeconds 0.01-2).");
    }

    private static bool In(float value, float min, float max) => float.IsFinite(value) && value >= min && value <= max;

    private static JsonElement Child(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out JsonElement child)) return JsonDocument.Parse("{}").RootElement;
        if (child.ValueKind != JsonValueKind.Object) throw new InvalidDataException($"audio.wipers.{name} must be an object.");
        return child;
    }

    private static void CheckKeys(JsonElement element, string path, params string[] allowed)
    {
        foreach (JsonProperty property in element.EnumerateObject())
            if (!allowed.Contains(property.Name))
                throw new InvalidDataException($"{path}.{property.Name} is not a known field.");
    }

    private static float Read(JsonElement e, string name, float fallback)
    {
        if (!e.TryGetProperty(name, out JsonElement v)) return fallback;
        if (v.ValueKind != JsonValueKind.Number) throw new InvalidDataException($"audio.wipers: {name} must be a number.");
        return v.GetSingle();
    }
}

/// <summary>
/// Turns the physics-rate wiper samples (motor block, one block per blade) into a stereo signal at the audio output rate.
/// Pure managed code, no FMOD, no locks, no allocation after construction: <see cref="BeginBlock"/> then
/// <see cref="NextSample"/> per output frame (or <see cref="Render"/>), always from one render thread. <see cref="Attach"/>,
/// <see cref="SetViewGain"/>, <see cref="SetSourceSpatial"/> and <see cref="Reset"/> may be called from any other thread.
/// </summary>
/// <remarks>
/// Chain: queue → linear resampler (physics rate to output rate, backlog controller, latency buffer) → timbre generated at the
/// output rate: friction noise of each blade through a band-pass (amplitude = normal force × f(sliding speed)) plus a
/// squeak that follows the stick-slip intensity; motor = gear-mesh whine at rotor speed × teeth, hum that follows the current,
/// clacks on the events; low-pass on the motor → pan and distance per source (index 0 the motor, 1 to 4 the blades) → soft
/// limiter → view gain with fade. Noise generators have a fixed seed, reset with <see cref="Reset"/>: the rendering is deterministic.
/// </remarks>
public sealed class WiperAudioSynth
{
    public const int MaxSources = 1 + WiperSpecs.MaxBlades;
    private const double MaxRateAdjust = .02;
    private const double CatchUpSeconds = .12;
    private const double GateSeconds = .008; // gate time constant when the queue runs dry

    private readonly WiperAudioSpec _spec;
    private readonly int _outputRate;
    private WiperAudioQueue? _queue;
    private long _requestedAttempt, _attempt;
    private int _viewGainBits;
    private bool _playing;
    private double _baseStep, _frac, _ratio = 1d, _ratioTarget = 1d;
    private int _blockFrames = 512;
    private float _gate, _view, _viewStep;
    private readonly double _gateRise, _gateFall;
    private long _underruns, _discarded;

    // Linear interpolation between two physics samples.
    private WiperAudioSample _from, _to;

    // Generators and filters.
    private uint _seedState;
    private readonly uint[] _noise = new uint[WiperSpecs.MaxBlades + 2];
    private readonly double[] _bandZ1 = new double[WiperSpecs.MaxBlades], _bandZ2 = new double[WiperSpecs.MaxBlades];
    private readonly double _bandB0, _bandA1, _bandA2;
    private readonly double[] _squeakPhase = new double[WiperSpecs.MaxBlades];
    private readonly float[] _squeakDrift = new float[WiperSpecs.MaxBlades];
    private double _whinePhase, _humPhase, _thudPhase;
    private float _impulse, _impulseHz = 1000f;
    private readonly double _impulseDecay;
    private double _clackZ1, _clackZ2;
    private readonly double _clackB0, _clackA1, _clackA2;
    private double _lpB0, _lpB1, _lpB2, _lpA1, _lpA2;
    private double _lpx1, _lpx2, _lpy1, _lpy2;
    private double _smoothRpm, _smoothAmps;
    private readonly float[] _smoothForce = new float[WiperSpecs.MaxBlades], _smoothSpeed = new float[WiperSpecs.MaxBlades], _smoothStick = new float[WiperSpecs.MaxBlades];
    private readonly double _smoothAlpha;
    private readonly int[] _spatialPanBits = new int[MaxSources], _spatialGainBits = new int[MaxSources];

    public WiperAudioSynth(WiperAudioSpec spec, int outputRateHz)
    {
        ArgumentNullException.ThrowIfNull(spec);
        spec.Validate();
        if (outputRateHz is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(outputRateHz));
        _spec = spec;
        _outputRate = outputRateHz;
        _viewStep = 1f / (spec.FadeSeconds * outputRateHz);
        _gateRise = 1d - Math.Exp(-1d / (.008d * outputRateHz));
        _gateFall = 1d - Math.Exp(-1d / (GateSeconds * outputRateHz));
        _baseStep = SimulationRate.ReferenceFrequencyHz / (double)outputRateHz;
        _smoothAlpha = 1d - Math.Exp(-1d / (.004d * outputRateHz));
        // Band-pass of the friction noise (unity peak gain).
        double w0 = 2d * Math.PI * Math.Min(spec.FrictionBandHz, .45d * outputRateHz) / outputRateHz;
        double alpha = Math.Sin(w0) / (2d * spec.FrictionBandQ), a0 = 1d + alpha;
        _bandB0 = alpha / a0; _bandA1 = -2d * Math.Cos(w0) / a0; _bandA2 = (1d - alpha) / a0;
        // Resonance of the clacks.
        double wc = 2d * Math.PI * 1100d / outputRateHz;
        double alphaC = Math.Sin(wc) / (2d * 5d), c0 = 1d + alphaC;
        _clackB0 = alphaC / c0; _clackA1 = -2d * Math.Cos(wc) / c0; _clackA2 = (1d - alphaC) / c0;
        _impulseDecay = Math.Exp(-1d / (.018d * outputRateHz));
        // Second-order Butterworth low-pass on the motor.
        double wl = 2d * Math.PI * Math.Min(spec.MotorLowPassHz, .45d * outputRateHz) / outputRateHz;
        double cos = Math.Cos(wl), alphaL = Math.Sin(wl) / (2d * Math.Sqrt(.5d)), l0 = 1d + alphaL;
        _lpB0 = (1d - cos) / 2d / l0; _lpB1 = (1d - cos) / l0; _lpB2 = _lpB0;
        _lpA1 = -2d * cos / l0; _lpA2 = (1d - alphaL) / l0;
        for (int i = 0; i < MaxSources; i++)
        {
            _spatialGainBits[i] = BitConverter.SingleToInt32Bits(1f);
            _spatialPanBits[i] = BitConverter.SingleToInt32Bits(0f);
        }
        SeedGenerators();
    }

    public WiperAudioSpec Spec => _spec;
    public long Underruns => Interlocked.Read(ref _underruns);
    public long DiscardedSamples => Interlocked.Read(ref _discarded);
    public bool IsPlaying => _playing;
    public float CurrentViewGain => _view;

    /// <summary>Connects the physics queue; the resampler adopts its rate.</summary>
    public void Attach(WiperAudioQueue? queue) => Volatile.Write(ref _queue, queue);

    /// <summary>Interior mix in [0, 1] (1 in the interior view); the output level is <c>exteriorGain + (1 - exteriorGain) × mix</c>.</summary>
    public void SetViewGain(float gain01) =>
        Volatile.Write(ref _viewGainBits, BitConverter.SingleToInt32Bits(float.IsFinite(gain01) ? Math.Clamp(gain01, 0f, 1f) : 0f));

    /// <summary>
    /// Pan in [-1, 1] and distance gain of one source (0 the motor, 1 to 4 the blades) as heard from the listener. The distance
    /// gain applies in proportion to the exterior mix; the interior view hears every source at unit gain.
    /// </summary>
    public void SetSourceSpatial(int source, float pan, float gain)
    {
        if ((uint)source >= MaxSources) return;
        Volatile.Write(ref _spatialPanBits[source], BitConverter.SingleToInt32Bits(float.IsFinite(pan) ? Math.Clamp(pan, -1f, 1f) : 0f));
        Volatile.Write(ref _spatialGainBits[source], BitConverter.SingleToInt32Bits(float.IsFinite(gain) ? Math.Clamp(gain, 0f, 4f) : 0f));
    }

    /// <summary>Requests a restart for a new attempt: states and generators are reset, older samples are ignored.</summary>
    public void Reset(long attempt) => Interlocked.Exchange(ref _requestedAttempt, attempt);

    public void BeginBlock(int frames)
    {
        if (frames > 0) _blockFrames = frames;
        long requested = Interlocked.Read(ref _requestedAttempt);
        if (requested != _attempt)
        {
            _attempt = requested;
            ClearState();
        }
        WiperAudioQueue? queue = Volatile.Read(ref _queue);
        if (queue is null) { _playing = false; return; }
        _baseStep = queue.RateHz / (double)_outputRate;
        DiscardStale(queue);
        double rate = queue.RateHz;
        int target = Math.Max(4, (int)Math.Ceiling((_spec.LatencyMilliseconds * .001 + _blockFrames / (double)_outputRate) * rate));
        int backlog = queue.Count;
        if (!_playing)
        {
            if (backlog < target) return;
            Start(queue);
            backlog = queue.Count;
        }
        int excess = backlog - target - (int)(CatchUpSeconds * rate);
        if (excess > 0) { Skip(queue, excess); backlog -= excess; }
        double error = (backlog - target) / (double)target;
        _ratioTarget = 1d + Math.Clamp(error * .25d, -MaxRateAdjust, MaxRateAdjust);
    }

    public void Render(Span<float> left, Span<float> right)
    {
        BeginBlock(left.Length);
        int n = Math.Min(left.Length, right.Length);
        for (int i = 0; i < n; i++) NextSample(out left[i], out right[i]);
    }

    public void NextSample(out float left, out float right)
    {
        float viewTarget = BitConverter.Int32BitsToSingle(Volatile.Read(ref _viewGainBits));
        if (_view < viewTarget) _view = Math.Min(viewTarget, _view + _viewStep);
        else if (_view > viewTarget) _view = Math.Max(viewTarget, _view - _viewStep);

        if (_playing)
        {
            _ratio += (_ratioTarget - _ratio) * .002d;
            _frac += _baseStep * _ratio;
            WiperAudioQueue? queue = Volatile.Read(ref _queue);
            while (_frac >= 1d)
            {
                _frac -= 1d;
                if (queue is null || !TryPull(queue, out WiperAudioSample next))
                {
                    Interlocked.Increment(ref _underruns);
                    _playing = false;
                    _frac = 0d;
                    break;
                }
                _from = _to;
                _to = Sanitize(in next);
                Trigger(next.Events);
            }
        }
        double gateTarget = _playing ? 1d : 0d;
        _gate += (float)((gateTarget - _gate) * (gateTarget > _gate ? _gateRise : _gateFall));
        if (_gate < 1e-6f && !_playing) _gate = 0f;

        float l = 0f, r = 0f;
        if (_gate > 0f)
        {
            float t = (float)_frac;
            float exterior = 1f - _view;
            // The values change slowly against the output rate: a short one-pole smoother hides the physics-rate steps.
            float rpm = Smooth(ref _smoothRpm, Lerp(_from.RotorRpm, _to.RotorRpm, t));
            float amps = Smooth(ref _smoothAmps, Lerp(_from.CurrentAmps, _to.CurrentAmps, t));
            float motor = Motor(rpm, amps);
            Place(0, motor, exterior, ref l, ref r);
            int blades = Math.Min(_to.BladeCount, WiperSpecs.MaxBlades);
            for (int b = 0; b < WiperSpecs.MaxBlades; b++)
            {
                WiperAudioBlade a = _from.Get(b), c = _to.Get(b);
                float force = SmoothBlade(_smoothForce, b, Lerp(a.NormalForceNewtons, c.NormalForceNewtons, t));
                float speed = SmoothBlade(_smoothSpeed, b, Lerp(a.SlipSpeedMps, c.SlipSpeedMps, t));
                float stick = SmoothBlade(_smoothStick, b, Lerp(a.StickSlip01, c.StickSlip01, t));
                float friction = b < blades ? Friction(b, force, speed, stick) : 0f;
                if (b < blades) Place(1 + b, friction, exterior, ref l, ref r);
            }
        }
        else Decay();
        if (_gate > 0f)
        {
            float level = _spec.ExteriorGain + (1f - _spec.ExteriorGain) * _view;
            float scale = _gate * level;
            l = Limit(l * scale); r = Limit(r * scale);
        }
        left = l; right = r;
    }

    // The values come from the physics and are finite; a defect there must not poison the filters.
    private static WiperAudioSample Sanitize(in WiperAudioSample s) => s with
    {
        BladeCount = Math.Clamp(s.BladeCount, 0, WiperSpecs.MaxBlades),
        RotorRpm = Bound(s.RotorRpm, 20000f), CurrentAmps = Bound(s.CurrentAmps, 200f),
        Blade0 = Bound(s.Blade0), Blade1 = Bound(s.Blade1), Blade2 = Bound(s.Blade2), Blade3 = Bound(s.Blade3)
    };

    private static WiperAudioBlade Bound(WiperAudioBlade b) => new(Bound(b.SlipSpeedMps, 50f), Bound(b.NormalForceNewtons, 200f), Bound(b.StickSlip01, 1f));

    private static float Bound(float value, float max) => float.IsFinite(value) ? Math.Clamp(value, 0f, max) : 0f;

    private float Smooth(ref double state, float target)
    {
        state += (target - state) * _smoothAlpha;
        return (float)state;
    }

    private float SmoothBlade(float[] state, int index, float target)
    {
        state[index] += (target - state[index]) * (float)_smoothAlpha;
        return state[index];
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private void Place(int source, float signal, float exterior, ref float l, ref float r)
    {
        float pan = BitConverter.Int32BitsToSingle(Volatile.Read(ref _spatialPanBits[source]));
        float spatialGain = BitConverter.Int32BitsToSingle(Volatile.Read(ref _spatialGainBits[source]));
        float gain = signal * (1f + (spatialGain - 1f) * exterior);
        float angle = (pan + 1f) * (MathF.PI * .25f);
        l += gain * MathF.Cos(angle) * 1.41421356f;
        r += gain * MathF.Sin(angle) * 1.41421356f;
    }

    private float Friction(int blade, float force, float speed, float stick)
    {
        float normal = Math.Clamp(force / _spec.ReferenceNewtons, 0f, 2f);
        if (normal <= 0f || speed <= 0f && stick <= 0f) { Filter(blade, 0f); return 0f; }
        float f = 1f - MathF.Exp(-speed / _spec.ReferenceSpeedMps);
        float chatter = 1f + 2f * stick;
        float noise = Filter(blade, White(blade));
        float amplitude = _spec.FrictionGain * normal * f * chatter;
        // Squeak of the stick-slip: a tone that wanders around 1.8 kHz while the blade sticks and slips.
        _squeakDrift[blade] += (White(blade) * 600f - _squeakDrift[blade]) * .0008f;
        _squeakPhase[blade] += (1800f + _squeakDrift[blade] * 3f) / _outputRate;
        _squeakPhase[blade] -= Math.Floor(_squeakPhase[blade]);
        float squeak = stick * stick * normal * _spec.SqueakGain * MathF.Sin(MathF.Tau * (float)_squeakPhase[blade]);
        return amplitude * noise + squeak;
    }

    private float Filter(int blade, float input)
    {
        double y = _bandB0 * input + _bandZ1[blade];
        _bandZ1[blade] = -_bandA1 * y + _bandZ2[blade];
        _bandZ2[blade] = -_bandB0 * input - _bandA2 * y;
        return (float)y * 2.5f;
    }

    private float Motor(float rpm, float amps)
    {
        float rotorHz = MathF.Max(0f, rpm) / 60f;
        float speed = Math.Clamp(rpm / 3000f, 0f, 1.5f);
        float sum = 0f;
        if (rotorHz > 1f)
        {
            double mesh = rotorHz * _spec.MotorTeeth / _outputRate;
            _whinePhase += mesh; _whinePhase -= Math.Floor(_whinePhase);
            _humPhase += rotorHz * 3d / _outputRate; _humPhase -= Math.Floor(_humPhase);
            float whine = MathF.Sin(MathF.Tau * (float)_whinePhase) + .5f * MathF.Sin(2f * MathF.Tau * (float)_whinePhase) +
                .25f * MathF.Sin(3f * MathF.Tau * (float)_whinePhase);
            float hum = MathF.Sin(MathF.Tau * (float)_humPhase) + .6f * White(WiperSpecs.MaxBlades);
            sum = _spec.MotorGain * speed * whine * .35f + _spec.HumGainPerAmp * amps * hum;
        }
        // Clacks: a burst of noise through a resonance and a low thud, from the physics events.
        if (_impulse > 1e-4f)
        {
            _thudPhase += _impulseHz / _outputRate; _thudPhase -= Math.Floor(_thudPhase);
            double burst = _clackB0 * White(WiperSpecs.MaxBlades + 1) * 6f + _clackZ1;
            _clackZ1 = -_clackA1 * burst + _clackZ2;
            _clackZ2 = -_clackB0 * White(WiperSpecs.MaxBlades + 1) * 6f - _clackA2 * burst;
            sum += _impulse * ((float)burst + .6f * MathF.Sin(MathF.Tau * (float)_thudPhase));
            _impulse *= (float)_impulseDecay;
        }
        double y = _lpB0 * sum + _lpB1 * _lpx1 + _lpB2 * _lpx2 - _lpA1 * _lpy1 - _lpA2 * _lpy2;
        _lpx2 = _lpx1; _lpx1 = sum; _lpy2 = _lpy1; _lpy1 = y;
        return (float)y;
    }

    private void Trigger(WiperEvents events)
    {
        if (events == WiperEvents.None) return;
        float level = 0f;
        if ((events & WiperEvents.Park) != 0) { level = _spec.ClackLevel; _impulseHz = 160f; }
        else if ((events & WiperEvents.Start) != 0) { level = _spec.ClackLevel * .35f; _impulseHz = 110f; }
        else if ((events & WiperEvents.Reversal) != 0) { level = _spec.ClackLevel * .12f; _impulseHz = 220f; }
        _impulse = MathF.Max(_impulse, level);
    }

    private void Decay()
    {
        for (int b = 0; b < WiperSpecs.MaxBlades; b++)
        {
            double y = _bandZ1[b];
            _bandZ1[b] = -_bandA1 * y + _bandZ2[b];
            _bandZ2[b] = -_bandA2 * y;
        }
        _impulse = 0f;
        _clackZ1 = _clackZ2 = 0d;
        _lpx1 = _lpx2 = _lpy1 = _lpy2 = 0d;
    }

    private float Limit(float x) { float c = _spec.LimiterCeiling; return c * MathF.Tanh(x / c); }

    // xorshift32, one stream per consumer; fixed seeds so that a reset renders the same signal.
    private float White(int stream)
    {
        uint x = _noise[stream];
        x ^= x << 13; x ^= x >> 17; x ^= x << 5;
        _noise[stream] = x;
        return (x >> 8) / (float)(1 << 23) - 1f;
    }

    private void SeedGenerators()
    {
        _seedState = 0x2545F491u;
        for (int i = 0; i < _noise.Length; i++) _noise[i] = 0x9E3779B9u * (uint)(i + 1) ^ _seedState;
    }

    private bool TryPull(WiperAudioQueue queue, out WiperAudioSample sample)
    {
        while (queue.TryRead(out sample))
        {
            if (sample.Attempt == _attempt) return true;
            Interlocked.Increment(ref _discarded);
        }
        return false;
    }

    private void DiscardStale(WiperAudioQueue queue)
    {
        while (queue.TryPeek(out WiperAudioSample head) && head.Attempt != _attempt)
        {
            queue.TryRead(out _);
            Interlocked.Increment(ref _discarded);
        }
    }

    private void Skip(WiperAudioQueue queue, int count)
    {
        for (int i = 0; i < count && queue.TryRead(out _); i++) Interlocked.Increment(ref _discarded);
    }

    private void Start(WiperAudioQueue queue)
    {
        if (!TryPull(queue, out WiperAudioSample first)) return;
        _from = _to = Sanitize(in first);
        if (TryPull(queue, out WiperAudioSample second)) _to = Sanitize(in second);
        Trigger(first.Events | _to.Events);
        _frac = 0d;
        _ratio = _ratioTarget = 1d;
        _playing = true;
    }

    private void ClearState()
    {
        Array.Clear(_bandZ1); Array.Clear(_bandZ2); Array.Clear(_squeakPhase); Array.Clear(_squeakDrift);
        Array.Clear(_smoothForce); Array.Clear(_smoothSpeed); Array.Clear(_smoothStick);
        _whinePhase = _humPhase = _thudPhase = 0d;
        _impulse = 0f; _clackZ1 = _clackZ2 = 0d;
        _lpx1 = _lpx2 = _lpy1 = _lpy2 = 0d;
        _smoothRpm = _smoothAmps = 0d;
        _from = _to = default;
        _playing = false; _frac = 0d; _gate = 0f; _view = 0f; _ratio = _ratioTarget = 1d;
        SeedGenerators();
    }
}
