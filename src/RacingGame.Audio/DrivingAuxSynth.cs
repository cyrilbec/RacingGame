namespace RacingGame.Audio;

/// <summary>
/// Sons de conduite synthétisés sur le bus Core : frein moteur et buffeting de l'air. Code managé pur, sans FMOD, sans verrou, sans allocation après construction. <see cref="SetVehicle"/> et les réglages se
/// font depuis le thread principal (écritures <c>Volatile</c>), <see cref="NextSample"/> depuis le seul thread de rendu.
/// </summary>
/// <remarks>Rien n'a été écouté : toutes les valeurs de <see cref="DrivingSoundSpec"/> sont des estimations.</remarks>
public sealed class DrivingAuxSynth
{
    private const double TwoPi = 2d * Math.PI;

    private readonly DrivingSoundSpec _spec;
    private readonly int _rate;
    private readonly float _idleRpm;

    // Producteur (thread principal), lu par le thread de rendu.
    private int _interiorBits, _volumeBits = BitConverter.SingleToInt32Bits(1f);
    private int _brakeBits, _rpmFractionBits, _rpmBits, _runningBits, _airBits, _gustDepthBits;

    // Thread de rendu.
    private readonly double _levelAlpha, _viewAlpha, _brakeLowAlpha, _buffetAlpha, _buffetNorm, _gustAlpha, _gustNorm;
    private double _view, _volume = 1d, _brakeLow1, _brakeLow2, _brakePhase, _buffetLow, _gustLow;
    private double _brakeLevel, _buffetLevel;
    private uint _rng = 0x9E3779B9u, _rngGust = 0x7F4A7C15u;

    public DrivingAuxSynth(DrivingSoundSpec spec, int outputRateHz, float idleRpm = 850f)
    {
        ArgumentNullException.ThrowIfNull(spec);
        if (outputRateHz is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(outputRateHz));
        _spec = spec;
        _rate = outputRateHz;
        _idleRpm = idleRpm;
        _levelAlpha = 1d - Math.Exp(-1d / (.02d * outputRateHz));
        _viewAlpha = 1d - Math.Exp(-1d / (.05d * outputRateHz));
        _brakeLowAlpha = 1d - Math.Exp(-TwoPi * Math.Clamp(spec.EngineBrakeLowPassHz, 40f, 2000f) / outputRateHz);
        _buffetAlpha = 1d - Math.Exp(-TwoPi * Math.Clamp(spec.BuffetLowPassHz, 8f, 400f) / outputRateHz);
        _buffetNorm = Math.Sqrt((2d - _buffetAlpha) / _buffetAlpha) / .577d;
        _gustAlpha = 1d - Math.Exp(-TwoPi * 1.5d / outputRateHz);
        _gustNorm = Math.Sqrt((2d - _gustAlpha) / _gustAlpha) / .577d;
    }

    /// <summary>Vue intérieure, de 0 à 1 (écriture <c>Volatile</c>, tout thread).</summary>
    public void SetInteriorView(float view01) => Volatile.Write(ref _interiorBits, BitConverter.SingleToInt32Bits(Unit(view01)));

    /// <summary>Gain linéaire de l'utilisateur, de 0 à 4.</summary>
    public void SetVolume(float gain) =>
        Volatile.Write(ref _volumeBits, BitConverter.SingleToInt32Bits(float.IsFinite(gain) ? Math.Clamp(gain, 0f, 4f) : 0f));

    public void Reset()
    {
        Volatile.Write(ref _runningBits, 0);
    }

    /// <summary>Thread principal, une fois par image : cibles de niveau de chaque son à partir de l'état publié.</summary>
    public void SetVehicle(in AudioVehicleState v)
    {
        bool live = v.TelemetryAvailable;
        bool running = live && v.EngineRunningAvailable ? v.EngineRunning : live && v.Rpm > 1f;
        float redline = Math.Max(v.RedlineRpm, _idleRpm + 1f);
        float rpmFraction = Math.Clamp((Finite(v.Rpm) - _idleRpm) / (redline - _idleRpm), 0f, 1f);
        Volatile.Write(ref _runningBits, running ? 1 : 0);
        Volatile.Write(ref _rpmBits, BitConverter.SingleToInt32Bits(Math.Clamp(Finite(v.Rpm), 0f, 30000f)));
        Volatile.Write(ref _rpmFractionBits, BitConverter.SingleToInt32Bits(rpmFraction));
        Volatile.Write(ref _brakeBits, BitConverter.SingleToInt32Bits(running ? Unit(v.EngineBrake01) : 0f));

        // Buffeting : vitesse de l'air relative publiée par l'aéro, plus le sillage, le dérapage et le décrochage qui le rendent irrégulier.
        float air = live ? Math.Clamp(Finite(v.AirSpeedMps), 0f, 200f) : 0f;
        float depth = Math.Clamp(.25f + 1.5f * Unit(v.WakeDeficit01) + .3f * Math.Clamp(MathF.Abs(Finite(v.AeroYawRad)) / .2f, 0f, 1f) + Unit(v.AeroStall01), 0f, 1f);
        Volatile.Write(ref _airBits, BitConverter.SingleToInt32Bits(air));
        Volatile.Write(ref _gustDepthBits, BitConverter.SingleToInt32Bits(depth));
    }

    /// <summary>Thread de rendu : un échantillon stéréo.</summary>
    public void NextSample(out float left, out float right)
    {
        _view += (Read(ref _interiorBits) - _view) * _viewAlpha;
        _volume += (Read(ref _volumeBits) - _volume) * _viewAlpha;
        double view = _view;
        double center = (EngineBrake(view) + Buffet(view)) * .7071d;
        double v = _volume;
        left = right = (float)Soft(center * v);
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
