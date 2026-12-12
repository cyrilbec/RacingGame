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
    private const int MaxModes = 8;
    private const double EndLevel = 1e-4;
    /// <summary>Per-hit spread of each body mode frequency (±) and amplitude (±), drawn from the trigger seed.</summary>
    private const double FrequencySpread = .12d, AmplitudeSpread = .35d;
    private const double CrackTau = .004d, BurstTau = .003d;

    private readonly record struct Mode(float F, float Tau, float A);
    /// <param name="Noise">Absolute level of the filtered noise (same scale as the mode amplitudes).</param>
    /// <param name="Crack">Level of the broadband attack (a few milliseconds of white noise).</param>
    /// <param name="CrunchPerSecond">Rate of the random bursts that make the noise crunch or rattle; 0 keeps it smooth.</param>
    private readonly record struct Profile(Mode[] Modes, float NoiseLow, float NoiseHigh, float NoiseTau, float Noise, float Crack, float CrunchPerSecond, bool Thump);

    // Wheel impacts: low tonal thumps, unchanged by the spread.
    private static readonly Profile ThumpProfile = new([new(55, .09f, 1), new(110, .05f, .5f), new(240, .025f, .25f)], 150, 1200, .012f, .024f, 0f, 0f, true);
    private static readonly Profile KerbSlap = new([new(70, .05f, .6f), new(160, .03f, .3f)], 300, 2500, .02f, .056f, 0f, 0f, true);
    // Body impacts: noise first, short inharmonic modes for the colour only (a long pure mode sounds like a bell).
    private static readonly Profile Concrete = new([new(83, .03f, .45f), new(147, .02f, .3f), new(331, .012f, .2f)], 150, 4500, .035f, 1.1f, .9f, 350f, false);
    private static readonly Profile Armco = new([new(310, .09f, .3f), new(797, .065f, .22f), new(1490, .045f, .15f), new(2630, .03f, .1f)], 300, 7000, .05f, .9f, .75f, 600f, false);
    private static readonly Profile Tyres = new([new(62, .05f, .7f), new(113, .03f, .3f)], 80, 700, .045f, .9f, .15f, 0f, false);
    // Car into a sign: a heavy body thump, then the sheet wobbling and rattling on its post.
    private static readonly Profile Fence = new([new(58, .05f, .7f), new(228, .09f, .22f), new(613, .07f, .16f), new(1370, .05f, .1f)], 180, 5500, .08f, .85f, .45f, 400f, false);
    private static readonly Profile Ground = new([new(60, .04f, .4f)], 200, 3000, .07f, .8f, .3f, 250f, false);
    private static readonly Mode[] Hull = [new(173, .018f, .4f), new(467, .013f, .3f), new(1210, .009f, .2f)];
    private const float HullLevel = .5f;

    private sealed class Voice
    {
        public bool Active, Thump;
        public int Modes;
        public readonly double[] Cos = new double[MaxModes], Sin = new double[MaxModes], RotC = new double[MaxModes], RotS = new double[MaxModes];
        public readonly double[] Amp = new double[MaxModes], Decay = new double[MaxModes];
        public double NoiseAmp, NoiseDecay, HpState, LpState, HpAlpha, LpAlpha;
        public double CrackAmp, CrackDecay, Burst, BurstDecay, BurstChance, CrunchBase;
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
            if (voice.NoiseAmp > 0d || voice.CrackAmp > 0d)
            {
                double white = NextWhite(ref voice.Rng);
                voice.HpState += voice.HpAlpha * (white - voice.HpState);
                double hp = white - voice.HpState;
                voice.LpState += voice.LpAlpha * (hp - voice.LpState);
                double crunch = 1d;
                if (voice.BurstChance > 0d)
                {
                    double u = NextWhite(ref voice.Rng) * .5d + .5d;
                    if (u < voice.BurstChance) voice.Burst = Math.Max(voice.Burst, .6d + u / voice.BurstChance);
                    crunch = voice.CrunchBase + voice.Burst;
                    voice.Burst *= voice.BurstDecay;
                }
                sum += voice.NoiseAmp * voice.LpState * crunch + voice.CrackAmp * hp;
                if (voice.NoiseAmp > max) max = voice.NoiseAmp;
                if (voice.CrackAmp > max) max = voice.CrackAmp;
                voice.NoiseAmp *= voice.NoiseDecay;
                voice.CrackAmp *= voice.CrackDecay;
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
        bool body = t.Cause is ImpactCause.Body or ImpactCause.Ground;
        double tauScale = 1d + (body ? .25d : .5d) * strength, fScale = 1d - .1d * strength;
        uint rng = t.Seed * 0x9E3779B1u; // Murmur3 finaliser: decorrelates consecutive seeds
        rng ^= rng >> 16; rng *= 0x85EBCA6Bu; rng ^= rng >> 13; rng *= 0xC2B2AE35u; rng ^= rng >> 16;
        if (rng == 0) rng = 0x9E3779B9u;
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
        for (int i = 0; i < p.Modes.Length; i++) Set(voice, n++, p.Modes[i], 1d, ref rng);
        if (body) for (int i = 0; i < Hull.Length; i++) Set(voice, n++, Hull[i], HullLevel, ref rng);
        voice.Modes = n;
        double nTau = p.NoiseTau * tauScale;
        voice.NoiseAmp = p.Noise * a;
        voice.NoiseDecay = Math.Exp(-1d / (nTau * _rate));
        voice.HpAlpha = 1d - Math.Exp(-2d * Math.PI * p.NoiseLow / _rate);
        voice.LpAlpha = 1d - Math.Exp(-2d * Math.PI * Math.Min(p.NoiseHigh, .45d * _rate) / _rate);
        voice.HpState = voice.LpState = 0d;
        voice.CrackAmp = p.Crack * a;
        voice.CrackDecay = Math.Exp(-1d / (CrackTau * _rate));
        voice.BurstChance = p.CrunchPerSecond / _rate;
        voice.BurstDecay = Math.Exp(-1d / (BurstTau * _rate));
        voice.CrunchBase = p.CrunchPerSecond > 0f ? .4d : 1d;
        voice.Burst = 0d;
        voice.Rng = rng;
        voice.Thump = p.Thump;
        voice.Active = true;

        void Set(Voice vc, int index, Mode m, double level, ref uint r)
        {
            double fJitter = 1d, aJitter = 1d;
            if (body)
            {
                fJitter = 1d + FrequencySpread * NextWhite(ref r);
                aJitter = 1d + AmplitudeSpread * NextWhite(ref r);
            }
            double w = 2d * Math.PI * Math.Min(m.F * fScale * fJitter, .45d * _rate) / _rate;
            vc.Cos[index] = 1d; vc.Sin[index] = 0d;
            vc.RotC[index] = Math.Cos(w); vc.RotS[index] = Math.Sin(w);
            vc.Amp[index] = m.A * level * a * aJitter;
            vc.Decay[index] = Math.Exp(-1d / (m.Tau * tauScale * _rate));
        }
    }

    /// <summary>Xorshift32 step, mapped to [-1, 1].</summary>
    private static double NextWhite(ref uint x)
    {
        x ^= x << 13; x ^= x >> 17; x ^= x << 5;
        return x * (2d / uint.MaxValue) - 1d;
    }
}
