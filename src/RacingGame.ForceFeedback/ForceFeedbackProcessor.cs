using System.Diagnostics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.ForceFeedback;

/// <summary>Owns the filter and output lifecycle on one worker. The gain setter is thread-safe.</summary>
public sealed class ForceFeedbackProcessor : IForceFeedbackProcessor
{
    /// <summary>Largest wheel speed taken into account by the steering mechanics of the vehicle, in rad/s.</summary>
    public const float MaxWheelSpeedRadPerSecond = 40f;
    /// <summary>Largest wheel acceleration taken into account by the simulated inertia, in rad/s².</summary>
    public const float MaxWheelAccelerationRadPerSecond2 = 300f;
    /// <summary>
    /// Pre-sliding travel of the dry friction, in rad: the friction torque builds up linearly over this rotation, then stays at its Coulomb
    /// value while the wheel slides (elastoplastic model, Prandtl; see Olsson et al., 1998, "Friction models and friction compensation").
    /// It is driven by the angle itself, never by a speed derived from a quantized angle, so a wheel at rest does not hunt around zero speed.
    /// </summary>
    public const float FrictionPreSlidingRadians = 0.02f;
    /// <summary>Cutoff of the filter on the wheel acceleration used by the simulated inertia, in Hz: a second derivative of a quantized angle is mostly sensor noise.</summary>
    public const float AccelerationFilterHertz = 10f;
    private ForceFeedbackSettings _settings;
    private readonly SimulationRate _rate;
    private readonly long _maxAgeTicks;
    private int _gainPercent;
    private float _appliedGain;
    private float _rackStopRampIn;
    private float _filtered;
    private float _detailLow;
    private float _angle, _omega, _omegaSlow, _alpha;
    private bool _angleValid;
    private long _angleReadAt;
    private float _system, _friction;
    private SteeringSystemSpecs? _systemSpecs;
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
        _rate = rate.FrequencyHz == 0 ? new(SimulationRate.ReferenceFrequencyHz) : rate;
        _maxAgeTicks = (long)(settings.MaxSampleAgeSeconds * Stopwatch.Frequency);
        GlobalGainPercent = globalGainPercent;
    }

    public int GlobalGainPercent
    {
        get => Volatile.Read(ref _gainPercent);
        set => Volatile.Write(ref _gainPercent, Math.Clamp(value, 0, 100));
    }

    /// <summary>
    /// Replaces the gains and the steering mechanics without stopping the output (vehicle workshop). Same thread as <see cref="Update"/>;
    /// the sample age limit keeps its first value.
    /// </summary>
    public void Retune(ForceFeedbackSettings settings, SteeringSystemSpecs? system)
    {
        settings.Validate();
        (_settings, _systemSpecs) = (settings, system);
        if (system is null) _system = _friction = 0f;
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
            _detailLow = 0f;
            _system = _friction = 0f;
            _angleValid = false;
            _omega = _omegaSlow = _alpha = 0f;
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
        float change = _settings.GainRampSeconds > 0f ? (float)elapsed / _settings.GainRampSeconds : 1f;
        if (gainPercent == 0)
            _appliedGain = 0f;
        else if (status == ForceFeedbackStatus.Ready)
            _appliedGain += Math.Clamp(targetGain - _appliedGain, -change, change);
        // The rack stop comes in over the same time, whatever the global force: every interruption restarts it (Neutralize).
        if (status == ForceFeedbackStatus.Ready)
            _rackStopRampIn = MathF.Min(1f, _rackStopRampIn + change);

        float gain = status == ForceFeedbackStatus.Ready ? _appliedGain : targetGain;
        float? raw = valid ? _last.SteeringWheelTorqueNm : null;
        float? filtered = valid ? _filtered : null;
        // The soft lock holds the wheel at the vehicle lock whatever the global force: it bypasses the gain and the
        // filter, and only its ramp on resume and the output ceiling bound it.
        float rackStopRamp = _systemSpecs?.RackStopRampRadians ?? _settings.SoftLockRampRadians;
        float rackStopDamping = _systemSpecs?.RackStopDampingNmsPerRad ?? _settings.SoftLockDampingNmsPerRad;
        float rampIn = status == ForceFeedbackStatus.Ready ? _rackStopRampIn : 1f;
        float softLock = valid ? RackStopNm(rackStopRamp, rackStopDamping) * _settings.Sign * rampIn : 0f;
        // The physical torque components, each with its linear gain, scaled by the steering weight; the steering mechanics of the vehicle
        // (their own linear gain) are physical N·m added after the weight, so that a released wheel stays damped whatever the weight.
        // Nothing is compressed. All gains at 1 and no smoothing: setpoint = NominalGain x T + SteeringSystemNm.
        float? mixed = valid ? filtered * _settings.NominalGain + _settings.SteeringSystemGain * _system : null;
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
            SteeringSystemNm = valid ? _system : null, WheelSpeedRadPerSecond = valid ? _omega : null,
            LateralNm = valid ? (_last.HasComponents ? _last.LateralNm : _last.SteeringWheelTorqueNm) : null,
            VerticalNm = valid && _last.HasComponents ? _last.VerticalNm : null,
            LongitudinalNm = valid && _last.HasComponents ? _last.LongitudinalNm : null
        };
    }

    public ForceFeedbackTelemetry Stop(long now, IForceFeedbackOutput output)
    {
        Neutralize(output);
        _resumeAfterTick = _last.Tick;
        _appliedGain = 0f;
        // The next update may come long after (settings page open): its elapsed time must not finish the ramps at once.
        _lastUpdate = -1;
        return new ForceFeedbackTelemetry(now, _attempt, _last.Tick, null, null, null, null, null,
            false, 0f, ForceFeedbackStatus.SessionStopped, _missed, null);
    }

    /// <summary>
    /// Rack stop, in the solver's sign convention: the spring of the soft lock plus a damping that builds up with the penetration, so that
    /// reaching the stop gives no step. It never pulls towards the stop, whatever the speed of a returning wheel.
    /// </summary>
    private float RackStopNm(float rampRadians, float dampingNmsPerRad)
    {
        float excess = _last.SteeringLockExcessRad;
        float spring = _settings.SoftLockTorqueNm(excess, rampRadians);
        if (spring == 0f) return 0f;
        float total = spring - dampingNmsPerRad * MathF.Min(1f, MathF.Abs(excess) / rampRadians) * _omega;
        return excess > 0f ? MathF.Min(total, 0f) : MathF.Max(total, 0f);
    }

    private void Accept(in SteeringTorqueSample sample)
    {
        if (_last.Tick != 0) _missed += Math.Max(0, (sample.Tick - _last.Tick) / _rate.SubStepsPerBatch - sample.Batches);
        // Filter time = simulated time between the samples (ticks x step), as the steering mechanics: catch-up bursts of the real-time
        // loop publish samples close in wall time but a batch apart in simulated time. Only the freshness of the previous sample reads the wall clock.
        double elapsed = _last.Tick == 0 ? _rate.StepSeconds * _rate.SubStepsPerBatch : _rate.StepSeconds * Math.Max(1, sample.Tick - _last.Tick);
        bool filterWarm = _last.IsValid && (_last.Tick == 0 ? elapsed : ElapsedSeconds(sample.Timestamp, _last.Timestamp)) <= _settings.MaxSampleAgeSeconds;
        long previousTick = _last.Tick;
        _last = sample;
        if (!sample.IsValid || !float.IsFinite(sample.SteeringWheelTorqueNm))
        {
            _filtered = 0f;
            _detailLow = 0f;
            _system = _friction = 0f;
            _angleValid = false;
            return;
        }

        // Partition of the physical torque with one linear gain per component (a sample without components counts as lateral).
        float torque = sample.SteeringWheelTorqueNm;
        float mix = sample.HasComponents
            ? _settings.LateralGain * sample.LateralNm + _settings.VerticalGain * sample.VerticalNm
                + _settings.LongitudinalGain * sample.LongitudinalNm
            : _settings.LateralGain * torque;
        // Complementary bands of the physical torque: low (one-pole low-pass) + high (remainder) = T exactly. The detail gain amplifies
        // the high band only; at 1 the mix is unchanged.
        float detailAlpha = filterWarm
            ? 1f - MathF.Exp(-2f * MathF.PI * _settings.DetailCutoffHertz * (float)elapsed) : 1f;
        _detailLow = float.Lerp(_detailLow, torque, detailAlpha);
        mix += (_settings.DetailGain - 1f) * (torque - _detailLow);
        float alpha = _settings.FilterHertz > 0f && filterWarm
            ? 1f - MathF.Exp(-2f * MathF.PI * _settings.FilterHertz * (float)elapsed) : 1f;
        _filtered = float.Lerp(_filtered, mix, alpha);
        UpdateSteeringMechanics(in sample, previousTick);
    }

    /// <summary>Steering mechanics of the vehicle (inertia, friction, damping) from the wheel speed derived at the sample rate, then filtered.</summary>
    private void UpdateSteeringMechanics(in SteeringTorqueSample sample, long previousTick)
    {
        double dt = _rate.StepSeconds * Math.Max(1, sample.Tick - previousTick);
        // A dated reading of the wheel gives the time of the angle: an input held over several steps, or the mean angle of a window, does
        // not advance with the ticks.
        long readAt = sample.SteeringReadTimestamp;
        if (readAt != 0 && _angleReadAt != 0 && _angleValid)
        {
            // Same reading as before: nothing new about the wheel, the speed holds until the next one, unless the input stopped coming.
            if (readAt == _angleReadAt && sample.Timestamp - readAt <= _maxAgeTicks) return;
            if (readAt > _angleReadAt) dt = (readAt - _angleReadAt) / (double)Stopwatch.Frequency;
        }
        _angleReadAt = readAt;
        // Angle of the physical wheel: the published angle stops at the vehicle lock, the rotation beyond it comes apart.
        float angle = sample.SteeringWheelAngleRad + sample.SteeringLockExcessRad;
        if (!_angleValid || previousTick == 0 || dt > _settings.MaxSampleAgeSeconds || !float.IsFinite(angle))
        {
            _angle = float.IsFinite(angle) ? angle : 0f;
            _angleValid = float.IsFinite(angle);
            _omega = _omegaSlow = _alpha = 0f;
            _system = _friction = 0f;
            return;
        }
        float step = (float)dt;
        float blend = 1f - MathF.Exp(-2f * MathF.PI * _settings.AngularVelocityFilterHertz * step);
        // A hand cannot turn the wheel faster than this: larger steps are input glitches (reset, device change).
        float rawOmega = Math.Clamp((angle - _angle) / step, -MaxWheelSpeedRadPerSecond, MaxWheelSpeedRadPerSecond);
        float travel = rawOmega * step;
        _omega += (rawOmega - _omega) * blend;
        // The acceleration is the derivative of a speed filtered at the acceleration bandwidth: the quantization step of the angle gives a
        // speed jump of one step per sample, which a derivative at the bandwidth of the damping would amplify into a click of the inertia term.
        float accelerationBlend = 1f - MathF.Exp(-2f * MathF.PI * AccelerationFilterHertz * step);
        float previousSlow = _omegaSlow;
        _omegaSlow += (rawOmega - _omegaSlow) * accelerationBlend;
        _alpha += (Math.Clamp((_omegaSlow - previousSlow) / step, -MaxWheelAccelerationRadPerSecond2, MaxWheelAccelerationRadPerSecond2) - _alpha) * accelerationBlend;
        _angle = angle;

        // Steering mechanics of the vehicle: viscous damping and inertia opposed to the wheel motion, and dry friction as an elastoplastic
        // element (the torque follows the rotation up to the Coulomb value, so it holds the wheel at rest without switching on sensor noise).
        if (_systemSpecs is { } mechanics)
        {
            _friction = mechanics.FrictionNm > 0f
                ? Math.Clamp(_friction - mechanics.FrictionNm / FrictionPreSlidingRadians * travel, -mechanics.FrictionNm, mechanics.FrictionNm) : 0f;
            _system = _friction - (mechanics.DampingNmsPerRad * _omega + mechanics.InertiaKgM2 * _alpha);
            if (!float.IsFinite(_system)) _system = 0f;
        }
    }

    private void Neutralize(IForceFeedbackOutput output)
    {
        // A wheel already past the lock must not get the whole rack stop at once on resume.
        _rackStopRampIn = 0f;
        if (!_effectMayBeActive) return;
        output.StopForce();
        _effectMayBeActive = false;
    }

    private static double ElapsedSeconds(long later, long earlier) =>
        Math.Max(0d, (later - earlier) / (double)Stopwatch.Frequency);
}
