using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private const float RpmPerRadPerSecond = 60f / (2f * MathF.PI);
    private static readonly EngineDynamicsSpecs DefaultEngineDynamics = new();
    private EngineDynamicsSpecs _engineDynamics = DefaultEngineDynamics;
    private EngineLimiterSpecs _engineLimiter;
    private bool _engineRunning;
    private float _turboBoostAbsoluteBar;
    private float _limiterCutTimeRemaining;
    private float _limiterRecoveryElapsed;
    private EngineLimiterState _limiterState;
    private float _backfireCooldown;
    private float _starterTimeRemaining;
    private double _idleCombustionPhase;
    private EngineTelemetry _engineTelemetry;

    private void ResetEngine()
    {
        _engineRpm = _specs.EngineIdleRpm;
        _engineRunning = _configured;
        _turboBoostAbsoluteBar = 1f;
        _limiterCutTimeRemaining = _limiterRecoveryElapsed = _backfireCooldown = _starterTimeRemaining = 0f;
        _limiterState = EngineLimiterState.Ready;
        _idleCombustionPhase = 0d;
        _engineTelemetry = new(_engineRunning, _limiterState, CombustionCutCause.None, 0f, 0f, 0f, 1f, false);
    }

    private float UpdateEngineCombustion(float dt, float shiftScale, float blip)
    {
        float throttle = blip >= 0f ? blip : ShapedThrottle(_inputs.Throttle) * _tractionTorqueFraction * _systems.PitCap;
        bool antiLag = _engineRunning && _specs.Turbo.AntiLagEnabled && _inputs.AntiLagEnabled &&
            throttle <= 0.05f && _inputs.Handbrake < 0.1f && _engineRpm > _specs.EngineIdleRpm * 1.2f;
        UpdateTurbo(dt, throttle, antiLag);

        float limiterScale = UpdateLimiter(dt);
        CombustionCutCause cut = CombustionCutCause.None;
        if (limiterScale < 1f) cut |= CombustionCutCause.Limiter;
        if (shiftScale < 1f) cut |= CombustionCutCause.Shift;
        if (!_engineRunning) cut |= CombustionCutCause.EngineStopped;
        if (!HasFuel) cut |= CombustionCutCause.FuelStarvation;
        float combustionScale = _engineRunning && HasFuel ? MathF.Min(limiterScale, shiftScale) : 0f;

        float speedFraction = Unit((_engineRpm - _specs.EngineIdleRpm) /
            (_specs.EngineRedlineRpm - _specs.EngineIdleRpm));
        float normalDrag = _engineDynamics.EngineBrakeNmAtIdle +
            (_engineDynamics.EngineBrakeNmAtRedline - _engineDynamics.EngineBrakeNmAtIdle) * speedFraction;
        float drag = normalDrag * Unit(_engineRpm / MathF.Max(100f, _engineDynamics.StallRpm));
        if (antiLag && combustionScale > 0f)
        {
            drag *= 1f - (1f - _specs.Turbo.AntiLagEngineBrakingScale) * combustionScale;
            _backfireCooldown -= dt;
            if (_backfireCooldown <= 0f && _turboBoostAbsoluteBar > 1.15f)
            {
                _backfireTriggered = true;
                _backfireCooldown = 0.08f;
            }
        }
        else _backfireCooldown = 0f;

        float maxBoost = MathF.Max(1f, _specs.Turbo.MaximumBoostAbsoluteBar);
        EngineMapSpecs? map = EngineMap;
        float availableNetTorque = EvaluateTorque(_engineRpm) *
            Math.Clamp(_turboBoostAbsoluteBar / maxBoost, 0.45f, 1f) * (map?.TorqueScale ?? 1f);
        float speed = _engineRpm / RpmPerRadPerSecond;
        if (_specs.Turbo.MaximumPowerKw > 0f && speed > 0f)
            availableNetTorque = MathF.Min(availableNetTorque, 1000f * _specs.Turbo.MaximumPowerKw / speed);
        float load = MathF.Pow(throttle, _engineDynamics.ThrottleExponent * (map?.ThrottleExponentScale ?? 1f));
        float dragCompensation = Unit(throttle * 4f);
        float idle = (1f - dragCompensation) * Math.Clamp(
            normalDrag + (_specs.EngineIdleRpm - _engineRpm) * 0.65f, 0f, _engineDynamics.IdleControlTorqueNm);
        // The map is net brake torque. Opening the throttle progressively offsets pumping losses
        // before requesting useful torque, while closed throttle above idle retains engine braking.
        float requestedTorque = load * availableNetTorque + dragCompensation * normalDrag + idle;
        float appliedTorque = requestedTorque * combustionScale;
        if (_engineRunning && combustionScale >= 0.999f && _specs.IdleCombustionFluctuation is { } fluctuation)
        {
            float fade = Unit(1f - MathF.Abs(_engineRpm - _specs.EngineIdleRpm) / 500f);
            fade = fade * fade * (3f - 2f * fade);
            if (fade > 0f)
            {
                double turns = _idleCombustionPhase / (2d * Math.PI);
                double cycle = Math.Floor(turns);
                float cycleFactor = MathF.Sin((float)(cycle * 2.399963229728653d));
                float periodic = (float)Math.Sin(_idleCombustionPhase);
                float modulation = fluctuation.PeriodicAmplitudeFraction * periodic *
                    (1f + fluctuation.CycleVariabilityFraction * cycleFactor);
                appliedTorque *= 1f + fade * modulation;
            }
        }
        if (_specs.IdleCombustionFluctuation is { } phaseSpec)
        {
            _idleCombustionPhase += _engineRpm / 60d * phaseSpec.EventsPerRevolution * (2d * Math.PI) * dt;
        }
        bool safeToStart = !_engineRunning && (_engagedGear == 0 || _inputs.Clutch >= 0.90f);
        if (!safeToStart) _starterTimeRemaining = 0f;
        else if (_inputs.RestartEngine) _starterTimeRemaining = 0.65f;
        bool starterEngaged = _starterTimeRemaining > 0f;
        if (starterEngaged) _starterTimeRemaining -= dt;
        float starterTorque = starterEngaged
            ? drag + _engineDynamics.InertiaKgM2 * (_specs.EngineIdleRpm / RpmPerRadPerSecond) / 0.24f
            : 0f;
        float netTorque = appliedTorque - drag + starterTorque;
        _engineTelemetry = new(_engineRunning, _limiterState, cut, requestedTorque, appliedTorque,
            netTorque, _turboBoostAbsoluteBar, false);
        return netTorque;
    }

    private float UpdateLimiter(float dt)
    {
        if (_engineRpm >= _engineLimiter.CutRpm && _limiterState != EngineLimiterState.Cut)
        {
            _limiterState = EngineLimiterState.Cut;
            _limiterCutTimeRemaining = _engineLimiter.MinimumCutSeconds;
        }
        if (_limiterState == EngineLimiterState.Cut)
        {
            if (_limiterCutTimeRemaining > 0f || _engineRpm > _engineLimiter.ResumeRpm)
            {
                _limiterCutTimeRemaining -= dt;
                return 0f;
            }
            _limiterState = EngineLimiterState.Recovering;
            _limiterRecoveryElapsed = 0f;
        }

        float progressive = 1f - EngineLimiterSpecs.ProgressiveReduction * Unit((_engineRpm - _engineLimiter.SoftRpm) /
            (_engineLimiter.CutRpm - _engineLimiter.SoftRpm));
        if (_limiterState == EngineLimiterState.Recovering)
        {
            _limiterRecoveryElapsed += dt;
            if (_limiterRecoveryElapsed < _engineLimiter.RecoverySeconds)
                return MathF.Min(progressive, _limiterRecoveryElapsed / _engineLimiter.RecoverySeconds);
        }
        _limiterState = progressive < 1f ? EngineLimiterState.Limiting : EngineLimiterState.Ready;
        return progressive;
    }

    private void UpdateTurbo(float dt, float throttle, bool antiLag)
    {
        TurboEngineSpecs turbo = _specs.Turbo;
        if (turbo.MaximumBoostAbsoluteBar <= 1f) return;

        float start = turbo.BoostStartRpm > 0f ? turbo.BoostStartRpm : _specs.EngineIdleRpm * 0.90f;
        float full = turbo.FullBoostRpm > 0f ? turbo.FullBoostRpm : _specs.EngineRedlineRpm * 0.50f;
        float spoolSpeed = Unit((_engineRpm - start) / MathF.Max(100f, full - start));
        float boostLoad = MathF.Pow(throttle, 0.75f);
        float demand = spoolSpeed * boostLoad;
        if (antiLag) demand = MathF.Max(demand, turbo.AntiLagBoostRetentionPercent * spoolSpeed);

        if (turbo.RestrictorDiameterMm > 0f)
        {
            float onset = turbo.RestrictorStartRpm > 0f ? turbo.RestrictorStartRpm : full * 1.35f;
            float loss = turbo.RestrictorLossAtRedline > 0f ? turbo.RestrictorLossAtRedline : 0.08f;
            float restrictedFlow = Unit((_engineRpm - onset) / MathF.Max(100f, _specs.EngineRedlineRpm - onset));
            float referenceAreaRatio = 34f / turbo.RestrictorDiameterMm;
            demand *= 1f - MathF.Min(0.65f, loss * referenceAreaRatio * referenceAreaRatio) * restrictedFlow * restrictedFlow;
        }
        float target = 1f + (turbo.MaximumBoostAbsoluteBar - 1f) * demand;
        float rise = MathF.Max(0.05f, turbo.TurboSpoolTimeSeconds) * (1.5f - 0.5f * spoolSpeed) *
            (1.20f - 0.20f * boostLoad);
        float fall = (turbo.BoostFallTimeSeconds > 0f ? turbo.BoostFallTimeSeconds : rise * 0.60f) *
            (1.15f - 0.25f * spoolSpeed + 0.10f * boostLoad);
        float timeConstant = target > _turboBoostAbsoluteBar ? rise : MathF.Max(0.025f, fall);
        _turboBoostAbsoluteBar += (target - _turboBoostAbsoluteBar) * (1f - MathF.Exp(-dt / timeConstant));
    }

    private void CompleteEngineStep()
    {
        // This numerical bound is independent of the combustion limiter and allows wheel-driven overrev.
        _engineRpm = Math.Clamp(_engineRpm, 0f, MathF.Max(30000f, _engineLimiter.CutRpm * 4f));
        float stallRpm = MathF.Min(_engineDynamics.StallRpm, _specs.EngineIdleRpm * 0.7f);
        if (_engineRunning && _engineRpm < stallRpm)
            _engineRunning = false;
        else if (!_engineRunning && _engineRpm >= _specs.EngineIdleRpm * 0.73f && HasFuel)
            _engineRunning = true;
        if (_engineRunning && !HasFuel)
            _engineRunning = false;
        _engineTelemetry = _engineTelemetry with
        {
            Running = _engineRunning,
            MechanicalOverrev = _engineRpm > _engineLimiter.CutRpm * 1.01f &&
                ReadDrivetrainTelemetry().ClutchTorqueNm < 0f
        };
    }
}
