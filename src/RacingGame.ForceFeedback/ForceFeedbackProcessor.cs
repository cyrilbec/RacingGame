using System.Diagnostics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.ForceFeedback;

/// <summary>Owns the filter and output lifecycle on one worker. The gain setter is thread-safe.</summary>
public sealed class ForceFeedbackProcessor
{
    /// <summary>Largest wheel speed taken into account by the simulated damping and inertia, in rad/s.</summary>
    public const float MaxWheelSpeedRadPerSecond = 40f;
    /// <summary>Cutoff of the derivative used by the low band lead, in hertz.</summary>
    public const float LeadSmoothingHertz = 20f;
    /// <summary>The lead may add at most this fraction of the low band plus <see cref="LeadLimitNm"/>.</summary>
    public const float LeadLimitFraction = 0.05f;
    public const float LeadLimitNm = 4f;
    /// <summary>Largest wheel acceleration taken into account by the simulated inertia, in rad/s².</summary>
    public const float MaxWheelAccelerationRadPerSecond2 = 300f;
    /// <summary>Wheel speed at which the Coulomb friction reaches 76 % of its value (tanh), in rad/s: no chatter around zero.</summary>
    public const float FrictionSpeedRadPerSecond = 0.05f;
    private readonly ForceFeedbackSettings _settings;
    private readonly SimulationRate _rate;
    private readonly long _maxAgeTicks;
    private int _gainPercent;
    private float _appliedGain;
    private float _filtered;
    private float _high;
    private float _abs;
    private float _angle, _omega, _alpha;
    private bool _angleValid;
    private float _effects, _system;
    private readonly SteeringSystemSpecs? _systemSpecs;
    private float _lowPrevious, _lowRate, _lead;
    private SteeringTorqueSample _last;
    private long _attempt;
    private long _lastUpdate = -1;
    private long _resumeAfterTick;
    private long _missed;
    private bool _effectMayBeActive;

    /// <param name="system">
    /// Steering mechanics of the loaded vehicle (<c>physics.steering.system</c>), transmitted by the session. Null: no mechanics and the
    /// rack stop of <see cref="ForceFeedbackSettings"/> (<c>SoftLock*</c>).
    /// </param>
    public ForceFeedbackProcessor(ForceFeedbackSettings settings, int globalGainPercent = 100, SimulationRate rate = default,
        SteeringSystemSpecs? system = null)
    {
        settings.Validate();
        _settings = settings;
        _systemSpecs = system;
        _rate = rate.FrequencyHz == 0 ? new(SimulationRate.DefaultFrequencyHz) : rate;
        _maxAgeTicks = (long)(settings.MaxSampleAgeSeconds * Stopwatch.Frequency);
        GlobalGainPercent = globalGainPercent;
    }

    public int GlobalGainPercent
    {
        get => Volatile.Read(ref _gainPercent);
        set => Volatile.Write(ref _gainPercent, Math.Clamp(value, 0, 100));
    }

    /// <param name="candidate">Newest publication, or null when the producer has not advanced.</param>
    /// <param name="permitSend">Optional final check for a reset or stop concurrent with processing.</param>
    public ForceFeedbackTelemetry Update(SteeringTorqueSample? candidate, long attempt, bool running, long now,
        IForceFeedbackOutput output, bool focused = true, Func<long, bool>? permitSend = null)
    {
        bool attemptChanged = attempt != _attempt;
        bool reset = attemptChanged && _attempt != 0;
        if (attemptChanged)
        {
            Neutralize(output);
            _last = default;
            _filtered = 0f;
            _high = 0f;
            _abs = 0f;
            _effects = _system = 0f;
            _angleValid = false;
            _omega = _alpha = 0f;
            _lowPrevious = _lowRate = _lead = 0f;
            _resumeAfterTick = 0;
            _missed = 0;
            _attempt = attempt;
        }

        double elapsed = _lastUpdate < 0 ? _rate.StepSeconds * _rate.SubStepsPerBatch : ElapsedSeconds(now, _lastUpdate);
        _lastUpdate = now;
        if (candidate is { } sample && sample.Attempt == attempt && sample.Tick > _last.Tick)
            Accept(in sample);

        long age = _last.Tick == 0 ? -1 : now - _last.Timestamp;
        bool fresh = age >= 0 && age <= _maxAgeTicks;
        bool valid = fresh && _last.IsValid && float.IsFinite(_last.SteeringWheelTorqueNm);
        float? sampleAgeMs = age < 0 ? null : (float)(age * (1000d / Stopwatch.Frequency));
        ForceFeedbackStatus availability = output.Status;
        ForceFeedbackStatus status = !running ? ForceFeedbackStatus.SessionStopped
            : !focused || availability == ForceFeedbackStatus.Unfocused ? ForceFeedbackStatus.Unfocused
            : reset ? ForceFeedbackStatus.Resetting
            : availability != ForceFeedbackStatus.Ready ? availability
            : _last.Tick == 0 ? ForceFeedbackStatus.Resetting
            : !fresh ? ForceFeedbackStatus.Stale
            : !valid ? ForceFeedbackStatus.NoTorque
            : ForceFeedbackStatus.Ready;

        int gainPercent = GlobalGainPercent;
        float targetGain = gainPercent * 0.01f;
        // Slew on an available actuator. An inactive output can preview the selected gain.
        if (gainPercent == 0)
            _appliedGain = 0f;
        else if (status == ForceFeedbackStatus.Ready)
        {
            float change = _settings.GainRampSeconds > 0f ? (float)elapsed / _settings.GainRampSeconds : 1f;
            _appliedGain += Math.Clamp(targetGain - _appliedGain, -change, change);
        }

        float gain = status == ForceFeedbackStatus.Ready ? _appliedGain : targetGain;
        float? raw = valid ? _last.SteeringWheelTorqueNm : null;
        float? filtered = valid ? _filtered : null;
        // The soft lock holds the wheel at the vehicle lock whatever the global force: it bypasses the gain and the
        // filter, and only the output ceiling bounds it.
        float rackStopRamp = _systemSpecs?.RackStopRampRadians ?? _settings.SoftLockRampRadians;
        float rackStopDamping = _systemSpecs?.RackStopDampingNmsPerRad ?? _settings.SoftLockDampingNmsPerRad;
        float softLock = valid
            ? (_settings.SoftLockTorqueNm(_last.SteeringLockExcessRad, rackStopRamp)
                - (_last.SteeringLockExcessRad == 0f ? 0f : rackStopDamping * _omega)) * _settings.Sign
            : 0f;
        // Two bands, each with its gain, scaled by the steering weight; the simulated damping, inertia and friction and the
        // steering mechanics of the vehicle are physical N·m added after the weight. Nothing is compressed.
        float? mixed = valid ? (filtered * _settings.LowBandGain + _high * _settings.HighBandGain) * _settings.NominalGain + _effects
            + _settings.SteeringSystemGain * _system + _settings.AbsGain * _abs : null;
        float? beforeLimit = mixed * (_settings.Sign * gain) + softLock;
        float? processed = beforeLimit is { } requested
            ? Math.Clamp(requested, -_settings.CeilingNm, _settings.CeilingNm) : null;
        bool saturated = beforeLimit is { } unclipped && MathF.Abs(unclipped) > _settings.CeilingNm;
        float? sent = null;

        if (status == ForceFeedbackStatus.Ready && gainPercent == 0)
            status = ForceFeedbackStatus.ZeroGain;
        if (status == ForceFeedbackStatus.Ready && _last.Tick <= _resumeAfterTick)
            status = ForceFeedbackStatus.Resetting;
        if (status == ForceFeedbackStatus.Ready && permitSend?.Invoke(attempt) == false)
            status = ForceFeedbackStatus.Resetting;
        if (status == ForceFeedbackStatus.Ready && GlobalGainPercent == 0)
            status = ForceFeedbackStatus.ZeroGain;

        if (status == ForceFeedbackStatus.Ready)
        {
            float command = Math.Clamp(processed!.Value / _settings.ReferenceTorqueNm,
                -_settings.OutputLimit, _settings.OutputLimit);
            _effectMayBeActive = true;
            bool accepted = output.TrySend(command);
            if (accepted && (permitSend?.Invoke(attempt) == false || GlobalGainPercent == 0))
            {
                status = GlobalGainPercent == 0 ? ForceFeedbackStatus.ZeroGain : ForceFeedbackStatus.Resetting;
                _appliedGain = 0f;
                _resumeAfterTick = _last.Tick;
                Neutralize(output);
            }
            else if (accepted)
            {
                sent = output.LastSentNormalized ?? command;
                status = output.IsSimulated ? ForceFeedbackStatus.Simulated : ForceFeedbackStatus.Active;
            }
            else
            {
                status = output.Status is ForceFeedbackStatus.Ready ? ForceFeedbackStatus.OutputFault : output.Status;
                _resumeAfterTick = _last.Tick;
                Neutralize(output);
            }
        }
        else
        {
            if (status != ForceFeedbackStatus.ZeroGain)
            {
                _resumeAfterTick = _last.Tick;
                _appliedGain = 0f;
            }
            Neutralize(output);
        }

        float? measured = status == ForceFeedbackStatus.Active && output.MeasuredTorqueNm is { } torque
            && float.IsFinite(torque) ? torque : null;
        return new ForceFeedbackTelemetry(now, attempt, _last.Tick, raw, filtered, beforeLimit, processed, sent,
            saturated, gain, status, _missed, sampleAgeMs, measured)
        {
            LowBandNm = valid ? _filtered : null, HighBandNm = valid ? _high : null,
            EffectsNm = valid ? _effects : null, SteeringSystemNm = valid ? _system : null, WheelSpeedRadPerSecond = valid ? _omega : null
        };
    }

    public ForceFeedbackTelemetry Stop(long now, IForceFeedbackOutput output)
    {
        Neutralize(output);
        _resumeAfterTick = _last.Tick;
        _appliedGain = 0f;
        return new ForceFeedbackTelemetry(now, _attempt, _last.Tick, null, null, null, null, null,
            false, 0f, ForceFeedbackStatus.SessionStopped, _missed, null);
    }

    private void Accept(in SteeringTorqueSample sample)
    {
        if (_last.Tick != 0) _missed += Math.Max(0, (sample.Tick - _last.Tick) / _rate.SubStepsPerBatch - 1);
        double elapsed = _last.Tick == 0 ? _rate.StepSeconds * _rate.SubStepsPerBatch : ElapsedSeconds(sample.Timestamp, _last.Timestamp);
        bool filterWarm = _last.IsValid && elapsed <= _settings.MaxSampleAgeSeconds;
        long previousTick = _last.Tick;
        _last = sample;
        if (!sample.IsValid || !float.IsFinite(sample.SteeringWheelTorqueNm))
        {
            _filtered = 0f;
            _high = 0f;
            _effects = _system = 0f;
            _angleValid = false;
            return;
        }

        float low, high;
        if (sample.HasComponents)
        {
            low = _settings.AlignmentGain * sample.AlignmentNm + _settings.FrontSaturationGain * sample.FrontSaturationNm
                + _settings.RearSlipGain * sample.RearSlipNm;
            high = _settings.RoadGain * sample.RoadNm + _settings.LongitudinalSlipGain * sample.LongitudinalSlipNm;
        }
        else
        {
            low = sample.SteeringWheelTorqueNm;
            high = 0f;
        }
        if (_settings.LowBandLeadSeconds > 0f && sample.HasComponents && previousTick != 0 && filterWarm)
        {
            // Lead: low + T·d(low)/dt with the derivative smoothed at 20 Hz, so that a step is not amplified into a spike.
            float step = (float)(_rate.StepSeconds * Math.Max(1, sample.Tick - previousTick));
            _lowRate += ((low - _lowPrevious) / step - _lowRate) * (1f - MathF.Exp(-2f * MathF.PI * LeadSmoothingHertz * step));
            // Bounded: a sudden load change must not be amplified into a spike.
            float bound = LeadLimitFraction * MathF.Abs(low) + LeadLimitNm;
            _lead = Math.Clamp(_settings.LowBandLeadSeconds * _lowRate, -bound, bound);
            low += _lead;
        }
        else _lowRate = _lead = 0f;
        _lowPrevious = sample.HasComponents ? low - _lead : low;
        float alpha = _settings.FilterHertz > 0f && filterWarm
            ? 1f - MathF.Exp(-2f * MathF.PI * _settings.FilterHertz * (float)elapsed) : 1f;
        _filtered = float.Lerp(_filtered, low, alpha);
        _high = high;
        _abs = sample.HasComponents ? sample.AbsNm : 0f;
        UpdateSimulatedEffects(in sample, previousTick);
    }

    /// <summary>Damping, inertia and friction from the wheel speed derived at the sample rate, then filtered.</summary>
    private void UpdateSimulatedEffects(in SteeringTorqueSample sample, long previousTick)
    {
        double dt = _rate.StepSeconds * Math.Max(1, sample.Tick - previousTick);
        float angle = sample.SteeringWheelAngleRad;
        if (!_angleValid || previousTick == 0 || dt > _settings.MaxSampleAgeSeconds || !float.IsFinite(angle))
        {
            _angle = float.IsFinite(angle) ? angle : 0f;
            _angleValid = float.IsFinite(angle);
            _omega = _alpha = 0f;
            _effects = _system = 0f;
            return;
        }
        float step = (float)dt;
        float blend = 1f - MathF.Exp(-2f * MathF.PI * _settings.AngularVelocityFilterHertz * step);
        // A hand cannot turn the wheel faster than this: larger steps are input glitches (reset, device change).
        float rawOmega = Math.Clamp((angle - _angle) / step, -MaxWheelSpeedRadPerSecond, MaxWheelSpeedRadPerSecond);
        float previousOmega = _omega;
        _omega += (rawOmega - _omega) * blend;
        _alpha += (Math.Clamp((_omega - previousOmega) / step, -MaxWheelAccelerationRadPerSecond2, MaxWheelAccelerationRadPerSecond2) - _alpha) * blend;
        _angle = angle;

        float ratio = sample.SpeedMps / _settings.DampingBlendSpeedMps;
        float damping = _settings.DampingHighSpeedNmsPerRad
            + (_settings.DampingLowSpeedNmsPerRad - _settings.DampingHighSpeedNmsPerRad) / (1f + ratio * ratio);
        damping *= 1f - _settings.RearSlipDampingRelease * MathF.Min(1f, MathF.Abs(sample.RearSlipActivation01));
        float friction = _settings.FrictionNm * MathF.Tanh(_omega / FrictionSpeedRadPerSecond);
        _effects = -(damping * _omega + _settings.InertiaKgM2 * _alpha + friction);
        if (!float.IsFinite(_effects)) _effects = 0f;
        // Steering mechanics of the vehicle: viscous damping, Coulomb friction and inertia, opposed to the wheel motion.
        if (_systemSpecs is { } mechanics)
        {
            _system = -(mechanics.DampingNmsPerRad * _omega + mechanics.InertiaKgM2 * _alpha
                + mechanics.FrictionNm * MathF.Tanh(_omega / FrictionSpeedRadPerSecond));
            if (!float.IsFinite(_system)) _system = 0f;
        }
    }

    private void Neutralize(IForceFeedbackOutput output)
    {
        if (!_effectMayBeActive) return;
        output.StopForce();
        _effectMayBeActive = false;
    }

    private static double ElapsedSeconds(long later, long earlier) =>
        Math.Max(0d, (later - earlier) / (double)Stopwatch.Frequency);
}
