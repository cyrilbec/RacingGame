namespace RacingGame.Audio;

/// <summary>
/// Signal des vibreurs d'assise, séparé du son du jeu. Il vient des mêmes grandeurs physiques que <see cref="CabinVibrationSynth"/> :
/// forces de suspension de chaque roue (file à la cadence physique, passée dans une copie de <see cref="CabinVibrationSynth"/> réglée sur
/// une bande basse), régime moteur (grondement à la fréquence d'allumage repliée dans 25 à 90 Hz), blocage et patinage (niveau de
/// <see cref="HapticModel"/>) et chocs. Code managé pur, sans verrou ni allocation après construction : <see cref="SetLevels"/> depuis le
/// thread principal, <see cref="BeginBlock"/> puis <see cref="NextSample"/> depuis le seul thread de rendu du périphérique.
/// </summary>
/// <remarks>Rien n'a été essayé sur un vibreur réel : les fréquences et les gains sont des estimations à régler.</remarks>
public sealed class HapticSynth
{
    /// <summary>Gain des composantes non issues des forces de suspension, avant le gain de l'utilisateur.</summary>
    public const float EngineGain = .35f, SlipGain = .5f, ImpactGain = .7f;
    private const double TwoPi = 2d * Math.PI;
    private const double SlipToneHz = 38d, ImpactToneHz = 55d;

    private readonly CabinVibrationSynth _suspension;
    private readonly int _rate;
    private readonly double _levelAlpha, _slipLowAlpha;
    private int _engineBits, _slipBits, _impactBits, _engineHzBits, _gainBits = BitConverter.SingleToInt32Bits(1f);
    private double _engine, _slip, _impact, _enginePhase, _slipPhase, _impactPhase, _slipLow, _gain = 1d;
    private uint _rng = 0xB5297A4Du;

    /// <summary>Spécification de la bande tactile : bandes basses, passe-bas à 140 Hz, gain par newton repris de la voiture quand elle en a un.</summary>
    public static CabinVibrationSpec SpecFor(CabinVibrationSpec? vehicle) => new(
        vehicle?.GainPerNewton ?? CabinVibrationSpec.DefaultGainPerNewton, vehicle?.HighPassHz ?? RacingGame.Session.CabinVibrationFilter.DefaultHighPassHz,
        [new(35f, 2.5f, 1f), new(70f, 3f, .8f), new(110f, 3f, .5f)], .8f, vehicle?.LatencyMilliseconds ?? CabinVibrationSpec.DefaultLatencyMilliseconds,
        CabinVibrationSpec.DefaultFadeSeconds, 140f, 1f, .8f);

    public HapticSynth(CabinVibrationSpec? vehicleSpec, int outputRateHz)
    {
        if (outputRateHz is < 8000 or > 192000) throw new ArgumentOutOfRangeException(nameof(outputRateHz));
        _rate = outputRateHz;
        _suspension = new CabinVibrationSynth(SpecFor(vehicleSpec), outputRateHz);
        _suspension.SetViewGain(1f);
        _levelAlpha = 1d - Math.Exp(-1d / (.01d * outputRateHz));
        _slipLowAlpha = 1d - Math.Exp(-TwoPi * 70d / outputRateHz);
    }

    /// <summary>Le canal des suspensions : connecte la file physique, relance à un nouvel essai.</summary>
    public CabinVibrationSynth Suspension => _suspension;

    /// <summary>Gain linéaire de l'utilisateur, de 0 à 4.</summary>
    public void SetGain(float gain) =>
        Volatile.Write(ref _gainBits, BitConverter.SingleToInt32Bits(float.IsFinite(gain) ? Math.Clamp(gain, 0f, 4f) : 0f));

    public void SetLevels(in HapticLevels levels, float engineHz)
    {
        Volatile.Write(ref _engineBits, BitConverter.SingleToInt32Bits(levels.Engine));
        Volatile.Write(ref _slipBits, BitConverter.SingleToInt32Bits(levels.Slip));
        Volatile.Write(ref _impactBits, BitConverter.SingleToInt32Bits(levels.Impact));
        Volatile.Write(ref _engineHzBits, BitConverter.SingleToInt32Bits(float.IsFinite(engineHz) ? Math.Clamp(engineHz, HapticModel.EngineMinHz, HapticModel.EngineMaxHz) : HapticModel.EngineMinHz));
    }

    public void BeginBlock(int frames) => _suspension.BeginBlock(frames);

    public void NextSample(out float left, out float right)
    {
        _suspension.NextSample(out float l, out float r);
        _gain += (Read(ref _gainBits) - _gain) * _levelAlpha;
        _engine += (Read(ref _engineBits) - _engine) * _levelAlpha;
        _slip += (Read(ref _slipBits) - _slip) * _levelAlpha;
        _impact += (Read(ref _impactBits) - _impact) * _levelAlpha;
        double center = 0d;
        if (_engine > 1e-4d)
        {
            _enginePhase += Read(ref _engineHzBits) / _rate;
            _enginePhase -= Math.Floor(_enginePhase);
            center += EngineGain * _engine * (Math.Sin(TwoPi * _enginePhase) + .4d * Math.Sin(TwoPi * 2d * _enginePhase)) * .7d;
        }
        if (_slip > 1e-4d)
        {
            _slipPhase += SlipToneHz / _rate;
            _slipPhase -= Math.Floor(_slipPhase);
            _slipLow += _slipLowAlpha * (Noise() - _slipLow);
            center += SlipGain * _slip * (.6d * Math.Sin(TwoPi * _slipPhase) + 2.4d * _slipLow);
        }
        if (_impact > 1e-4d)
        {
            _impactPhase += ImpactToneHz / _rate;
            _impactPhase -= Math.Floor(_impactPhase);
            center += ImpactGain * _impact * Math.Sin(TwoPi * _impactPhase);
        }
        left = (float)Math.Tanh((l + center) * _gain);
        right = (float)Math.Tanh((r + center) * _gain);
    }

    private double Noise()
    {
        _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5;
        return _rng / (double)uint.MaxValue * 2d - 1d;
    }

    private static float Read(ref int bits) => BitConverter.Int32BitsToSingle(Volatile.Read(ref bits));
}
