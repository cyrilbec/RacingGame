using System.Numerics;
using RacingGame.Physics.Configuration;

namespace RacingGame.Audio;

/// <summary>Studio event roles; the lowerCamel name is the key of the manifest <c>studioEvents</c> block.</summary>
public enum StudioRole : byte
{
    EngineExt, EngineInt, Limiter, GearExt, GearInt, BackfireExt, BackfireInt, Transmission, SkidExt, SkidInt, Wind,
    Turbo, Wheel, Bodywork, TractionControlExt, TractionControlInt
}

/// <summary>Per-frame Studio parameter values; every field already lies inside the bank's parameter bounds.</summary>
public struct StudioFrame
{
    public bool EngineActive;
    public float EngineRpmExt, EngineRpmInt, EngineThrottle01;
    public float TransmissionKmh, TransmissionThrottle01, WindKmh;
    public bool Limiter;
    /// <summary>0 = exterior view, 1 = interior view; smoothed so loops never restart on a camera switch.</summary>
    public float Interior01;
    public float VolumeExt, VolumeInt;
    /// <summary>Engine volume factor in [0.8, 1]: light fuel-cut flutter while the rev limiter acts, 1 otherwise.</summary>
    public float LimiterChop;
    public float Skid0, Skid1, Skid2, Skid3;
    /// <summary>Turbo event: boost in [0, 1], blow-off level in [0, 1] and seconds since the lift-off in [0, 10].</summary>
    public float Boost01, BlowOff01, BlowOffDecaySeconds;
    public float WheelKmh, Suspension01;
    public bool TractionControl;
    public bool SkidActive0, SkidActive1, SkidActive2, SkidActive3;
}

/// <summary>A one-shot Studio trigger decided from a discrete simulation event.</summary>
public readonly record struct StudioOneShot(StudioRole Role, float Throttle01, float State);

/// <summary>
/// Pure vehicle-state to FMOD Studio mapping (no FMOD, no allocation). Bounds come from the Porsche 992 GT3 R bank inventory
/// (<c>tools/fmod_bank_inspect</c>): engine rpms 0-20000 (ext) and 0-15000 (int), speeds in km/h; names and bounds are the defaults of <see cref="StudioParameterSet"/>, overridable by <c>audio.studioParameters</c>.
/// </summary>
public sealed class StudioAudioMapper
{
    public const float SkidOn = 0.04f, SkidOff = 0.015f;
    public const float ViewFadeSeconds = 0.08f;
    public const float LimiterChopHz = 10f;

    private readonly AudioProfile _profile;
    private float _interior;
    private float _throttle;
    private float _chopPhase, _chop = 1f;
    /// <summary>Traction control is heard below this torque share, and held for this long so a flickering intervention stays one sound.</summary>
    public const float TractionOn = .97f, TractionHoldSeconds = .12f;
    public const float BlowOffMaxSeconds = 10f;

    private float _blowOff, _blowOffAge = BlowOffMaxSeconds, _previousPedal, _previousBoost, _tractionHold;
    private readonly float[] _skid = new float[4];
    private readonly bool[] _skidOn = new bool[4];

    private readonly float _engineExtMaxRpm, _engineIntMaxRpm, _engineRpmScale, _transmissionMaxKmh, _windMaxKmh;

    /// <summary>Resolves the parameter bounds once; <see cref="Update"/> then allocates nothing.</summary>
    public StudioAudioMapper(AudioProfile profile)
    {
        _profile = profile;
        StudioParameterSet p = profile.StudioParameters;
        _engineExtMaxRpm = p.EngineExtMaxRpm;
        _engineIntMaxRpm = p.EngineIntMaxRpm;
        _engineRpmScale = p.EngineRpmScale;
        _transmissionMaxKmh = p.TransmissionMaxKmh;
        _windMaxKmh = p.WindMaxKmh;
    }

    public void Reset()
    {
        _interior = 0f;
        _throttle = 0f;
        _chopPhase = 0f;
        _chop = 1f;
        _blowOff = _previousPedal = _previousBoost = _tractionHold = 0f;
        _blowOffAge = BlowOffMaxSeconds;
        Array.Clear(_skid);
        Array.Clear(_skidOn);
    }

    public void Update(in AudioVehicleState v, in ConditionedAudioState c, float interiorTarget01, float dt, out StudioFrame f)
    {
        f = default;
        float step = dt > 0f && float.IsFinite(dt) ? Math.Min(dt / ViewFadeSeconds, 1f) : 1f;
        float target = float.IsFinite(interiorTarget01) ? Math.Clamp(interiorTarget01, 0f, 1f) : 0f;
        _interior += (target - _interior) * step;
        f.Interior01 = _interior;
        // Equal-power crossfade between the two variants.
        f.VolumeInt = MathF.Sin(_interior * MathF.PI * 0.5f);
        f.VolumeExt = MathF.Cos(_interior * MathF.PI * 0.5f);

        bool running = v.EngineRunningAvailable ? v.EngineRunning : v.Rpm > 1f;
        float rpm = Finite(v.Rpm) * _engineRpmScale;
        f.EngineActive = running;
        f.EngineRpmExt = Math.Clamp(rpm, 0f, _engineExtMaxRpm);
        f.EngineRpmInt = Math.Clamp(rpm, 0f, _engineIntMaxRpm);
        f.EngineThrottle01 = _throttle = Math.Clamp(Finite(c.EngineLoad01), 0f, 1f);
        f.Limiter = running && c.LimiterActive;
        // The bank's limiter event is silent under FMOD 2.04, so the limiter is a light flutter on the engine loops; the simulated cut and rpm bounce do the rest.
        if (dt > 0f && float.IsFinite(dt)) _chopPhase = (_chopPhase + dt * LimiterChopHz) % 1f;
        float chopTarget = f.Limiter ? 0.9f + 0.1f * MathF.Sin(_chopPhase * MathF.PI * 2f) : 1f;
        _chop += (chopTarget - _chop) * (f.Limiter ? 0.8f : step);
        f.LimiterChop = Math.Clamp(_chop, 0.8f, 1f);

        StudioParameterSet p = _profile.StudioParameters;
        float elapsed = dt > 0f && float.IsFinite(dt) ? dt : 0f;
        f.Boost01 = running ? Math.Clamp(Finite(v.BoostBar) / MathF.Max(.01f, p.TurboFullBoostBar), 0f, 1f) : 0f;
        float pedal = Math.Clamp(Finite(v.PedalThrottle01), 0f, 1f);
        _blowOffAge = Math.Min(BlowOffMaxSeconds, _blowOffAge + elapsed);
        if (pedal <= .1f && _previousPedal > .1f && _previousBoost > .2f) { _blowOff = _previousBoost; _blowOffAge = 0f; }
        else if (pedal > .1f || _blowOffAge >= BlowOffMaxSeconds) { _blowOff = 0f; _blowOffAge = BlowOffMaxSeconds; }
        _previousPedal = pedal;
        _previousBoost = f.Boost01;
        f.BlowOff01 = _blowOff;
        f.BlowOffDecaySeconds = _blowOffAge;
        f.Suspension01 = Math.Clamp(Finite(v.SuspensionSpeedMps) / MathF.Max(.01f, p.SuspensionFullSpeedMps), 0f, 1f);
        _tractionHold = running && v.TractionTorqueFraction < TractionOn ? TractionHoldSeconds : Math.Max(0f, _tractionHold - elapsed);
        f.TractionControl = _tractionHold > 0f;

        float speedKmh = Finite(v.VelocityMps.Length()) * 3.6f;
        f.WheelKmh = Math.Clamp(speedKmh, 0f, _windMaxKmh);
        f.TransmissionKmh = Math.Clamp(speedKmh, 0f, _transmissionMaxKmh);
        f.TransmissionThrottle01 = f.EngineThrottle01;
        f.WindKmh = Math.Clamp(speedKmh, 0f, _windMaxKmh);

        f.Skid0 = Skid(0, v.FrontLeft, step, out bool on0);
        f.SkidActive0 = on0;
        f.Skid1 = Skid(1, v.FrontRight, step, out bool on1);
        f.SkidActive1 = on1;
        f.Skid2 = Skid(2, v.RearLeft, step, out bool on2);
        f.SkidActive2 = on2;
        f.Skid3 = Skid(3, v.RearRight, step, out bool on3);
        f.SkidActive3 = on3;
    }

    /// <summary>
    /// Squeal loudness in [0,1]. A tyre squeals when its tread slides over the road: the level rises with the brush saturation beyond
    /// the compound's onset (<see cref="AudioProfile.TireSqueal"/>) and with the sliding speed, in proportion to the wheel load and to
    /// the paved share of the contact patch. A tyre that still holds (saturation below the onset) is silent whatever the grip it uses.
    /// </summary>
    public float RawSkid(AudioWheelState w) => RawSkid(_profile, w);

    /// <inheritdoc cref="RawSkid(AudioWheelState)"/>
    public static float RawSkid(AudioProfile profile, AudioWheelState w)
    {
        if (!w.Available || !w.HasContact || w.NormalLoadNewtons < profile.MinTireLoadNewtons) return 0f;
        TireSquealSpecs squeal = profile.TireSqueal;
        float raw = Ramp(w.Saturation, squeal.OnsetSaturation, squeal.FullSaturation) *
            Ramp(w.SlideSpeedMps, squeal.OnsetSlideSpeedMps, squeal.FullSlideSpeedMps) *
            Math.Clamp(w.NormalLoadNewtons / Math.Max(1f, profile.TireReferenceLoadNewtons), 0f, 1f) * w.Paved01;
        // The squeal fades on a wet patch (water film between rubber and road); a dry patch leaves it untouched.
        float wet = w.Wet01;
        return wet > 0f ? raw * (1f - Math.Clamp(profile.WetSquealAttenuation, 0f, 1f) * wet) : raw;
    }

    private static float Ramp(float value, float from, float to) => float.IsFinite(value) ? Math.Clamp((value - from) / Math.Max(1e-3f, to - from), 0f, 1f) : 0f;

    private float Skid(int i, AudioWheelState w, float step, out bool active)
    {
        float raw = RawSkid(w);
        _skid[i] += (raw - _skid[i]) * step;
        // Hysteresis keeps the loop from chattering around the threshold.
        _skidOn[i] = _skidOn[i] ? _skid[i] > SkidOff : _skid[i] > SkidOn;
        active = _skidOn[i];
        return _skid[i];
    }

    /// <summary>Maps a discrete event to its Studio one-shot, or false when no Studio event plays it.</summary>
    public bool TryMap(in AudioDiscreteEvent e, out StudioOneShot shot)
    {
        bool interior = _interior > 0.5f;
        switch (e.Kind)
        {
            case AudioEventKind.GearShift:
                StudioParameterSet states = _profile.StudioParameters;
                shot = new(interior ? StudioRole.GearInt : StudioRole.GearExt, 0f, e.Downshift ? states.GearDownState : states.GearUpState);
                return true;
            case AudioEventKind.Backfire:
                shot = new(interior ? StudioRole.BackfireInt : StudioRole.BackfireExt, _throttle, 0f);
                return true;
            default:
                shot = default;
                return false;
        }
    }

    private static float Finite(float x) => float.IsFinite(x) ? x : 0f;
}
