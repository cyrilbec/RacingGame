using System.Text.Json;
using RacingGame.Session;

namespace RacingGame.Audio;

/// <summary>One cabin resonance: a unity-peak band-pass at <see cref="FrequencyHz"/> with quality <see cref="Q"/>, weighted by <see cref="Level"/>.</summary>
public readonly record struct CabinResonance(float FrequencyHz, float Q, float Level);

/// <summary>
/// Per-vehicle cabin vibration settings (the optional <c>audio.cabinVibration</c> section of <c>vehicle.json</c>).
/// A vehicle without the section has the feature disabled.
/// </summary>
public sealed record CabinVibrationSpec(float GainPerNewton, float HighPassHz, IReadOnlyList<CabinResonance> Resonances,
    float StereoWidth01, float LatencyMilliseconds, float FadeSeconds, float LowPassHz = 0f, float ExteriorGain = 0f, float LimiterCeiling = CabinVibrationSynth.DefaultLimiterCeiling)
{
    public const int MaxResonances = 3;
    public const float DefaultGainPerNewton = 1.2e-4f;
    public const float DefaultLatencyMilliseconds = 6f;
    public const float DefaultFadeSeconds = .15f;

    public static IReadOnlyList<CabinResonance> DefaultResonances { get; } =
        [new(45f, 2.5f, 1f), new(110f, 3f, .8f), new(260f, 4f, .45f)];

    /// <summary>Reads the section; absent or <c>enabled: false</c> gives null, out-of-range values throw <see cref="InvalidDataException"/>.</summary>
    public static CabinVibrationSpec? Parse(JsonElement section)
    {
        if (section.ValueKind != JsonValueKind.Object) throw new InvalidDataException("audio.cabinVibration must be an object.");
        if (section.TryGetProperty("enabled", out JsonElement enabled) && enabled.ValueKind == JsonValueKind.False) return null;
        float gain = Read(section, "gainPerNewton", DefaultGainPerNewton);
        float highPass = Read(section, "highPassHz", CabinVibrationFilter.DefaultHighPassHz);
        float width = Read(section, "stereoWidth", .6f);
        float latency = Read(section, "latencyMs", DefaultLatencyMilliseconds);
        float fade = Read(section, "fadeSeconds", DefaultFadeSeconds);
        float lowPass = Read(section, "lowPassHz", 0f);
        float exterior = Read(section, "exteriorGain", 0f);
        float ceiling = Read(section, "limiterCeiling", CabinVibrationSynth.DefaultLimiterCeiling);
        List<CabinResonance> resonances = [];
        if (section.TryGetProperty("resonances", out JsonElement list))
        {
            if (list.ValueKind != JsonValueKind.Array) throw new InvalidDataException("audio.cabinVibration.resonances must be an array.");
            foreach (JsonElement r in list.EnumerateArray())
                resonances.Add(new(Read(r, "hz", -1f), Read(r, "q", -1f), Read(r, "level", -1f)));
        }
        else resonances.AddRange(DefaultResonances);
        CabinVibrationSpec spec = new(gain, highPass, resonances, width, latency, fade, lowPass, exterior, ceiling);
        spec.Validate();
        return spec;
    }

    /// <summary>Throws <see cref="InvalidDataException"/> when a value is outside its documented range.</summary>
    public void Validate()
    {
        bool ok = Finite(GainPerNewton, 0f, 1e-3f) && Finite(HighPassHz, 2f, 100f) && Finite(StereoWidth01, 0f, 1f) &&
            Finite(LatencyMilliseconds, 1f, 50f) && Finite(FadeSeconds, .01f, 2f) && (LowPassHz == 0f || Finite(LowPassHz, 40f, 1000f)) && Finite(ExteriorGain, 0f, 4f) && Finite(LimiterCeiling, .1f, 1.5f) &&
            Resonances is { Count: >= 1 and <= MaxResonances };
        if (ok)
            foreach (CabinResonance r in Resonances)
                ok &= Finite(r.FrequencyHz, 10f, 400f) && Finite(r.Q, .5f, 30f) && Finite(r.Level, 0f, 4f);
        if (!ok) throw new InvalidDataException("audio.cabinVibration values are outside their valid ranges " +
            "(gainPerNewton 0-0.001, highPassHz 2-100, 1-3 resonances hz 10-400 / q 0.5-30 / level 0-4, stereoWidth 0-1, latencyMs 1-50, fadeSeconds 0.01-2, lowPassHz 0 or 40-1000, exteriorGain 0-4, limiterCeiling 0.1-1.5).");
    }

    private static bool Finite(float value, float min, float max) => float.IsFinite(value) && value >= min && value <= max;
    private static float Read(JsonElement e, string name, float fallback) =>
        e.TryGetProperty(name, out JsonElement v) ? v.GetSingle() : fallback;
}

/// <summary>
/// Turns the physics-rate wheel vibration samples into a stereo cabin signal at the audio output rate. Pure managed
/// code, no FMOD, no locks, no allocations after construction: <see cref="BeginBlock"/> then <see cref="NextSample"/>
/// per output frame (or <see cref="Render"/>), always from one render thread. <see cref="Attach"/>,
/// <see cref="SetViewGain"/> and <see cref="Reset"/> may be called from any other thread.
/// </summary>
/// <remarks>
/// Chain: queue → Catmull-Rom resampler (physics rate to output rate, with a backlog controller) → newtons to amplitude
/// → per wheel band-pass resonances → stereo pan by wheel side → soft limiter → view gain with fade.
/// </remarks>
public sealed class CabinVibrationSynth
{
    /// <summary>Ceiling of the soft limiter on this layer (tanh), in the PCM units of the mix.</summary>
    public const float DefaultLimiterCeiling = .6f;
    private const int Wheels = 4;
    private const double MaxRateAdjust = .02;      // +-2 % playback-rate trim to absorb jitter
    private const double CatchUpSeconds = .12;     // backlog beyond target + this is dropped, not played
    private const double HoldReleaseSeconds = .008; // gate time constant when the queue runs dry

    private readonly CabinVibrationSpec _spec;
    private readonly int _outputRate;
    private readonly int _resonances;
    private readonly double[] _b0, _a1, _a2, _level, _z1, _z2;
    private readonly float[] _panLeft = new float[Wheels], _panRight = new float[Wheels];
    private readonly float[] _history = new float[Wheels * 4];
    private CabinVibrationQueue? _queue;
    private long _requestedAttempt, _attempt;
    private int _viewGainBits;
    private int _boostBits = BitConverter.SingleToInt32Bits(1f);
    private bool _playing;
    private double _baseStep, _step, _frac, _ratio = 1d, _ratioTarget = 1d;
    private int _targetBacklog = 4, _blockFrames = 512;
    private float _gate, _view, _viewStep;
    private double _gateRise, _gateFall;
    private long _underruns, _discarded;
    private readonly double _lpB0, _lpB1, _lpB2, _lpA1, _lpA2;
    private readonly bool _lowPass;
    private double _lpLx1, _lpLx2, _lpLy1, _lpLy2, _lpRx1, _lpRx2, _lpRy1, _lpRy2;
    private readonly int[] _spatialPanBits = new int[Wheels], _spatialGainBits = new int[Wheels];
    private readonly float[] _sidePan = new float[Wheels];

    public CabinVibrationSynth(CabinVibrationSpec spec, int outputRateHz)
    {
        ArgumentNullException.ThrowIfNull(spec);
        spec.Validate();
        if (outputRateHz is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(outputRateHz));
        _spec = spec;
        _outputRate = outputRateHz;
        _resonances = spec.Resonances.Count;
        _b0 = new double[_resonances]; _a1 = new double[_resonances]; _a2 = new double[_resonances]; _level = new double[_resonances];
        _z1 = new double[Wheels * _resonances]; _z2 = new double[Wheels * _resonances];
        for (int k = 0; k < _resonances; k++)
        {
            CabinResonance r = spec.Resonances[k];
            double w0 = 2d * Math.PI * Math.Min(r.FrequencyHz, .45d * outputRateHz) / outputRateHz;
            double alpha = Math.Sin(w0) / (2d * r.Q), a0 = 1d + alpha;
            _b0[k] = alpha / a0; _a1[k] = -2d * Math.Cos(w0) / a0; _a2[k] = (1d - alpha) / a0; _level[k] = r.Level;
        }
        for (int w = 0; w < Wheels; w++)
        {
            float pan = (w % 2 == 0 ? -1f : 1f) * spec.StereoWidth01;
            _sidePan[w] = pan;
            _spatialGainBits[w] = BitConverter.SingleToInt32Bits(1f);
            _spatialPanBits[w] = BitConverter.SingleToInt32Bits(pan);
            float angle = (pan + 1f) * (MathF.PI * .25f);
            _panLeft[w] = MathF.Cos(angle) * 1.41421356f;
            _panRight[w] = MathF.Sin(angle) * 1.41421356f;
        }
        _viewStep = 1f / (spec.FadeSeconds * outputRateHz);
        if (spec.LowPassHz > 0f)
        {
            // Second-order Butterworth low-pass: the "muffled" body of the sound.
            double w0 = 2d * Math.PI * Math.Min(spec.LowPassHz, .45d * outputRateHz) / outputRateHz;
            double cos = Math.Cos(w0), alpha = Math.Sin(w0) / (2d * Math.Sqrt(.5d)), a0 = 1d + alpha;
            _lpB0 = (1d - cos) / 2d / a0; _lpB1 = (1d - cos) / a0; _lpB2 = _lpB0;
            _lpA1 = -2d * cos / a0; _lpA2 = (1d - alpha) / a0;
            _lowPass = true;
        }
        _gateRise = 1d - Math.Exp(-1d / (.008d * outputRateHz));
        _gateFall = 1d - Math.Exp(-1d / (HoldReleaseSeconds * outputRateHz));
        _baseStep = _step = SimulationRate.ReferenceFrequencyHz / (double)outputRateHz;
    }

    public CabinVibrationSpec Spec => _spec;
    /// <summary>Times the queue ran dry while playing (the output was held then faded to zero).</summary>
    public long Underruns => Interlocked.Read(ref _underruns);
    /// <summary>Samples discarded because they belonged to another attempt or exceeded the catch-up bound.</summary>
    public long DiscardedSamples => Interlocked.Read(ref _discarded);
    public bool IsPlaying => _playing;
    /// <summary>Current fade multiplier in [0, 1] (render thread).</summary>
    public float CurrentViewGain => _view;

    /// <summary>Connects the physics queue; the resampler adopts its rate.</summary>
    public void Attach(CabinVibrationQueue? queue) => Volatile.Write(ref _queue, queue);

    /// <summary>
    /// Exterior view: pan in [-1, 1] and distance gain of one wheel as heard from the listener. Ignored (side pan, unit
    /// gain) while the interior mix is 1.
    /// </summary>
    public void SetWheelSpatial(int wheel, float pan, float gain)
    {
        if ((uint)wheel >= Wheels) return;
        Volatile.Write(ref _spatialPanBits[wheel], BitConverter.SingleToInt32Bits(float.IsFinite(pan) ? Math.Clamp(pan, -1f, 1f) : 0f));
        Volatile.Write(ref _spatialGainBits[wheel], BitConverter.SingleToInt32Bits(float.IsFinite(gain) ? Math.Clamp(gain, 0f, 4f) : 0f));
    }

    /// <summary>
    /// Interior mix in [0, 1] (1 in the interior view): the output level is <c>exteriorGain + (1 - exteriorGain) × mix</c>
    /// and the wheel panning blends from the spatial one to the cabin one, with the configured fade.
    /// </summary>
    /// <summary>Extra linear gain applied in proportion to the interior view (1 = none); may be called from any thread.</summary>
    public void SetInteriorBoost(float boost) =>
        Volatile.Write(ref _boostBits, BitConverter.SingleToInt32Bits(float.IsFinite(boost) ? Math.Clamp(boost, 1f, 8f) : 1f));

    public void SetViewGain(float gain01) =>
        Volatile.Write(ref _viewGainBits, BitConverter.SingleToInt32Bits(float.IsFinite(gain01) ? Math.Clamp(gain01, 0f, 1f) : 0f));

    /// <summary>Requests a restart for a new attempt: filter state is cleared and older samples are ignored.</summary>
    public void Reset(long attempt) => Interlocked.Exchange(ref _requestedAttempt, attempt);

    /// <summary>Prepares one output block: applies pending resets, measures the backlog and trims the playback rate.</summary>
    public void BeginBlock(int frames)
    {
        if (frames > 0) _blockFrames = frames;
        long requested = Interlocked.Read(ref _requestedAttempt);
        if (requested != _attempt)
        {
            _attempt = requested;
            ClearState();
        }
        CabinVibrationQueue? queue = Volatile.Read(ref _queue);
        if (queue is null) { _playing = false; return; }
        _baseStep = queue.RateHz / (double)_outputRate;
        DiscardStale(queue);
        double rate = queue.RateHz;
        int target = Math.Max(4, (int)Math.Ceiling((_spec.LatencyMilliseconds * .001 + _blockFrames / (double)_outputRate) * rate));
        _targetBacklog = target;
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
        FlushDenormals();
    }

    /// <summary>Renders <paramref name="left"/>.Length frames (equal lengths expected) after a <see cref="BeginBlock"/> call.</summary>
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
            _step = _baseStep * _ratio;
            _frac += _step;
            CabinVibrationQueue? queue = Volatile.Read(ref _queue);
            while (_frac >= 1d)
            {
                _frac -= 1d;
                if (queue is null || !TryPull(queue, out CabinVibrationSample next))
                {
                    // Dry queue: hold the last values and fade the gate to zero; refill is awaited at the next block.
                    Interlocked.Increment(ref _underruns);
                    _playing = false;
                    _frac = 0d;
                    HoldHistory();
                    break;
                }
                Push(in next);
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
            for (int w = 0; w < Wheels; w++)
            {
                int h = w * 4;
                float p0 = _history[h], p1 = _history[h + 1], p2 = _history[h + 2], p3 = _history[h + 3];
                float x = p1 + .5f * t * (p2 - p0 + t * (2f * p0 - 5f * p1 + 4f * p2 - p3 + t * (3f * (p1 - p2) + p3 - p0)));
                float shaped = Resonate(w, x * _spec.GainPerNewton);
                if (exterior <= 0f)
                {
                    l += shaped * _panLeft[w];
                    r += shaped * _panRight[w];
                }
                else
                {
                    // Exterior: the wheel is heard where it is (pan and distance), blended with the cabin law while fading.
                    float spatialPan = BitConverter.Int32BitsToSingle(Volatile.Read(ref _spatialPanBits[w]));
                    float spatialGain = BitConverter.Int32BitsToSingle(Volatile.Read(ref _spatialGainBits[w]));
                    float pan = _sidePan[w] + (spatialPan - _sidePan[w]) * exterior;
                    float angle = (pan + 1f) * (MathF.PI * .25f);
                    float gain = shaped * (1f + (spatialGain - 1f) * exterior);
                    l += gain * MathF.Cos(angle) * 1.41421356f;
                    r += gain * MathF.Sin(angle) * 1.41421356f;
                }
            }
        }
        else DecayResonators();
        if (_lowPass) { l = LowPass(l, ref _lpLx1, ref _lpLx2, ref _lpLy1, ref _lpLy2); r = LowPass(r, ref _lpRx1, ref _lpRx2, ref _lpRy1, ref _lpRy2); }
        if (_gate > 0f)
        {
            float level = _spec.ExteriorGain + (1f - _spec.ExteriorGain) * _view;
            level *= 1f + (BitConverter.Int32BitsToSingle(Volatile.Read(ref _boostBits)) - 1f) * _view;
            float scale = _gate * level;
            l = Limit(l * scale); r = Limit(r * scale);
        }
        left = l; right = r;
    }

    private float Resonate(int wheel, float input)
    {
        double x = input, sum = 0d;
        int baseIndex = wheel * _resonances;
        for (int k = 0; k < _resonances; k++)
        {
            int i = baseIndex + k;
            double y = _b0[k] * x + _z1[i];
            _z1[i] = -_a1[k] * y + _z2[i];
            _z2[i] = -_b0[k] * x - _a2[k] * y;
            sum += _level[k] * y;
        }
        return (float)sum;
    }

    // While the gate is closed the filters ring out at zero input so the next excitation starts clean.
    private void DecayResonators()
    {
        for (int w = 0; w < Wheels; w++)
            for (int k = 0; k < _resonances; k++)
            {
                int i = w * _resonances + k;
                double y = _z1[i];
                _z1[i] = -_a1[k] * y + _z2[i];
                _z2[i] = -_a2[k] * y;
            }
    }

    private float LowPass(float input, ref double x1, ref double x2, ref double y1, ref double y2)
    {
        double y = _lpB0 * input + _lpB1 * x1 + _lpB2 * x2 - _lpA1 * y1 - _lpA2 * y2;
        x2 = x1; x1 = input; y2 = y1; y1 = y;
        return (float)y;
    }

    private float Limit(float x) { float c = _spec.LimiterCeiling; return c * MathF.Tanh(x / c); }

    private bool TryPull(CabinVibrationQueue queue, out CabinVibrationSample sample)
    {
        while (queue.TryRead(out sample))
        {
            if (sample.Attempt == _attempt) return true;
            Interlocked.Increment(ref _discarded);
        }
        return false;
    }

    private void DiscardStale(CabinVibrationQueue queue)
    {
        while (queue.TryPeek(out CabinVibrationSample head) && head.Attempt != _attempt)
        {
            queue.TryRead(out _);
            Interlocked.Increment(ref _discarded);
        }
    }

    private void Skip(CabinVibrationQueue queue, int count)
    {
        for (int i = 0; i < count && queue.TryRead(out _); i++) Interlocked.Increment(ref _discarded);
    }

    private void Start(CabinVibrationQueue queue)
    {
        if (!TryPull(queue, out CabinVibrationSample first)) return;
        for (int i = 0; i < 4; i++) Push(in first);
        for (int i = 0; i < 3 && TryPull(queue, out CabinVibrationSample next); i++) Push(in next);
        _frac = 0d;
        _ratio = _ratioTarget = 1d;
        _playing = true;
    }

    private void Push(in CabinVibrationSample s)
    {
        for (int w = 0; w < Wheels; w++)
        {
            int h = w * 4;
            float value = s.Get(w);
            _history[h] = _history[h + 1]; _history[h + 1] = _history[h + 2]; _history[h + 2] = _history[h + 3];
            _history[h + 3] = float.IsFinite(value) ? value : 0f;
        }
    }

    private void HoldHistory()
    {
        for (int w = 0; w < Wheels; w++)
        {
            int h = w * 4;
            float last = _history[h + 2];
            _history[h] = _history[h + 1] = _history[h + 2] = _history[h + 3] = last;
        }
    }

    private void ClearState()
    {
        Array.Clear(_history); Array.Clear(_z1); Array.Clear(_z2);
        _lpLx1 = _lpLx2 = _lpLy1 = _lpLy2 = _lpRx1 = _lpRx2 = _lpRy1 = _lpRy2 = 0d;
        _playing = false; _frac = 0d; _gate = 0f; _ratio = _ratioTarget = 1d;
    }

    private void FlushDenormals()
    {
        for (int i = 0; i < _z1.Length; i++)
        {
            if (Math.Abs(_z1[i]) < 1e-20) _z1[i] = 0d;
            if (Math.Abs(_z2[i]) < 1e-20) _z2[i] = 0d;
        }
    }
}
