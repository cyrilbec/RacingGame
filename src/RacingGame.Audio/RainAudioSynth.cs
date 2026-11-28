namespace RacingGame.Audio;

/// <summary>
/// Timbre of the rain layer (rain bed, roof impacts, tyre spray). Values are initial estimates, to tune by ear in game; the
/// defaults apply to every vehicle, the layer is silent without rain and without spray.
/// </summary>
public sealed record RainAudioSpec
{
    /// <summary>Level of the filtered pink noise of the rain at full intensity.</summary>
    public float BedGain { get; init; } = .35f;
    /// <summary>Fraction of the rain bed that reaches the interior view (the cabin muffles it).</summary>
    public float InteriorBedGain { get; init; } = .3f;
    /// <summary>Level of the impacts on the roof, heard in the interior view only.</summary>
    public float RoofGain { get; init; } = .15f;
    /// <summary>Impacts per second and per channel at full rain, standing still.</summary>
    public float RoofImpactsPerSecond { get; init; } = 900f;
    /// <summary>Speed that doubles the rate of the roof impacts (the vehicle runs into the drops), m/s.</summary>
    public float RoofSpeedReferenceMps { get; init; } = 15f;
    /// <summary>Level of the broadband hiss of a wheel throwing water.</summary>
    public float SprayGain { get; init; } = .5f;
    /// <summary>Fraction of the tyre spray that reaches the interior view.</summary>
    public float InteriorSprayGain { get; init; } = .5f;
    /// <summary>Spray rate (kg/s) at which the hiss reaches 63 % of its level (1 - exp(-rate / reference)).</summary>
    public float SprayReferenceKgPerS { get; init; } = 2f;
    public float LimiterCeiling { get; init; } = .5f;
    public float FadeSeconds { get; init; } = .15f;

    /// <summary>Throws <see cref="InvalidDataException"/> when a value is outside its documented range.</summary>
    public void Validate()
    {
        bool ok = In(BedGain, 0f, 4f) && In(InteriorBedGain, 0f, 1f) && In(RoofGain, 0f, 4f) && In(RoofImpactsPerSecond, 0f, 5000f) &&
            In(RoofSpeedReferenceMps, 1f, 100f) && In(SprayGain, 0f, 4f) && In(InteriorSprayGain, 0f, 1f) &&
            In(SprayReferenceKgPerS, .01f, 100f) && In(LimiterCeiling, .1f, 1.5f) && In(FadeSeconds, .01f, 2f);
        if (!ok) throw new InvalidDataException("RainAudioSpec values are outside their valid ranges.");
    }

    private static bool In(float value, float min, float max) => float.IsFinite(value) && value >= min && value <= max;
}

/// <summary>
/// Rain, roof and tyre-spray sound at the audio output rate. Pure managed code, no FMOD, no locks, no allocation after construction:
/// <see cref="BeginBlock"/> then <see cref="NextSample"/> per output frame (or <see cref="Render"/>), always from one render thread.
/// The setters and <see cref="Reset"/> may be called from any other thread.
/// </summary>
/// <remarks>
/// Rain bed: pink noise through a one-pole low-pass whose cutoff and level follow the intensity, stereo decorrelated.
/// Roof: random impulses (fixed-seed generators) at a rate proportional to the intensity and to <c>1 + speed / reference</c>, each a
/// short burst of noise, heard in the interior view; the exterior views hear the bed. Tyres: one band-limited hiss per wheel, level
/// <c>1 - exp(-spray / reference)</c>, panned and attenuated by distance like the wiper sources. Output exactly zero without rain
/// and without spray. Generators have fixed seeds, reset with <see cref="Reset"/>: the rendering is deterministic.
/// </remarks>
public sealed class RainAudioSynth
{
    public const int Wheels = 4;
    private const int BedStream = 0, RoofTriggerStream = 2, RoofNoiseStream = 4, SprayStream = 6, StreamCount = SprayStream + Wheels;

    private readonly RainAudioSpec _spec;
    private readonly int _outputRate;
    private readonly float _twoPiOverRate, _smoothAlpha, _viewStep, _roofDecay, _sprayHiK, _sprayLoK;
    private long _requestedAttempt, _attempt;
    private int _intensityBits, _speedBits, _viewBits;
    private readonly int[] _sprayBits = new int[Wheels], _panBits = new int[Wheels], _gainBits = new int[Wheels];

    private readonly uint[] _noise = new uint[StreamCount];
    private readonly float[] _pink0 = new float[2], _pink1 = new float[2], _pink2 = new float[2], _bedLp = new float[2];
    private readonly float[] _roof = new float[2], _roofLp = new float[2];
    private readonly float[] _spray = new float[Wheels], _sprayHi = new float[Wheels], _sprayLo = new float[Wheels];
    private float _rain, _speed, _view;
    private bool _bedDirty;

    public RainAudioSynth(RainAudioSpec spec, int outputRateHz)
    {
        ArgumentNullException.ThrowIfNull(spec);
        spec.Validate();
        if (outputRateHz is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(outputRateHz));
        _spec = spec;
        _outputRate = outputRateHz;
        _twoPiOverRate = MathF.Tau / outputRateHz;
        _smoothAlpha = 1f - MathF.Exp(-1f / (.03f * outputRateHz));
        _viewStep = 1f / (spec.FadeSeconds * outputRateHz);
        _roofDecay = MathF.Exp(-1f / (.004f * outputRateHz));
        _sprayHiK = MathF.Min(.95f, 6000f * _twoPiOverRate);
        _sprayLoK = MathF.Min(.95f, 500f * _twoPiOverRate);
        for (int i = 0; i < Wheels; i++)
        {
            _gainBits[i] = BitConverter.SingleToInt32Bits(1f);
            _panBits[i] = BitConverter.SingleToInt32Bits(0f);
        }
        SeedGenerators();
    }

    public RainAudioSpec Spec => _spec;
    public float CurrentViewGain => _view;

    /// <summary>Rain intensity in [0, 1] and vehicle speed (m/s, for the rate of the roof impacts).</summary>
    public void SetRain(float intensity01, float speedMps)
    {
        Volatile.Write(ref _intensityBits, BitConverter.SingleToInt32Bits(float.IsFinite(intensity01) ? Math.Clamp(intensity01, 0f, 1f) : 0f));
        Volatile.Write(ref _speedBits, BitConverter.SingleToInt32Bits(float.IsFinite(speedMps) ? Math.Clamp(speedMps, 0f, 150f) : 0f));
    }

    /// <summary>Interior mix in [0, 1] (1 in the interior view).</summary>
    public void SetViewGain(float gain01) =>
        Volatile.Write(ref _viewBits, BitConverter.SingleToInt32Bits(float.IsFinite(gain01) ? Math.Clamp(gain01, 0f, 1f) : 0f));

    /// <summary>Spray of one wheel (kg/s), its pan in [-1, 1] and its distance gain as heard from the listener (the interior view hears unit gain).</summary>
    public void SetWheel(int wheel, float sprayKgPerS, float pan, float gain)
    {
        if ((uint)wheel >= Wheels) return;
        float amount = float.IsFinite(sprayKgPerS) && sprayKgPerS > 0f ? 1f - MathF.Exp(-sprayKgPerS / _spec.SprayReferenceKgPerS) : 0f;
        Volatile.Write(ref _sprayBits[wheel], BitConverter.SingleToInt32Bits(amount));
        Volatile.Write(ref _panBits[wheel], BitConverter.SingleToInt32Bits(float.IsFinite(pan) ? Math.Clamp(pan, -1f, 1f) : 0f));
        Volatile.Write(ref _gainBits[wheel], BitConverter.SingleToInt32Bits(float.IsFinite(gain) ? Math.Clamp(gain, 0f, 4f) : 0f));
    }

    /// <summary>Requests a restart for a new attempt: states and generators are reset at the next block.</summary>
    public void Reset(long attempt) => Interlocked.Exchange(ref _requestedAttempt, attempt);

    public void BeginBlock()
    {
        long requested = Interlocked.Read(ref _requestedAttempt);
        if (requested == _attempt) return;
        _attempt = requested;
        ClearState();
    }

    public void Render(Span<float> left, Span<float> right)
    {
        BeginBlock();
        int n = Math.Min(left.Length, right.Length);
        for (int i = 0; i < n; i++) NextSample(out left[i], out right[i]);
    }

    public void NextSample(out float left, out float right)
    {
        float viewTarget = BitConverter.Int32BitsToSingle(Volatile.Read(ref _viewBits));
        if (_view < viewTarget) _view = Math.Min(viewTarget, _view + _viewStep);
        else if (_view > viewTarget) _view = Math.Max(viewTarget, _view - _viewStep);
        float rainTarget = BitConverter.Int32BitsToSingle(Volatile.Read(ref _intensityBits));
        _rain += (rainTarget - _rain) * _smoothAlpha;
        if (rainTarget <= 0f && _rain < 1e-5f) _rain = 0f;
        _speed += (BitConverter.Int32BitsToSingle(Volatile.Read(ref _speedBits)) - _speed) * _smoothAlpha;

        float l = 0f, r = 0f;
        if (_rain > 0f)
        {
            _bedDirty = true;
            float amplitude = MathF.Sqrt(_rain);
            // The cabin muffles the bed: lower cutoff and level in the interior view.
            float cutoffHz = (1500f + 6000f * _rain) * (1f - .65f * _view);
            float k = MathF.Min(.95f, cutoffHz * _twoPiOverRate);
            float bedLevel = _spec.BedGain * amplitude * (1f + (_spec.InteriorBedGain - 1f) * _view);
            float impactProbability = _spec.RoofImpactsPerSecond * _rain * (1f + _speed / _spec.RoofSpeedReferenceMps) / _outputRate;
            float roofLevel = _spec.RoofGain * _view;
            for (int c = 0; c < 2; c++)
            {
                _bedLp[c] += k * (Pink(c) - _bedLp[c]);
                float sample = bedLevel * _bedLp[c];
                if (roofLevel > 0f)
                {
                    if (Uniform(RoofTriggerStream + c) < impactProbability) _roof[c] += .4f + .6f * Uniform(RoofTriggerStream + c);
                    _roofLp[c] += .45f * (_roof[c] * White(RoofNoiseStream + c) - _roofLp[c]);
                    _roof[c] *= _roofDecay;
                    sample += roofLevel * _roofLp[c];
                }
                if (c == 0) l = sample; else r = sample;
            }
        }
        else if (_bedDirty) ClearBed();

        float exterior = 1f - _view;
        for (int w = 0; w < Wheels; w++)
        {
            float target = BitConverter.Int32BitsToSingle(Volatile.Read(ref _sprayBits[w]));
            _spray[w] += (target - _spray[w]) * _smoothAlpha;
            if (target <= 0f && _spray[w] < 1e-5f) { _spray[w] = 0f; _sprayHi[w] = _sprayLo[w] = 0f; continue; }
            // Band-limited hiss: low-pass at 6 kHz minus low-pass at 500 Hz.
            float noise = White(SprayStream + w);
            _sprayHi[w] += _sprayHiK * (noise - _sprayHi[w]);
            _sprayLo[w] += _sprayLoK * (noise - _sprayLo[w]);
            float spatialGain = BitConverter.Int32BitsToSingle(Volatile.Read(ref _gainBits[w]));
            float pan = BitConverter.Int32BitsToSingle(Volatile.Read(ref _panBits[w]));
            float signal = _spec.SprayGain * _spray[w] * (1f + (_spec.InteriorSprayGain - 1f) * _view) * (_sprayHi[w] - _sprayLo[w]) *
                (1f + (spatialGain - 1f) * exterior);
            float angle = (pan + 1f) * (MathF.PI * .25f);
            l += signal * MathF.Cos(angle) * 1.41421356f;
            r += signal * MathF.Sin(angle) * 1.41421356f;
        }
        left = Limit(l); right = Limit(r);
    }

    private float Limit(float x) { float c = _spec.LimiterCeiling; return c * MathF.Tanh(x / c); }

    // Paul Kellet's economical pink filter, one state set per channel.
    private float Pink(int c)
    {
        float w = White(BedStream + c);
        _pink0[c] = .99765f * _pink0[c] + w * .0990460f;
        _pink1[c] = .96300f * _pink1[c] + w * .2965164f;
        _pink2[c] = .57000f * _pink2[c] + w * 1.0526913f;
        return (_pink0[c] + _pink1[c] + _pink2[c] + w * .1848f) * .3f;
    }

    // xorshift32, one stream per consumer; fixed seeds so that a reset renders the same signal.
    private float White(int stream)
    {
        uint x = _noise[stream];
        x ^= x << 13; x ^= x >> 17; x ^= x << 5;
        _noise[stream] = x;
        return (x >> 8) / (float)(1 << 23) - 1f;
    }

    private float Uniform(int stream) => White(stream) * .5f + .5f;

    private void SeedGenerators()
    {
        for (int i = 0; i < _noise.Length; i++) _noise[i] = 0x9E3779B9u * (uint)(i + 1) ^ 0x6A09E667u;
    }

    private void ClearBed()
    {
        Array.Clear(_pink0); Array.Clear(_pink1); Array.Clear(_pink2); Array.Clear(_bedLp);
        Array.Clear(_roof); Array.Clear(_roofLp);
        _bedDirty = false;
    }

    private void ClearState()
    {
        ClearBed();
        Array.Clear(_spray); Array.Clear(_sprayHi); Array.Clear(_sprayLo);
        _rain = _speed = _view = 0f;
        SeedGenerators();
    }
}
