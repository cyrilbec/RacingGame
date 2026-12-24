namespace RacingGame.Audio;

/// <summary>
/// Sons de conduite synthétisés sur le bus Core : claquement des dents d'un vibreur, sifflement et soufflement du turbo, frein moteur, buffeting
/// de l'air. Code managé pur, sans FMOD, sans verrou, sans allocation après construction. <see cref="SetVehicle"/> et les réglages se
/// font depuis le thread principal (écritures <c>Volatile</c>), <see cref="NextSample"/> depuis le seul thread de rendu.
/// </summary>
/// <remarks>
/// Le vibreur est synthétisé à la fréquence des dents, vitesse / pas : il ne dépend donc d'aucune cadence physique (400 Hz compris), au
/// contraire de la vibration de caisse (<see cref="CabinVibrationSynth"/>) qui ne passe que la moitié de cette cadence. Aucun double
/// compte : la vibration de caisse est basse (sous 380 Hz, force de suspension), le claquement est une impulsion filtrée autour de
/// <see cref="DrivingSoundSpec.RumbleBandHz"/> et n'est entendu en vue intérieure que pour <see cref="DrivingSoundSpec.RumbleInteriorShare"/>.
/// Rien n'a été écouté : toutes les valeurs de <see cref="DrivingSoundSpec"/> sont des estimations.
/// </remarks>
public sealed class DrivingAuxSynth
{
    private const int Wheels = 4;
    private const double TwoPi = 2d * Math.PI;
    private const float KerbOnSpeedMps = 4f;

    private readonly DrivingSoundSpec _spec;
    private readonly int _rate;
    private readonly bool _hasTurbo;
    private readonly float _turboFullBoostBar, _idleRpm;

    // Producteur (thread principal), lu par le thread de rendu.
    private readonly int[] _rumbleBits = new int[Wheels], _panBits = new int[Wheels], _spatialGainBits = new int[Wheels];
    private int _toothHzBits, _interiorBits, _volumeBits = BitConverter.SingleToInt32Bits(1f), _turboEnabled = 1, _rumbleEnabled = 1;
    private int _boostBits, _pedalBits, _brakeBits, _rpmFractionBits, _rpmBits, _runningBits, _airBits, _gustDepthBits;
    private int _blowOffBits;
    private float _previousPedal, _previousBoost01;

    // Thread de rendu.
    private readonly double[] _level = new double[Wheels], _phase = new double[Wheels], _z1 = new double[Wheels], _z2 = new double[Wheels];
    private readonly double _b0, _b2, _a1, _a2, _pulseScale;
    private readonly double _levelAlpha, _viewAlpha, _brakeLowAlpha, _buffetAlpha, _buffetNorm, _gustAlpha, _gustNorm, _bovHighAlpha, _bovDecay;
    private double _view, _volume = 1d, _turboPhase, _boostSmooth, _blowOff, _brakeLow1, _brakeLow2, _brakePhase, _buffetLow, _gustLow, _bovLow;
    private double _brakeLevel, _buffetLevel;
    private uint _rng = 0x9E3779B9u, _rngGust = 0x7F4A7C15u;

    public DrivingAuxSynth(DrivingSoundSpec spec, int outputRateHz, bool hasTurbo, float turboFullBoostBar = 1f, float idleRpm = 850f)
    {
        ArgumentNullException.ThrowIfNull(spec);
        if (outputRateHz is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(outputRateHz));
        _spec = spec;
        _rate = outputRateHz;
        _hasTurbo = hasTurbo;
        _turboFullBoostBar = float.IsFinite(turboFullBoostBar) && turboFullBoostBar > .01f ? turboFullBoostBar : 1f;
        _idleRpm = idleRpm;
        // Passe-bande RBJ à gain crête unitaire : une impulsion unitaire donne b0 de crête, d'où l'échelle des impulsions.
        double w0 = TwoPi * Math.Clamp(spec.RumbleBandHz, 100f, .45f * outputRateHz) / outputRateHz;
        double alpha = Math.Sin(w0) / (2d * Math.Clamp(spec.RumbleBandQ, .5f, 20f)), a0 = 1d + alpha;
        _b0 = alpha / a0; _b2 = -alpha / a0; _a1 = -2d * Math.Cos(w0) / a0; _a2 = (1d - alpha) / a0;
        _pulseScale = 1d / Math.Max(_b0, 1e-3d);
        _levelAlpha = 1d - Math.Exp(-1d / (.02d * outputRateHz));
        _viewAlpha = 1d - Math.Exp(-1d / (.05d * outputRateHz));
        _brakeLowAlpha = 1d - Math.Exp(-TwoPi * Math.Clamp(spec.EngineBrakeLowPassHz, 40f, 2000f) / outputRateHz);
        _buffetAlpha = 1d - Math.Exp(-TwoPi * Math.Clamp(spec.BuffetLowPassHz, 8f, 400f) / outputRateHz);
        _buffetNorm = Math.Sqrt((2d - _buffetAlpha) / _buffetAlpha) / .577d;
        _gustAlpha = 1d - Math.Exp(-TwoPi * 1.5d / outputRateHz);
        _gustNorm = Math.Sqrt((2d - _gustAlpha) / _gustAlpha) / .577d;
        _bovHighAlpha = 1d - Math.Exp(-TwoPi * 1500d / outputRateHz);
        _bovDecay = Math.Exp(-1d / (Math.Max(.05d, spec.BlowOffSeconds) * outputRateHz));
        for (int w = 0; w < Wheels; w++)
        {
            _panBits[w] = BitConverter.SingleToInt32Bits(w % 2 == 0 ? -.6f : .6f);
            _spatialGainBits[w] = BitConverter.SingleToInt32Bits(1f);
        }
    }

    /// <summary>Vue intérieure, de 0 à 1 (écriture <c>Volatile</c>, tout thread).</summary>
    public void SetInteriorView(float view01) => Volatile.Write(ref _interiorBits, BitConverter.SingleToInt32Bits(Unit(view01)));

    /// <summary>Gain linéaire de l'utilisateur, de 0 à 4.</summary>
    public void SetVolume(float gain) =>
        Volatile.Write(ref _volumeBits, BitConverter.SingleToInt32Bits(float.IsFinite(gain) ? Math.Clamp(gain, 0f, 4f) : 0f));

    /// <summary>Faux quand l'événement Studio du turbo joue déjà : le sifflement synthétisé se tait pour ne pas doubler la banque.</summary>
    public void SetTurboEnabled(bool enabled) => Volatile.Write(ref _turboEnabled, enabled ? 1 : 0);

    /// <summary>Faux quand la voiture synthétisée joue elle-même les dents du vibreur.</summary>
    public void SetRumbleEnabled(bool enabled) => Volatile.Write(ref _rumbleEnabled, enabled ? 1 : 0);

    /// <summary>Vue extérieure : panoramique et gain de distance d'une roue, vus de l'auditeur.</summary>
    public void SetWheelSpatial(int wheel, float pan, float gain)
    {
        if ((uint)wheel >= Wheels) return;
        Volatile.Write(ref _panBits[wheel], BitConverter.SingleToInt32Bits(float.IsFinite(pan) ? Math.Clamp(pan, -1f, 1f) : 0f));
        Volatile.Write(ref _spatialGainBits[wheel], BitConverter.SingleToInt32Bits(float.IsFinite(gain) ? Math.Clamp(gain, 0f, 4f) : 0f));
    }

    public void Reset()
    {
        _previousPedal = _previousBoost01 = 0f;
        Volatile.Write(ref _blowOffBits, 0);
        for (int w = 0; w < Wheels; w++) Volatile.Write(ref _rumbleBits[w], 0);
        Volatile.Write(ref _runningBits, 0);
    }

    /// <summary>Thread principal, une fois par image : cibles de niveau de chaque son à partir de l'état publié.</summary>
    public void SetVehicle(in AudioVehicleState v)
    {
        bool live = v.TelemetryAvailable;
        float speed = Finite(v.VelocityMps.Length());
        float pitch = Math.Max(.02f, _spec.RumbleToothPitchMeters);
        Volatile.Write(ref _toothHzBits, BitConverter.SingleToInt32Bits(speed / pitch));
        float speedRamp = Math.Clamp(speed / KerbOnSpeedMps, 0f, 1f);
        Rumble(0, v.FrontLeft, live, speedRamp);
        Rumble(1, v.FrontRight, live, speedRamp);
        Rumble(2, v.RearLeft, live, speedRamp);
        Rumble(3, v.RearRight, live, speedRamp);

        bool running = live && v.EngineRunningAvailable ? v.EngineRunning : live && v.Rpm > 1f;
        float redline = Math.Max(v.RedlineRpm, _idleRpm + 1f);
        float rpmFraction = Math.Clamp((Finite(v.Rpm) - _idleRpm) / (redline - _idleRpm), 0f, 1f);
        Volatile.Write(ref _runningBits, running ? 1 : 0);
        Volatile.Write(ref _rpmBits, BitConverter.SingleToInt32Bits(Math.Clamp(Finite(v.Rpm), 0f, 30000f)));
        Volatile.Write(ref _rpmFractionBits, BitConverter.SingleToInt32Bits(rpmFraction));
        Volatile.Write(ref _brakeBits, BitConverter.SingleToInt32Bits(running ? Unit(v.EngineBrake01) : 0f));

        float boost01 = _hasTurbo && running ? Math.Clamp(Finite(v.BoostBar) / _turboFullBoostBar, 0f, 1f) : 0f;
        float pedal = Unit(v.PedalThrottle01);
        Volatile.Write(ref _boostBits, BitConverter.SingleToInt32Bits(boost01));
        Volatile.Write(ref _pedalBits, BitConverter.SingleToInt32Bits(pedal));
        // Levée de pied en pleine suralimentation : la soupape de décharge souffle une fois.
        if (_hasTurbo && pedal <= .1f && _previousPedal > .1f && _previousBoost01 >= _spec.BlowOffMinimumBoost01)
            Volatile.Write(ref _blowOffBits, BitConverter.SingleToInt32Bits(_previousBoost01));
        _previousPedal = pedal;
        _previousBoost01 = boost01;

        // Buffeting : vitesse de l'air relative publiée par l'aéro, plus le sillage, le dérapage et le décrochage qui le rendent irrégulier.
        float air = live ? Math.Clamp(Finite(v.AirSpeedMps), 0f, 200f) : 0f;
        float depth = Math.Clamp(.25f + 1.5f * Unit(v.WakeDeficit01) + .3f * Math.Clamp(MathF.Abs(Finite(v.AeroYawRad)) / .2f, 0f, 1f) + Unit(v.AeroStall01), 0f, 1f);
        Volatile.Write(ref _airBits, BitConverter.SingleToInt32Bits(air));
        Volatile.Write(ref _gustDepthBits, BitConverter.SingleToInt32Bits(depth));
    }

    private void Rumble(int wheel, in AudioWheelState w, bool live, float speedRamp)
    {
        float level = 0f;
        if (live && w.Available && w.HasContact && Volatile.Read(ref _rumbleEnabled) != 0)
        {
            float kerb = Unit(w.SurfaceWeights4To6.Z);
            float load = Math.Clamp(w.NormalLoadNewtons / Math.Max(1f, _spec.RumbleReferenceLoadNewtons), 0f, 1.5f);
            level = kerb * load * speedRamp;
        }
        Volatile.Write(ref _rumbleBits[wheel], BitConverter.SingleToInt32Bits(level));
    }

    /// <summary>Thread de rendu : un échantillon stéréo.</summary>
    public void NextSample(out float left, out float right)
    {
        _view += (Read(ref _interiorBits) - _view) * _viewAlpha;
        _volume += (Read(ref _volumeBits) - _volume) * _viewAlpha;
        double view = _view;
        double l = 0d, r = 0d;

        double toothHz = Math.Clamp(Read(ref _toothHzBits), 0f, .4f * _rate);
        double interiorGain = _spec.RumbleInteriorShare;
        for (int w = 0; w < Wheels; w++)
        {
            double target = Read(ref _rumbleBits[w]);
            _level[w] += (target - _level[w]) * _levelAlpha;
            if (_level[w] < 1e-4d && target == 0d) { _level[w] = 0d; _z1[w] = _z2[w] = 0d; continue; }
            _phase[w] += toothHz / _rate;
            double x = 0d;
            if (_phase[w] >= 1d)
            {
                _phase[w] -= Math.Floor(_phase[w]);
                x = _level[w] * _spec.RumbleGain * _pulseScale * (.75d + .25d * Noise(ref _rng));
            }
            double y = _b0 * x + _z1[w];
            _z1[w] = _z2[w] - _a1 * y;
            _z2[w] = _b2 * x - _a2 * y;
            double pan = Lerp(Read(ref _panBits[w]), w % 2 == 0 ? -.6d : .6d, view);
            double gain = Lerp(Read(ref _spatialGainBits[w]), interiorGain, view);
            double angle = (pan + 1d) * (Math.PI * .25d);
            l += y * gain * Math.Cos(angle) * 1.41421356d;
            r += y * gain * Math.Sin(angle) * 1.41421356d;
        }

        double center = Turbo(view) + EngineBrake(view) + Buffet(view);
        l += center * .7071d;
        r += center * .7071d;
        double v = _volume;
        left = (float)Soft(l * v);
        right = (float)Soft(r * v);
    }

    private double Turbo(double view)
    {
        if (!_hasTurbo) return 0d;
        double enabled = Volatile.Read(ref _turboEnabled);
        double boost = Read(ref _boostBits), pedal = Read(ref _pedalBits);
        _boostSmooth += (boost - _boostSmooth) * _levelAlpha * .5d;
        double whistle = 0d;
        if (enabled > 0d && _boostSmooth > 1e-3d)
        {
            double hz = Lerp(_spec.TurboWhistleLowHz, _spec.TurboWhistleHighHz, _boostSmooth);
            _turboPhase += hz / _rate;
            _turboPhase -= Math.Floor(_turboPhase);
            double drive = .35d + .65d * pedal;
            double amplitude = _spec.TurboWhistleGain * Math.Pow(_boostSmooth, 1.5d) * drive;
            whistle = amplitude * (Math.Sin(TwoPi * _turboPhase) + .3d * Math.Sin(TwoPi * 2d * _turboPhase));
        }
        int bov = Interlocked.Exchange(ref _blowOffBits, 0);
        if (bov != 0 && enabled > 0d) _blowOff = _spec.BlowOffGain * BitConverter.Int32BitsToSingle(bov);
        double puff = 0d;
        if (_blowOff > 1e-5d)
        {
            double noise = Noise(ref _rng);
            _bovLow += _bovHighAlpha * (noise - _bovLow);
            puff = _blowOff * (noise - _bovLow);
            _blowOff *= _bovDecay;
        }
        // Le turbo est dans le compartiment moteur : un peu étouffé en extérieur.
        return (whistle + puff) * Lerp(.6d, 1d, view);
    }

    private double EngineBrake(double view)
    {
        double target = Read(ref _brakeBits) * (.4d + .6d * Read(ref _rpmFractionBits));
        _brakeLevel += (target - _brakeLevel) * _levelAlpha * .5d;
        if (_brakeLevel < 1e-4d && target == 0d) { _brakeLevel = 0d; return 0d; }
        double noise = Noise(ref _rng);
        _brakeLow1 += _brakeLowAlpha * (noise - _brakeLow1);
        _brakeLow2 += _brakeLowAlpha * (_brakeLow1 - _brakeLow2);
        _brakePhase += Read(ref _rpmBits) / 60d * _spec.EngineBrakePulsesPerRevolution / _rate;
        _brakePhase -= Math.Floor(_brakePhase);
        double pulse = .5d + .5d * Math.Sin(TwoPi * _brakePhase);
        double burble = _brakeLow2 * 14d * (.35d + .65d * pulse * pulse);
        return burble * _spec.EngineBrakeGain * _brakeLevel * Lerp(.6d, 1d, view);
    }

    private double Buffet(double view)
    {
        double air = Read(ref _airBits);
        double target = Math.Min(2d, Math.Pow(air / Math.Max(10d, _spec.BuffetReferenceAirSpeedMps), 2d));
        _buffetLevel += (target - _buffetLevel) * _levelAlpha * .25d;
        if (_buffetLevel < 1e-4d && target < 1e-4d) { _buffetLevel = 0d; return 0d; }
        double noise = Noise(ref _rng);
        _buffetLow += _buffetAlpha * (noise - _buffetLow);
        double slow = Noise(ref _rngGust);
        _gustLow += _gustAlpha * (slow - _gustLow);
        double depth = Read(ref _gustDepthBits);
        double gust = Math.Clamp(1d + depth * .5d * _gustLow * _gustNorm, .2d, 1.8d);
        return _buffetLow * _buffetNorm * _spec.BuffetGain * _buffetLevel * gust * Lerp(_spec.BuffetExteriorShare, 1d, view);
    }

    private static double Soft(double x) => Math.Tanh(x);
    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
    private static float Read(ref int bits) => BitConverter.Int32BitsToSingle(Volatile.Read(ref bits));
    private static float Unit(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
    private static float Finite(float value) => float.IsFinite(value) ? value : 0f;

    private static double Noise(ref uint state)
    {
        state ^= state << 13; state ^= state >> 17; state ^= state << 5;
        return state / (double)uint.MaxValue * 2d - 1d;
    }

    /// <summary>Vecteur de sortie d'un bloc entier (essais) : appelle <see cref="NextSample"/> pour chaque trame.</summary>
    public void Render(Span<float> interleavedStereo)
    {
        for (int i = 0; i + 1 < interleavedStereo.Length; i += 2)
        {
            NextSample(out float l, out float r);
            interleavedStereo[i] = l;
            interleavedStereo[i + 1] = r;
        }
    }

}
