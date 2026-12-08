using RacingGame.Session;

namespace RacingGame.Audio;

/// <summary>One impact request for <see cref="ImpactSynth"/>.</summary>
public readonly record struct ImpactTrigger(ImpactCause Cause, ImpactMaterial Material, float Strength01, float Gain, uint Seed);

/// <summary>
/// Modal impact synthesis (damped modes plus filtered noise, van den Doel / Kry / Pai 2001). Pure managed code, no locks,
/// no allocations after construction: <see cref="TryEnqueue"/> from the main thread, <see cref="BeginBlock"/> then
/// <see cref="NextSample"/> (or <see cref="Render"/>) from one render thread.
/// </summary>
public sealed class ImpactSynth
{
    public const int VoiceCount = 12;
    public const int QueueCapacity = 32;
    public const float OutputGain = .5f;
    private const int MaxModes = 6;
    private const double EndLevel = 1e-4;

    private readonly record struct Mode(float F, float Tau, float A);
    private readonly record struct Profile(Mode[] Modes, float NoiseLow, float NoiseHigh, float NoiseTau, float NoiseA, bool Thump);

    private static readonly Profile ThumpProfile = new([new(55, .09f, 1), new(110, .05f, .5f), new(240, .025f, .25f)], 150, 1200, .012f, .3f, true);
    private static readonly Profile KerbSlap = new([new(70, .05f, .6f), new(160, .03f, .3f)], 300, 2500, .02f, .7f, true);
    private static readonly Profile Concrete = new([new(90, .06f, 1), new(180, .04f, .5f), new(420, .02f, .3f)], 200, 4000, .03f, .7f, false);
    private static readonly Profile Armco = new([new(320, .35f, .8f), new(870, .25f, .5f), new(1730, .18f, .35f)], 500, 6000, .02f, .5f, false);
    private static readonly Profile Tyres = new([new(70, .08f, 1), new(140, .05f, .4f), new(260, .03f, .15f)], 100, 800, .04f, .4f, false);
    private static readonly Profile Fence = new([new(600, .15f, .4f), new(1400, .10f, .3f), new(3100, .07f, .2f)], 1000, 8000, .05f, .6f, false);
    private static readonly Profile Ground = new([new(60, .05f, .5f)], 200, 3000, .08f, .9f, false);
    private static readonly Mode[] Hull = [new(180, .03f, .5f), new(520, .02f, .4f), new(1400, .012f, .3f)];
    private const float HullLevel = .6f;
    /// <summary>Scale of the filtered noise against the modes (the table gives only the relative level).</summary>
    private const double NoiseLevel = .08d;

    private sealed class Voice
    {
        public bool Active, Thump;
        public int Modes;
        public readonly double[] Cos = new double[MaxModes], Sin = new double[MaxModes], RotC = new double[MaxModes], RotS = new double[MaxModes];
        public readonly double[] Amp = new double[MaxModes], Decay = new double[MaxModes];
        public double NoiseAmp, NoiseDecay, HpState, LpState, HpAlpha, LpAlpha;
        public uint Rng;
    }

    private readonly int _rate;
    private readonly Voice[] _voices = new Voice[VoiceCount];
    private readonly ImpactTrigger[] _queue = new ImpactTrigger[QueueCapacity];
    private int _head, _tail; // _tail written by the producer, _head by the consumer
    private int _interiorBits;
    private int _active;
    private int _resetRequest, _resetDone;
    private double _viewLp, _viewAlpha;

    public ImpactSynth(int outputRateHz)
    {
        if (outputRateHz is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(outputRateHz));
        _rate = outputRateHz;
        for (int i = 0; i < VoiceCount; i++) _voices[i] = new Voice();
        _viewAlpha = 1d - Math.Exp(-2d * Math.PI * 2500d / outputRateHz);
    }

    /// <summary>Interior view in [0, 1]; written with Volatile, read in the render callback.</summary>
    public float Interior01
    {
        get => BitConverter.Int32BitsToSingle(Volatile.Read(ref _interiorBits));
        set => Volatile.Write(ref _interiorBits, BitConverter.SingleToInt32Bits(float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f));
    }

    public int ActiveVoices => Volatile.Read(ref _active);

    /// <summary>Main thread (single producer). False when the queue is full.</summary>
    public bool TryEnqueue(in ImpactTrigger trigger)
    {
        int tail = Volatile.Read(ref _tail);
        int next = (tail + 1) % QueueCapacity;
        if (next == Volatile.Read(ref _head)) return false;
        _queue[tail] = trigger;
        Volatile.Write(ref _tail, next);
        return true;
    }

    /// <summary>Silences every voice and drops the queued triggers (applied at the next block).</summary>
    public void Reset() => Interlocked.Increment(ref _resetRequest);

    public void BeginBlock()
    {
        int request = Volatile.Read(ref _resetRequest);
        if (request != _resetDone)
        {
            _resetDone = request;
            for (int i = 0; i < VoiceCount; i++) _voices[i].Active = false;
            _viewLp = 0d;
            Volatile.Write(ref _head, Volatile.Read(ref _tail));
        }
        int head = _head, tail = Volatile.Read(ref _tail);
        while (head != tail)
        {
            Start(in _queue[head]);
            head = (head + 1) % QueueCapacity;
        }
        Volatile.Write(ref _head, head);
        Volatile.Write(ref _active, CountActive());
    }

    public void Render(Span<float> left, Span<float> right)
    {
        BeginBlock();
        int n = Math.Min(left.Length, right.Length);
        for (int i = 0; i < n; i++) NextSample(out left[i], out right[i]);
    }

    public void NextSample(out float left, out float right)
    {
        double thump = 0d, body = 0d;
        int active = 0;
        for (int v = 0; v < VoiceCount; v++)
        {
            Voice voice = _voices[v];
            if (!voice.Active) continue;
            double sum = 0d, max = 0d;
            for (int k = 0; k < voice.Modes; k++)
            {
                double c = voice.Cos[k], s = voice.Sin[k];
                double nc = c * voice.RotC[k] - s * voice.RotS[k], ns = c * voice.RotS[k] + s * voice.RotC[k];
                voice.Cos[k] = nc; voice.Sin[k] = ns;
                sum += voice.Amp[k] * ns;
                if (voice.Amp[k] > max) max = voice.Amp[k];
                voice.Amp[k] *= voice.Decay[k];
            }
            if (voice.NoiseAmp > 0d)
            {
                uint x = voice.Rng; x ^= x << 13; x ^= x >> 17; x ^= x << 5; voice.Rng = x;
                double white = x * (2d / uint.MaxValue) - 1d;
                voice.HpState += voice.HpAlpha * (white - voice.HpState);
                double hp = white - voice.HpState;
                voice.LpState += voice.LpAlpha * (hp - voice.LpState);
                sum += voice.NoiseAmp * voice.LpState;
                if (voice.NoiseAmp > max) max = voice.NoiseAmp;
                voice.NoiseAmp *= voice.NoiseDecay;
            }
            if (max < EndLevel) { voice.Active = false; continue; }
            active++;
            if (voice.Thump) thump += sum; else body += sum;
        }
        _active = active;
        double interior = Interior01;
        _viewLp += _viewAlpha * (body - _viewLp);
        double bodyOut = (body + (_viewLp - body) * interior) * (1d - .2d * interior);
        double y = (thump * (.5d + .5d * interior) + bodyOut) * OutputGain;
        float f = double.IsFinite(y) ? (float)y : 0f;
        left = right = f;
    }

    private int CountActive()
    {
        int n = 0;
        for (int i = 0; i < VoiceCount; i++) if (_voices[i].Active) n++;
        return n;
    }

    private static double MaxEnvelope(Voice v)
    {
        double m = v.NoiseAmp;
        for (int k = 0; k < v.Modes; k++) if (v.Amp[k] > m) m = v.Amp[k];
        return m;
    }

    private void Start(in ImpactTrigger t)
    {
        Voice? target = null;
        for (int i = 0; i < VoiceCount; i++) if (!_voices[i].Active) { target = _voices[i]; break; }
        if (target is null)
        {
            double lowest = double.MaxValue;
            for (int i = 0; i < VoiceCount; i++)
            {
                double m = MaxEnvelope(_voices[i]);
                if (m < lowest) { lowest = m; target = _voices[i]; }
            }
        }
        Voice voice = target!;
        double strength = float.IsFinite(t.Strength01) ? Math.Clamp(t.Strength01, 0f, 1f) : 0d;
        double gain = float.IsFinite(t.Gain) ? Math.Clamp(t.Gain, 0f, 8f) : 0d;
        double a = gain * Math.Pow(strength, .8d);
        double tauScale = 1d + .5d * strength, fScale = 1d - .1d * strength;
        bool body = t.Cause is ImpactCause.Body or ImpactCause.Ground;
        Profile p = t.Cause switch
        {
            ImpactCause.BumpStop or ImpactCause.Landing => ThumpProfile,
            ImpactCause.KerbStrike => KerbSlap,
            _ => t.Material switch
            {
                ImpactMaterial.Armco => Armco,
                ImpactMaterial.Tyres => Tyres,
                ImpactMaterial.Fence => Fence,
                ImpactMaterial.Ground => Ground,
                _ => Concrete,
            },
        };
        int n = 0;
        for (int i = 0; i < p.Modes.Length; i++) Set(voice, n++, p.Modes[i], 1d);
        if (body) for (int i = 0; i < Hull.Length; i++) Set(voice, n++, Hull[i], HullLevel);
        voice.Modes = n;
        double nTau = p.NoiseTau * tauScale;
        voice.NoiseAmp = p.NoiseA * a * NoiseLevel;
        voice.NoiseDecay = Math.Exp(-1d / (nTau * _rate));
        voice.HpAlpha = 1d - Math.Exp(-2d * Math.PI * p.NoiseLow / _rate);
        voice.LpAlpha = 1d - Math.Exp(-2d * Math.PI * Math.Min(p.NoiseHigh, .45d * _rate) / _rate);
        voice.HpState = voice.LpState = 0d;
        voice.Rng = t.Seed == 0 ? 0x9E3779B9u : t.Seed;
        voice.Thump = p.Thump;
        voice.Active = true;

        void Set(Voice vc, int index, Mode m, double level)
        {
            double w = 2d * Math.PI * Math.Min(m.F * fScale, .45d * _rate) / _rate;
            vc.Cos[index] = 1d; vc.Sin[index] = 0d;
            vc.RotC[index] = Math.Cos(w); vc.RotS[index] = Math.Sin(w);
            vc.Amp[index] = m.A * level * a;
            vc.Decay[index] = Math.Exp(-1d / (m.Tau * tauScale * _rate));
        }
    }
}
