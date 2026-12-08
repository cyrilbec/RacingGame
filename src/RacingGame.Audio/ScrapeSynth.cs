namespace RacingGame.Audio;

/// <summary>
/// Chassis scrape synthesis: white noise through a band-pass (RBJ, constant 0 dB peak gain) whose level follows the
/// sliding load and whose centre follows the slide speed, with a grain modulation. Pure managed code, no locks, no
/// allocations after construction: <see cref="SetTarget"/> from the main thread, <see cref="BeginBlock"/> then
/// <see cref="NextSample"/> (or <see cref="Render"/>) from one render thread.
/// </summary>
public sealed class ScrapeSynth
{
    public const float OutputGain = .5f;
    private const double MaxSpeedMps = 1000d, MaxForceNewtons = 1e6d, MaxGain = 8d;
    private const double ForceReference = 5000d, ForceFactorMax = 1.5d;
    private const double SpeedReference = 10d, SpeedFactorExponent = .7d;
    private const double RiseTau = .02d, FallTau = .08d;
    private const double BandQ = 1.2d, ArmcoQ = 8d, ArmcoFrequency = 870d, ArmcoGain = .3d;
    private const double ViewFrequency = 2500d;
    private const uint Seed = 0x2545F491u, GrainSeed = 0x9E3779B9u;

    private readonly int _rate;
    private readonly double _riseAlpha, _fallAlpha, _viewAlpha;

    // Producer (main thread).
    private int _active, _speedBits, _forceBits, _gainBits, _material;
    private int _interiorBits;
    private int _resetRequest, _resetDone;

    // Render thread.
    private readonly Biquad _band = new(), _armco = new();
    private double _target, _level, _grainLp, _grainAlpha, _viewLp;
    private bool _armcoOn;
    private uint _rng, _grainRng;

    public ScrapeSynth(int outputRateHz)
    {
        if (outputRateHz is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(outputRateHz));
        _rate = outputRateHz;
        _riseAlpha = 1d - Math.Exp(-1d / (RiseTau * _rate));
        _fallAlpha = 1d - Math.Exp(-1d / (FallTau * _rate));
        _viewAlpha = 1d - Math.Exp(-2d * Math.PI * ViewFrequency / _rate);
        _rng = Seed;
        _grainRng = GrainSeed;
    }

    /// <summary>Interior view in [0, 1]; written with Volatile, read in the render callback.</summary>
    public float Interior01
    {
        get => BitConverter.Int32BitsToSingle(Volatile.Read(ref _interiorBits));
        set => Volatile.Write(ref _interiorBits, BitConverter.SingleToInt32Bits(float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f));
    }

    /// <summary>Main thread. Non-finite values are treated as 0 (silence for speed, force and gain).</summary>
    public void SetTarget(bool active, float slideSpeedMps, float normalForceNewtons, ImpactMaterial material, float gain)
    {
        Volatile.Write(ref _active, active ? 1 : 0);
        Volatile.Write(ref _speedBits, BitConverter.SingleToInt32Bits(Sanitize(slideSpeedMps, MaxSpeedMps)));
        Volatile.Write(ref _forceBits, BitConverter.SingleToInt32Bits(Sanitize(normalForceNewtons, MaxForceNewtons)));
        Volatile.Write(ref _gainBits, BitConverter.SingleToInt32Bits(Sanitize(gain, MaxGain)));
        Volatile.Write(ref _material, (int)material);
    }

    /// <summary>Silences the synthesis and clears its filter states (applied at the next block).</summary>
    public void Reset() => Interlocked.Increment(ref _resetRequest);

    public void BeginBlock()
    {
        int request = Volatile.Read(ref _resetRequest);
        if (request != _resetDone)
        {
            _resetDone = request;
            _level = _grainLp = _viewLp = 0d;
            _band.Clear();
            _armco.Clear();
            _rng = Seed;
            _grainRng = GrainSeed;
        }

        bool active = Volatile.Read(ref _active) != 0;
        double speed = BitConverter.Int32BitsToSingle(Volatile.Read(ref _speedBits));
        double force = BitConverter.Int32BitsToSingle(Volatile.Read(ref _forceBits));
        double gain = BitConverter.Int32BitsToSingle(Volatile.Read(ref _gainBits));
        ImpactMaterial material = (ImpactMaterial)Volatile.Read(ref _material);

        _target = active
            ? gain * Math.Min(Math.Sqrt(force / ForceReference), ForceFactorMax) * Math.Pow(Math.Min(speed / SpeedReference, 1d), SpeedFactorExponent)
            : 0d;

        double centre = Math.Clamp(400d + 60d * speed, 400d, 3000d) * MaterialFactor(material);
        _band.Design(centre, BandQ, _rate);
        _armcoOn = material == ImpactMaterial.Armco;
        if (_armcoOn) _armco.Design(ArmcoFrequency, ArmcoQ, _rate);
        double grainHz = Math.Clamp(2d * speed, 5d, 80d);
        _grainAlpha = 1d - Math.Exp(-2d * Math.PI * grainHz / _rate);
    }

    public void Render(Span<float> left, Span<float> right)
    {
        BeginBlock();
        int n = Math.Min(left.Length, right.Length);
        for (int i = 0; i < n; i++) NextSample(out left[i], out right[i]);
    }

    public void NextSample(out float left, out float right)
    {
        _level += (_target > _level ? _riseAlpha : _fallAlpha) * (_target - _level);

        double white = NextWhite(ref _rng);
        double y = _band.Step(white);
        if (_armcoOn) y += ArmcoGain * _armco.Step(white);

        double grainNoise = NextWhite(ref _grainRng);
        _grainLp += _grainAlpha * (grainNoise - _grainLp);
        double grain = .6d + .4d * Math.Tanh(4d * _grainLp);

        double body = _level * grain * y;
        _viewLp += _viewAlpha * (body - _viewLp);
        double interior = Interior01;
        double output = (body + (_viewLp - body) * interior) * OutputGain;

        float f = double.IsFinite(output) ? (float)output : 0f;
        left = right = f;
    }

    private static float Sanitize(float value, double max) =>
        float.IsFinite(value) ? (float)Math.Clamp(value, 0d, max) : 0f;

    private static double NextWhite(ref uint x)
    {
        x ^= x << 13; x ^= x >> 17; x ^= x << 5;
        return x * (2d / uint.MaxValue) - 1d;
    }

    private static double MaterialFactor(ImpactMaterial material) => material switch
    {
        ImpactMaterial.Concrete => 1d,
        ImpactMaterial.Armco => 1.6d,
        ImpactMaterial.Tyres => .4d,
        ImpactMaterial.Fence => 2d,
        ImpactMaterial.Ground => .6d,
        _ => 1d,
    };

    /// <summary>Direct form I second-order section with RBJ constant-0-dB-peak band-pass coefficients.</summary>
    private sealed class Biquad
    {
        private double _b0, _b2, _a1, _a2;
        private double _x1, _x2, _y1, _y2;

        public void Design(double centreHz, double q, int rate)
        {
            double w0 = 2d * Math.PI * Math.Clamp(centreHz, 20d, .45d * rate) / rate;
            double alpha = Math.Sin(w0) / (2d * q);
            double a0 = 1d + alpha;
            _b0 = alpha / a0;
            _b2 = -alpha / a0;
            _a1 = -2d * Math.Cos(w0) / a0;
            _a2 = (1d - alpha) / a0;
        }

        public double Step(double x)
        {
            double y = _b0 * x + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
            _x2 = _x1; _x1 = x;
            _y2 = _y1; _y1 = y;
            return y;
        }

        public void Clear() => _x1 = _x2 = _y1 = _y2 = 0d;
    }
}
