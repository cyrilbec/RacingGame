using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;

namespace RacingGame.Physics.Components.Drivetrain;

/// <summary>Spreads a total axle torque over the four wheels through the differentials (wheel side, owned by the solver).</summary>
internal delegate void WheelTorqueDistributor(float totalTorque, float frontDriveShare, float dt, Span<float> wheelDriveTorques);

/// <summary>Predicts the next wheel speeds for given drive torques, with brakes and tire resistance (wheel side, owned by the solver).</summary>
internal delegate void WheelSpeedPredictor(ReadOnlySpan<float> wheelDriveTorques, ReadOnlySpan<float> resistanceTorques,
    float dt, Span<float> nextSpeeds);

/// <summary>
/// Engine, gearbox and drivetrain: combustion, limiter, turbo, starter, clutch or torque converter and the coupling to the wheels.
/// Wheel speeds and inertia stay with the solver and are passed in; differentials and brakes are reached through the two delegates.
/// </summary>
internal sealed partial class PowertrainModel
{
    internal const float RpmPerRadPerSecond = 60f / (2f * MathF.PI);
    private static readonly EngineDynamicsSpecs DefaultEngineDynamics = new();
    private readonly WheelTorqueDistributor _distributeWheelTorque;
    private readonly WheelSpeedPredictor _predictWheelSpeeds;
    private EngineDynamicsSpecs _engineDynamics = DefaultEngineDynamics;
    private EngineLimiterSpecs _engineLimiter;
    private float _engineRpm;
    private bool _engineRunning, _engineSeized;
    private bool _backfireTriggered;
    private float _turboBoostAbsoluteBar;
    private float _limiterCutTimeRemaining;
    private float _limiterRecoveryElapsed;
    private EngineLimiterState _limiterState;
    private float _backfireCooldown;
    private float _starterTimeRemaining;
    /// <summary>Cylindres du moteur ; nul : couple moyen.</summary>
    private CylinderTorque? _cylinders;
    private EngineTelemetry _engineTelemetry;
    /// <summary>Couple indiqué demandé au dernier pas, en part du couple à pleine charge.</summary>
    private float _combustion01;
    /// <summary>Part of the full charge the cylinders burn, in [0, 1]; moves only with <see cref="EngineDynamicsSpecs.ChargeRecoverySeconds"/>.</summary>
    private float _charge = 1f;
    private PushToPassState? _pushToPass;
    private bool _previousPushToPassButton;
    private HybridSpecs? _hybrid;
    /// <summary>Vrai si le véhicule déclare des arbres élastiques.</summary>
    private bool _elastic;
    private double _hybridEnergyJoules;
    private float _hybridPowerKw;

    /// <summary>Push-to-pass quota and state (plan 112); null without an <c>engine.pushToPass</c> block.</summary>
    internal PushToPassState? PushToPass => _pushToPass;

    /// <summary>Stored hybrid energy (kJ); 0 without an <c>engine.hybrid</c> block.</summary>
    internal float HybridEnergyKj => (float)(_hybridEnergyJoules * 1e-3);

    /// <summary>Stored hybrid energy as a fraction of the capacity; 0 without an <c>engine.hybrid</c> block.</summary>
    internal float HybridEnergyFraction => _hybrid is { } h ? (float)(_hybridEnergyJoules / (h.StorageCapacityKj * 1e3d)) : 0f;

    /// <summary>Mechanical power of the electric motor (kW, positive when deploying); 0 without an <c>engine.hybrid</c> block.</summary>
    internal float HybridPowerKw => _hybridPowerKw;

    /// <summary>Push-to-pass and hybrid outputs of the last step; null without either block.</summary>
    internal PowertrainPresentation? Presentation => _pushToPass is null && _hybrid is null ? null : new PowertrainPresentation(
        _pushToPass is not null, _pushToPass?.Active ?? false, _hybrid is not null,
        (float)(_pushToPass?.RemainingSeconds ?? 0d), (float)(_pushToPass?.CooldownSeconds ?? 0d),
        HybridEnergyKj, HybridEnergyFraction, _hybridPowerKw);

    public PowertrainModel(WheelTorqueDistributor distributeWheelTorque, WheelSpeedPredictor predictWheelSpeeds)
    {
        _distributeWheelTorque = distributeWheelTorque;
        _predictWheelSpeeds = predictWheelSpeeds;
    }

    /// <summary>Throttle under which, above this multiple of the idle speed, the overrun cuts the fuel.</summary>
    private const float OverrunThrottle = .03f, OverrunIdleMultiple = 1.4f;
    /// <summary>Braking torque of a seized engine at <see cref="SeizedBrakingRpm"/> and above (N·m).</summary>
    private const float SeizedBrakingNm = 1500f;
    private const float SeizedBrakingRpm = 200f;

    public GearboxModel Gearbox { get; } = new();
    public float EngineRpm => _engineRpm;
    /// <summary>Rotational inertia of the crankshaft, flywheel and clutch drive plate (kg.m2).</summary>
    public float EngineInertiaKgM2 => _engineDynamics.InertiaKgM2;
    /// <summary>Angular acceleration of the crankshaft over the last drivetrain step (rad/s2); derived, rewritten every step.</summary>
    public float EngineAngularAcceleration { get; private set; }
    public bool EngineRunning => _engineRunning;
    public EngineLimiterSpecs Limiter => _engineLimiter;
    public EngineTelemetry Engine => _engineTelemetry;
    public DrivetrainTelemetry Drivetrain => _drivetrainTelemetry;
    /// <summary>True when the last substep fired an anti-lag backfire.</summary>
    public bool BackfireTriggered => _backfireTriggered;

    public static float EvaluateTorque(in VehicleSpecs specs, float rpm) => EngineTorqueMap.Sample(specs.EngineTorqueCurveNm, rpm);

    public void ConfigureEngine(in VehicleSpecs specs)
    {
        _engineDynamics = specs.EngineDynamics ?? DefaultEngineDynamics;
        _engineLimiter = specs.EngineLimiter ?? EngineLimiterSpecs.FromRedline(specs.EngineRedlineRpm);
        _pushToPass = specs.PushToPass is { } p ? new PushToPassState(p.TotalSeconds, p.MaximumActivationSeconds, p.CooldownSeconds) : null;
        _hybrid = specs.Hybrid;
        _elastic = specs.Driveshafts is not null;
        _cylinders = specs.EngineCylinders is { } cylinders ? new CylinderTorque(cylinders, cylinders.DisplacementLiters) : null;
    }

    public void ResetEngine(in VehicleSpecs specs, bool running)
    {
        _engineRpm = specs.EngineIdleRpm;
        _engineRunning = running;
        _engineSeized = false;
        _turboBoostAbsoluteBar = 1f;
        _limiterCutTimeRemaining = _limiterRecoveryElapsed = _backfireCooldown = _starterTimeRemaining = 0f;
        _limiterState = EngineLimiterState.Ready;
        _charge = 1f;
        _cylinders?.Reset();
        _pushToPass?.Reset();
        _previousPushToPassButton = false;
        _hybridEnergyJoules = _hybrid is { } hybrid ? hybrid.InitialChargeFraction * (double)hybrid.StorageCapacityKj * 1e3d : 0d;
        _hybridPowerKw = 0f;
        _engineTelemetry = new(_engineRunning, _limiterState, CombustionCutCause.None, 0f, 0f, 0f, 1f, false);
    }

    // The engine dynamics and the limiter specs are configuration (ConfigureEngine): not saved. The drivetrain follows (Drivetrain.cs).
    internal void Save(ref StateWriter w)
    {
        w.Write(_engineRpm); w.Write(_engineRunning); w.Write(_engineSeized); w.Write(_backfireTriggered);
        w.Write(_turboBoostAbsoluteBar); w.Write(_limiterCutTimeRemaining); w.Write(_limiterRecoveryElapsed);
        w.WriteStruct(_limiterState); w.Write(_backfireCooldown); w.Write(_starterTimeRemaining);
        w.WriteStruct(_engineTelemetry);
        // Plan 112 states are written only with their block: without one the saved bytes stay the historic ones.
        if (_pushToPass is { } pushToPass)
        {
            w.Write(_previousPushToPassButton);
            pushToPass.Save(ref w);
        }
        if (_cylinders is { } cylinders) { cylinders.Save(ref w); w.Write(_combustion01); }
        if (_hybrid is not null) { w.Write(_hybridEnergyJoules); w.Write(_hybridPowerKw); }
        if (_engineDynamics.ChargeRecoverySeconds > 0f) w.Write(_charge);
        Gearbox.Save(ref w);
        SaveDrivetrain(ref w);
    }

    internal void Load(ref StateReader r)
    {
        _engineRpm = r.ReadSingle(); _engineRunning = r.ReadBoolean(); _engineSeized = r.ReadBoolean(); _backfireTriggered = r.ReadBoolean();
        _turboBoostAbsoluteBar = r.ReadSingle(); _limiterCutTimeRemaining = r.ReadSingle(); _limiterRecoveryElapsed = r.ReadSingle();
        _limiterState = r.ReadStruct<EngineLimiterState>(); _backfireCooldown = r.ReadSingle(); _starterTimeRemaining = r.ReadSingle();
        _engineTelemetry = r.ReadStruct<EngineTelemetry>();
        if (_pushToPass is { } pushToPass)
        {
            _previousPushToPassButton = r.ReadBoolean();
            pushToPass.Load(ref r);
        }
        if (_cylinders is { } cylinders) { cylinders.Load(ref r); _combustion01 = r.ReadSingle(); }
        if (_hybrid is not null) { _hybridEnergyJoules = r.ReadDouble(); _hybridPowerKw = r.ReadSingle(); }
        if (_engineDynamics.ChargeRecoverySeconds > 0f) _charge = r.ReadSingle();
        Gearbox.Load(ref r);
        LoadDrivetrain(ref r);
    }

    /// <summary>Clears the per-substep backfire flag. Call once at the start of each integration substep.</summary>
    public void BeginSubstep() => _backfireTriggered = false;

    public float UpdateEngineCombustion(in VehicleSpecs specs, in DriverInputs inputs, float throttle, bool hasFuel,
        EngineMapSpecs? map, float dt, float shiftScale, float damageTorqueScale = 1f, bool seized = false)
    {
        // Seized engine: it stops and stays stopped until the reset.
        _engineSeized = seized;
        if (seized) _engineRunning = false;
        bool antiLag = _engineRunning && specs.Turbo.AntiLagEnabled && inputs.AntiLagEnabled &&
            throttle <= 0.05f && inputs.Handbrake < 0.1f && _engineRpm > specs.EngineIdleRpm * 1.2f;
        if (_pushToPass is not null)
        {
            _pushToPass.Update(inputs.PushToPass && !_previousPushToPassButton, dt);
            _previousPushToPassButton = inputs.PushToPass;
        }
        UpdateTurbo(in specs, dt, throttle, antiLag);

        float limiterScale = UpdateLimiter(dt);
        CombustionCutCause cut = CombustionCutCause.None;
        if (limiterScale < 1f) cut |= CombustionCutCause.Limiter;
        if (shiftScale < 1f) cut |= CombustionCutCause.Shift;
        if (!_engineRunning) cut |= CombustionCutCause.EngineStopped;
        if (!hasFuel) cut |= CombustionCutCause.FuelStarvation;
        float combustionScale = _engineRunning && hasFuel ? MathF.Min(limiterScale, shiftScale) : 0f;

        float speedFraction = Unit((_engineRpm - specs.EngineIdleRpm) /
            (specs.EngineRedlineRpm - specs.EngineIdleRpm));
        float normalDrag = _engineDynamics.EngineBrakeNmAtIdle +
            (_engineDynamics.EngineBrakeNmAtRedline - _engineDynamics.EngineBrakeNmAtIdle) * speedFraction;
        float drag = normalDrag * Unit(_engineRpm / MathF.Max(100f, _engineDynamics.StallRpm));
        if (antiLag && combustionScale > 0f)
        {
            drag *= 1f - (1f - specs.Turbo.AntiLagEngineBrakingScale) * combustionScale;
            _backfireCooldown -= dt;
            if (_backfireCooldown <= 0f && _turboBoostAbsoluteBar > 1.15f)
            {
                _backfireTriggered = true;
                _backfireCooldown = 0.08f;
            }
        }
        else _backfireCooldown = 0f;

        float maxBoost = MathF.Max(1f, specs.Turbo.MaximumBoostAbsoluteBar);
        // Wastegate mode (plan 112): the factor is p/p_ref; with friction it applies to T_e + T_f below.
        float boostFactor = specs.Wastegate is { } gate
            ? _turboBoostAbsoluteBar / gate.AbsoluteBar
            : Math.Clamp(_turboBoostAbsoluteBar / maxBoost, 0.45f, 1f);
        bool wastegateWithFriction = specs.Wastegate is not null && specs.EngineFriction is not null;
        float availableNetTorque = EvaluateTorque(in specs, _engineRpm) *
            (wastegateWithFriction ? 1f : boostFactor) * (map?.TorqueScale ?? 1f);
        float speed = _engineRpm / RpmPerRadPerSecond;
        if (specs.Turbo.MaximumPowerKw > 0f && speed > 0f)
            availableNetTorque = MathF.Min(availableNetTorque, 1000f * specs.Turbo.MaximumPowerKw / speed);
        availableNetTorque *= damageTorqueScale;
        float load = MathF.Pow(throttle, _engineDynamics.ThrottleExponent * (map?.ThrottleExponentScale ?? 1f));
        float dragCompensation = Unit(throttle * 4f);
        float requestedTorque, appliedTorque, fullTorque;
        if (specs.EngineFriction is { } friction)
        {
            // Friction mode (plan 112): T = load*T_i - T_f - (1-load)*T_p, T_i = T_e + T_f; replaces normalDrag and dragCompensation.
            float torquePerBar = EngineFriction.TorquePerBar(friction.DisplacementLiters) *
                Unit(_engineRpm / MathF.Max(100f, _engineDynamics.StallRpm));
            float fmep = EngineFriction.Fmep(friction.FmepConstantBar, friction.FmepPerPistonSpeedBar,
                friction.FmepPerPistonSpeedSquaredBar, friction.StrokeMm, _engineRpm);
            float frictionTorque = fmep * torquePerBar;
            float pumpingTorque = friction.PmepClosedThrottleBar * torquePerBar;
            if (wastegateWithFriction)
            {
                // T_i = (T_e + T_f)*p/p_ref ; the power ceiling bounds T_i - T_f.
                float indicated = EngineFriction.IndicatedTorque(
                    EvaluateTorque(in specs, _engineRpm) * (map?.TorqueScale ?? 1f) * damageTorqueScale, frictionTorque, boostFactor);
                availableNetTorque = indicated - frictionTorque;
                if (specs.Turbo.MaximumPowerKw > 0f && speed > 0f)
                    availableNetTorque = MathF.Min(availableNetTorque, 1000f * specs.Turbo.MaximumPowerKw / speed * damageTorqueScale);
            }
            float idleFriction = (1f - dragCompensation) * Math.Clamp(
                frictionTorque + pumpingTorque + (specs.EngineIdleRpm - _engineRpm) * 0.65f, 0f, _engineDynamics.IdleControlTorqueNm);
            requestedTorque = load * (availableNetTorque + frictionTorque) + idleFriction;
            fullTorque = availableNetTorque + frictionTorque;
            appliedTorque = requestedTorque * combustionScale;
            drag = EngineFriction.LossTorque(frictionTorque, pumpingTorque, combustionScale * load) *
                (antiLag && combustionScale > 0f ? 1f - (1f - specs.Turbo.AntiLagEngineBrakingScale) * combustionScale : 1f);
        }
        else
        {
            float idle = (1f - dragCompensation) * Math.Clamp(
                normalDrag + (specs.EngineIdleRpm - _engineRpm) * 0.65f, 0f, _engineDynamics.IdleControlTorqueNm);
            // The map is net brake torque. Opening the throttle progressively offsets pumping losses
            // before requesting useful torque, while closed throttle above idle retains engine braking.
            requestedTorque = load * availableNetTorque + dragCompensation * normalDrag + idle;
            fullTorque = availableNetTorque + normalDrag;
            appliedTorque = requestedTorque * combustionScale;
        }
        _combustion01 = _engineRunning && hasFuel ? Unit(requestedTorque / MathF.Max(1f, fullTorque)) : 0f;
        if (_engineDynamics.ChargeRecoverySeconds > 0f)
        {
            // The sound reads the request above and burns its own charge; the losses follow the plate, not the charge.
            bool overrun = throttle < OverrunThrottle && _engineRpm > specs.EngineIdleRpm * OverrunIdleMultiple;
            _charge += ((overrun ? 0f : 1f) - _charge) *
                (1f - MathF.Exp(-dt / (overrun ? _engineDynamics.ChargeDecaySeconds : _engineDynamics.ChargeRecoverySeconds)));
            // On the overrun the injection is off: the floor only counts once the throttle has reopened.
            float burnt = overrun ? _charge : _engineDynamics.ChargeFloor + (1f - _engineDynamics.ChargeFloor) * _charge;
            requestedTorque *= burnt;
            appliedTorque *= burnt;
        }
        // The blip of a downshift may run on a late ignition: same charge, less torque.
        requestedTorque *= Gearbox.BlipSpark;
        appliedTorque *= Gearbox.BlipSpark;
        // The maps give the mean of a cycle; the cylinders deliver it firing by firing. The telemetry keeps the mean.
        float ripple = _cylinders is { } cylinders
            ? cylinders.Step(requestedTorque, combustionScale, load, _turboBoostAbsoluteBar, _engineRpm,
                seized ? 0f : Unit(_engineRpm / MathF.Max(100f, _engineDynamics.StallRpm)), dt) - appliedTorque
            : 0f;
        bool safeToStart = !seized && !_engineRunning && (Gearbox.EngagedGear == 0 || inputs.Clutch >= 0.90f);
        if (!safeToStart) _starterTimeRemaining = 0f;
        else if (inputs.RestartEngine) _starterTimeRemaining = 0.65f;
        bool starterEngaged = _starterTimeRemaining > 0f;
        if (starterEngaged) _starterTimeRemaining -= dt;
        float starterTorque = starterEngaged
            ? drag + _engineDynamics.InertiaKgM2 * (specs.EngineIdleRpm / RpmPerRadPerSecond) / 0.24f
            : 0f;
        float netTorque = appliedTorque - drag + starterTorque;
        // Hybrid (plan 112): the MGU torque joins the net torque before the clutch; the energy is a double, bounds prorated.
        if (_hybrid is { } hybrid) netTorque += UpdateHybrid(in hybrid, in inputs, load, starterEngaged ? starterTorque : 0f, dt, seized);
        // The seized engine no longer turns: it brakes whatever the clutch transmits, which locks the driven wheels when it is engaged.
        if (seized) netTorque -= SeizedBrakingNm * Unit(_engineRpm / SeizedBrakingRpm);
        _engineTelemetry = new(_engineRunning, _limiterState, cut, requestedTorque, appliedTorque,
            netTorque, _turboBoostAbsoluteBar, false);
        return netTorque + ripple;
    }

    /// <summary>Returns the torque added by the electric motor (N·m) and updates the stored energy and the published power.</summary>
    private float UpdateHybrid(in HybridSpecs hybrid, in DriverInputs inputs, float load, float starterTorque, float dt, bool seized)
    {
        double omega = _engineRpm / RpmPerRadPerSecond;
        double capacity = hybrid.StorageCapacityKj * 1e3d;
        double torque, deltaEnergy;
        if (hybrid.RestartEnabled && starterTorque > 0f && !_engineRunning && !seized && _hybridEnergyJoules > 0d)
        {
            // Restart: the MGU provides the starter torque (already in the net torque); the energy follows the deployment law.
            torque = 0d;
            double starter = Math.Min(starterTorque, HybridMotor.TorqueLimit(hybrid.MotorMaxTorqueNm, hybrid.MotorMaxPowerKw, omega));
            deltaEnergy = -starter * omega * dt / hybrid.DeployEfficiency;
            if (_hybridEnergyJoules + deltaEnergy < 0d) deltaEnergy = -_hybridEnergyJoules;
            _hybridEnergyJoules += deltaEnergy;
            _hybridPowerKw = (float)(starter * omega * 1e-3);
            return 0f;
        }
        double regen = Math.Max(Math.Clamp(inputs.HybridRegen, 0f, 1f), Math.Clamp(inputs.Brake, 0f, 1f) * (double)hybrid.BrakeRegenFraction);
        (torque, deltaEnergy) = HybridMotor.StepAt(hybrid.MotorMaxTorqueNm, hybrid.MotorMaxPowerKw, hybrid.RegenMaxPowerKw, capacity,
            hybrid.DeployEfficiency, hybrid.RegenEfficiency, omega, load, regen, inputs.HybridDeploy && _engineRunning && !seized,
            _hybridEnergyJoules, dt);
        _hybridEnergyJoules = _hybridEnergyJoules + deltaEnergy;
        if (_hybridEnergyJoules < 0d) _hybridEnergyJoules = 0d;
        _hybridPowerKw = (float)(torque * omega * 1e-3);
        return (float)torque;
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

    private void UpdateTurbo(in VehicleSpecs specs, float dt, float throttle, bool antiLag)
    {
        TurboEngineSpecs turbo = specs.Turbo;
        TurboTuning tune = turbo.Tune;
        TurboWastegateSpecs? gate = specs.Wastegate;
        if (gate is null && turbo.MaximumBoostAbsoluteBar <= 1f) return;

        float start = turbo.BoostStartRpm > 0f ? turbo.BoostStartRpm : specs.EngineIdleRpm * 0.90f;
        float full = turbo.FullBoostRpm > 0f ? turbo.FullBoostRpm : specs.EngineRedlineRpm * 0.50f;
        float available = gate is { } g ? (float)TurboWastegate.AvailablePressure(g.AvailableBoostCurve, _engineRpm) : 1f;
        float spoolSpeed = gate is { } g2
            ? Math.Clamp((available - 1f) / (g2.AbsoluteBar - 1f), 0f, 1f)
            : Unit((_engineRpm - start) / MathF.Max(100f, full - start));
        float boostLoad = MathF.Pow(throttle, tune.BoostLoadExponent);
        float demand = gate is null ? spoolSpeed * boostLoad : boostLoad;
        if (antiLag) demand = MathF.Max(demand, turbo.AntiLagBoostRetentionPercent * (gate is null ? spoolSpeed : 1f));

        if (turbo.RestrictorDiameterMm > 0f)
        {
            float onset = turbo.RestrictorStartRpm > 0f ? turbo.RestrictorStartRpm : full * tune.RestrictorOnsetFullBoostRatio;
            float loss = turbo.RestrictorLossAtRedline > 0f ? turbo.RestrictorLossAtRedline : 0.08f;
            float restrictedFlow = Unit((_engineRpm - onset) / MathF.Max(100f, specs.EngineRedlineRpm - onset));
            float referenceAreaRatio = tune.RestrictorReferenceDiameterMm / turbo.RestrictorDiameterMm;
            demand *= 1f - MathF.Min(tune.RestrictorLossCeiling, loss * referenceAreaRatio * referenceAreaRatio) * restrictedFlow * restrictedFlow;
        }
        float target = gate is { } wastegate
            ? (float)TurboWastegate.Target(wastegate.AbsoluteBar, specs.PushToPass?.BoostIncreaseBar ?? 0f,
                _pushToPass is { Active: true }, available, demand)
            : 1f + (turbo.MaximumBoostAbsoluteBar - 1f) * demand;
        float rise = MathF.Max(0.05f, turbo.TurboSpoolTimeSeconds) * (1.5f - 0.5f * spoolSpeed) *
            (1.20f - 0.20f * boostLoad);
        float fall = (turbo.BoostFallTimeSeconds > 0f ? turbo.BoostFallTimeSeconds : rise * 0.60f) *
            (1.15f - 0.25f * spoolSpeed + 0.10f * boostLoad);
        float timeConstant = target > _turboBoostAbsoluteBar ? rise : MathF.Max(0.025f, fall);
        _turboBoostAbsoluteBar += (target - _turboBoostAbsoluteBar) * (1f - MathF.Exp(-dt / timeConstant));
    }

    public void CompleteEngineStep(in VehicleSpecs specs, bool hasFuel, bool seized = false)
    {
        // This numerical bound is independent of the combustion limiter and allows wheel-driven overrev.
        _engineRpm = Math.Clamp(_engineRpm, 0f, MathF.Max(30000f, _engineLimiter.CutRpm * 4f));
        if (_engineRunning && _engineRpm < StallRpm(specs))
            _engineRunning = false;
        else if (!_engineRunning && _engineRpm >= specs.EngineIdleRpm * 0.73f && hasFuel && !seized)
            _engineRunning = true;
        if (_engineRunning && (!hasFuel || seized))
            _engineRunning = false;
        _engineTelemetry = _engineTelemetry with
        {
            Running = _engineRunning,
            MechanicalOverrev = _engineRpm > _engineLimiter.CutRpm * 1.01f &&
                _drivetrainTelemetry.ClutchTorqueNm < 0f
        };
    }

    private float StallRpm(in VehicleSpecs specs) => MathF.Min(_engineDynamics.StallRpm, specs.EngineIdleRpm * 0.7f);

    private static float Unit(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
}
