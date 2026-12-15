using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;
using System.Numerics;

namespace RacingGame.Physics.Components.Drivetrain;

internal sealed partial class PowertrainModel
{
    private const float AmbientClutchTemperatureC = 20f;
    internal static readonly ClutchDynamicsSpecs DefaultClutch = new();
    private static readonly TorqueConverterDynamicsSpecs DefaultConverter = new();
    private readonly float[] _previousWheelDriveTorques = new float[4];
    private float _transmissionInputSpeed;
    private float _assistedClutchEngagement;
    private float _clutchTemperatureC = AmbientClutchTemperatureC;
    private float _clutchEnergyJ;
    private float _converterEnergyLossJ;
    private float _gearboxEnergyLossJ;
    private bool _converterLockupRequested;
    private float _converterLockup;
    private DrivetrainTelemetry _drivetrainTelemetry;

    /// <summary>Drive torque each wheel received at the previous substep, in N·m.</summary>
    public ReadOnlySpan<float> PreviousWheelDriveTorques => _previousWheelDriveTorques;

    public void ResetDrivetrain()
    {
        _transmissionInputSpeed = _assistedClutchEngagement = 0f;
        _clutchTemperatureC = AmbientClutchTemperatureC;
        _clutchEnergyJ = _converterEnergyLossJ = _gearboxEnergyLossJ = 0f;
        _converterLockupRequested = false;
        _converterLockup = 0f;
        EngineAngularAcceleration = 0f;
        Array.Clear(_previousWheelDriveTorques);
        _drivetrainTelemetry = new(ClutchState.Open, 0f, _engineRpm, 0f,
            AmbientClutchTemperatureC, 0f, 0f, 0f, 1f, 0f, 0f, 0f);
    }

    private void SaveDrivetrain(ref StateWriter w)
    {
        w.Write(_transmissionInputSpeed); w.Write(_assistedClutchEngagement); w.Write(_clutchTemperatureC);
        w.Write(_clutchEnergyJ); w.Write(_converterEnergyLossJ); w.Write(_gearboxEnergyLossJ);
        w.Write(_converterLockupRequested); w.Write(_converterLockup);
        w.Write(EngineAngularAcceleration); // lue par RotorReaction avant StepDrivetrain : état du pas précédent
        w.WriteArray(_previousWheelDriveTorques);
        w.WriteStruct(_drivetrainTelemetry);
    }

    private void LoadDrivetrain(ref StateReader r)
    {
        _transmissionInputSpeed = r.ReadSingle(); _assistedClutchEngagement = r.ReadSingle(); _clutchTemperatureC = r.ReadSingle();
        _clutchEnergyJ = r.ReadSingle(); _converterEnergyLossJ = r.ReadSingle(); _gearboxEnergyLossJ = r.ReadSingle();
        _converterLockupRequested = r.ReadBoolean(); _converterLockup = r.ReadSingle();
        EngineAngularAcceleration = r.ReadSingle();
        r.ReadArray(_previousWheelDriveTorques);
        _drivetrainTelemetry = r.ReadStruct<DrivetrainTelemetry>();
    }

    public void StepDrivetrain(in VehicleSpecs specs, in DriverInputs inputs, in Vector3 velocity, float overallRatio,
        float engineNetTorque, float frontDriveShare, float shiftEngagement, float dt, ReadOnlySpan<float> wheelAngularSpeed,
        float wheelInertiaKgM2, ReadOnlySpan<float> resistanceTorques, Span<float> wheelDriveTorques)
    {
        ClutchDynamicsSpecs clutch = specs.ClutchDynamics ?? DefaultClutch;
        float shaftInertia = specs.GearboxInputInertiaKgM2 ?? 0.085f;
        float engineResponse = dt / _engineDynamics.InertiaKgM2;
        float engineSpeed = _engineRpm / RpmPerRadPerSecond;
        int engagedGear = Gearbox.EngagedGear;
        bool inGear = overallRatio != 0f;
        SpoolAxles spool = new(in specs, wheelInertiaKgM2, wheelAngularSpeed);
        float shaftSpeed = inGear
            ? DrivenShaftSpeed(overallRatio, frontDriveShare, wheelAngularSpeed)
            : _transmissionInputSpeed;
        float engagement = GetClutchEngagement(in specs, in inputs, clutch, shaftSpeed, inGear, dt) * shiftEngagement;
        float fade = Math.Clamp((_clutchTemperatureC - clutch.FadeStartC) / (clutch.FadeFullC - clutch.FadeStartC), 0f, 1f);
        float thermalCapacity = float.Lerp(1f, clutch.MinimumCapacityScale, fade);
        bool synchronized = MathF.Abs(engineSpeed - shaftSpeed) < 0.025f;
        float staticCapacity = clutch.StaticCapacityNm * engagement * thermalCapacity;
        float pumpTorque = 0f, turbineTorque = 0f, speedRatio = 0f, torqueRatio = 1f;
        if (specs.TorqueConverterStallRpm > 0f)
        {
            TorqueConverterDynamicsSpecs converter = specs.ConverterDynamics ?? DefaultConverter;
            speedRatio = Math.Clamp(shaftSpeed / MathF.Max(engineSpeed, 1f), 0f, 1f);
            UpdateConverterLockup(in inputs, in velocity, converter, engagedGear, speedRatio, dt);
            staticCapacity = converter.LockupCapacityNm * _converterLockup * engagement * thermalCapacity;
            float wheelWeightSquares = (frontDriveShare * frontDriveShare + (1f - frontDriveShare) * (1f - frontDriveShare)) * 0.5f;
            float shaftResponse = inGear ? dt / (shaftInertia + wheelInertiaKgM2 / (overallRatio * overallRatio * wheelWeightSquares))
                : dt / shaftInertia;
            (pumpTorque, turbineTorque, torqueRatio) = GetConverterTorques(in specs, converter, engineSpeed, shaftSpeed,
                engineResponse, shaftResponse, engagement * (1f - _converterLockup));
        }

        float engineFreeSpeed = engineSpeed + (engineNetTorque - pumpTorque) * engineResponse;
        float dynamicCapacity = staticCapacity * clutch.DynamicCapacityRatio;
        float clutchTorque;
        float requiredClutchTorque;
        float shaftInputTorque;
        float shaftTorqueAfterLoss;
        if (inGear)
        {
            TransmissionStep step = new(overallRatio, frontDriveShare, dt, shaftInertia, engineResponse,
                engineFreeSpeed, shaftSpeed, turbineTorque, specs.DrivetrainEfficiency ?? 0.88f, spool);
            CouplingSolution solution = SolveCoupling(in step, synchronized ? staticCapacity : dynamicCapacity,
                resistanceTorques, wheelDriveTorques);
            if (synchronized && staticCapacity > 0f && MathF.Abs(solution.RequiredClutchTorque) > staticCapacity + 0.01f)
                solution = SolveCoupling(in step, dynamicCapacity, resistanceTorques, wheelDriveTorques);
            clutchTorque = solution.ClutchTorque;
            requiredClutchTorque = solution.RequiredClutchTorque;
            shaftInputTorque = solution.ShaftInputTorque;
            shaftTorqueAfterLoss = solution.ShaftTorqueAfterLoss;
            _transmissionInputSpeed = solution.ShaftSpeed;
        }
        else
        {
            // In neutral the layshaft still spins with the clutch. Its bearing drag is very small.
            float shaftResponse = dt / shaftInertia;
            float shaftFreeSpeed = shaftSpeed * MathF.Exp(-dt * 0.4f) + turbineTorque * shaftResponse;
            float synchronizerTorque = GetSynchronizerTorque(in specs, shaftFreeSpeed, shaftInertia, out float synchronizerRatio);
            shaftFreeSpeed += synchronizerTorque * shaftResponse;
            requiredClutchTorque = (engineFreeSpeed - shaftFreeSpeed) / (shaftResponse + engineResponse);
            float capacity = synchronized && MathF.Abs(requiredClutchTorque) <= staticCapacity ? staticCapacity : dynamicCapacity;
            clutchTorque = Math.Clamp(requiredClutchTorque, -capacity, capacity);
            _transmissionInputSpeed = shaftFreeSpeed + clutchTorque * shaftResponse;
            shaftInputTorque = shaftTorqueAfterLoss = 0f;
            _distributeWheelTorque(-synchronizerTorque * synchronizerRatio, frontDriveShare, dt, wheelDriveTorques);
            spool.Apply(resistanceTorques, dt, wheelDriveTorques);
            float averageInputSpeed = (shaftSpeed + _transmissionInputSpeed) * 0.5f;
            _gearboxEnergyLossJ += MathF.Max(0f, synchronizerTorque *
                (Gearbox.ShiftDrivenWheelSpeed * synchronizerRatio - averageInputSpeed) * dt);
        }

        wheelDriveTorques.CopyTo(_previousWheelDriveTorques);
        float nextEngineSpeed = MathF.Max(0f, engineFreeSpeed - clutchTorque * engineResponse);
        _engineRpm = nextEngineSpeed * RpmPerRadPerSecond;
        EngineAngularAcceleration = (nextEngineSpeed - engineSpeed) / dt;
        float slip = nextEngineSpeed - _transmissionInputSpeed;
        float averageEngineSpeed = 0.5f * (engineSpeed + nextEngineSpeed);
        float averageShaftSpeed = 0.5f * (shaftSpeed + _transmissionInputSpeed);
        float frictionEnergy = MathF.Max(0f, clutchTorque * (averageEngineSpeed - averageShaftSpeed) * dt);
        _clutchEnergyJ += frictionEnergy;
        _converterEnergyLossJ += MathF.Max(0f, (pumpTorque * averageEngineSpeed - turbineTorque * averageShaftSpeed) * dt);
        _gearboxEnergyLossJ += MathF.Max(0f, (shaftInputTorque - shaftTorqueAfterLoss) * averageShaftSpeed * dt);
        _clutchTemperatureC = AmbientClutchTemperatureC + (_clutchTemperatureC - AmbientClutchTemperatureC) *
            MathF.Exp(-dt / clutch.CoolingTimeSeconds) + frictionEnergy / clutch.HeatCapacityJPerC;
        ClutchState state = staticCapacity <= 0.001f ? ClutchState.Open :
            MathF.Abs(requiredClutchTorque) <= staticCapacity + 0.01f && MathF.Abs(slip) < 0.025f
                ? ClutchState.Locked : ClutchState.Slipping;
        _drivetrainTelemetry = new(state, _transmissionInputSpeed * RpmPerRadPerSecond, slip * RpmPerRadPerSecond,
            clutchTorque, _clutchTemperatureC, _clutchEnergyJ, staticCapacity, speedRatio, torqueRatio,
            _converterLockup, _converterEnergyLossJ, _gearboxEnergyLossJ);
    }

    private float GetSynchronizerTorque(in VehicleSpecs specs, float shaftSpeed, float shaftInertia, out float ratio)
    {
        ratio = 0f;
        GearChangeSpecs settings = GearboxModel.Settings(in specs);
        if (!Gearbox.Behavior.UsesSynchronizerTorque ||
            Gearbox.ShiftPhase is not (GearShiftPhase.Synchronization or GearShiftPhase.Engagement))
            return 0f;

        ratio = GearboxModel.GearRatio(in specs, Gearbox.ShiftTargetGear) * specs.FinalDriveRatio;
        float speedGap = Gearbox.ShiftDrivenWheelSpeed * ratio - shaftSpeed;
        float responseTime = MathF.Max(0.015f, settings.SynchronizationSeconds * 0.23f);
        return Math.Clamp(speedGap * shaftInertia / responseTime, -settings.Tune.SynchronizerTorqueLimitNm, settings.Tune.SynchronizerTorqueLimitNm);
    }

    private float GetClutchEngagement(in VehicleSpecs specs, in DriverInputs inputs, ClutchDynamicsSpecs clutch,
        float shaftSpeed, bool inGear, float dt)
    {
        float pedalEngagement = inputs.Clutch > 0f
            ? MathF.Pow(Math.Clamp(1f - inputs.Clutch / clutch.BitePedalPosition, 0f, 1f), clutch.EngagementExponent)
            : 1f;
        if (inputs.ManualClutch)
        {
            _assistedClutchEngagement = 0f;
            return pedalEngagement;
        }
        if (inputs.DigitalClutch && inputs.Clutch >= clutch.BitePedalPosition)
        {
            _assistedClutchEngagement = 0f;
            return 0f;
        }

        if (specs.TorqueConverterStallRpm > 0f) return 1f - inputs.Clutch;
        if (!inGear)
        {
            if (Gearbox.ShiftPhase == GearShiftPhase.Idle) _assistedClutchEngagement = 0f;
            return pedalEngagement;
        }

        float idle = specs.EngineIdleRpm;
        float targetRpm = float.Lerp(idle + clutch.AssistIdleMarginRpm,
            MathF.Max(idle + clutch.AssistIdleMarginRpm, clutch.AssistLaunchRpm), inputs.Throttle * inputs.Throttle);
        float launchCapacity = Math.Clamp((_engineRpm - targetRpm) / 850f + 0.12f, 0f, 1f);
        if (inputs.Throttle < 0.025f) launchCapacity = 0f;
        float coupledCapacity = Math.Clamp((shaftSpeed * RpmPerRadPerSecond - idle * 0.72f) / (idle * 0.38f), 0f, 1f);
        // A seized engine keeps the clutch engaged: it blocks the wheels instead of letting them free-wheel like a stalled engine.
        float target = !_engineRunning && !_engineSeized ? 0f : MathF.Max(launchCapacity, coupledCapacity);
        float timeConstant = target > _assistedClutchEngagement ? clutch.AssistEngageSeconds : clutch.AssistReleaseSeconds;
        _assistedClutchEngagement += (target - _assistedClutchEngagement) * (1f - MathF.Exp(-dt / timeConstant));
        // Keep a light initial bite while the engine builds launch RPM; the filtered clamp force
        // supplies the rest when the governor has enough headroom to avoid bogging.
        float initialBite = _engineRunning ? 0.018f * inputs.Throttle * Unit((_engineRpm - idle * 0.88f) / (idle * 0.12f)) : 0f;
        return inputs.Clutch > 0f
            ? pedalEngagement : MathF.Max(initialBite, _assistedClutchEngagement);
    }

    private void UpdateConverterLockup(in DriverInputs inputs, in Vector3 velocity, TorqueConverterDynamicsSpecs converter,
        int gear, float speedRatio, float dt)
    {
        float speedKph = velocity.Length() * 3.6f;
        if (gear != converter.LockupGear || speedKph <= converter.LockupExitKph || inputs.Throttle >= converter.UnlockThrottle)
            _converterLockupRequested = false;
        else if (speedKph >= converter.LockupEnterKph && inputs.Throttle <= converter.LockupThrottle &&
            speedRatio >= converter.CouplingSpeedRatio - 0.08f)
            _converterLockupRequested = true;
        _converterLockup = _converterLockupRequested
            ? MathF.Min(1f, _converterLockup + dt / converter.LockupSeconds)
            : MathF.Max(0f, _converterLockup - dt / converter.UnlockSeconds);
    }

    private static (float PumpTorque, float TurbineTorque, float TorqueRatio) GetConverterTorques(in VehicleSpecs specs,
        TorqueConverterDynamicsSpecs converter, float pumpSpeed, float turbineSpeed, float engineResponse,
        float shaftResponse, float engagement)
    {
        float slip = pumpSpeed - turbineSpeed;
        if (slip < 0f)
        {
            float overrunTorque = slip * MathF.Min(converter.OverrunCouplingNmPerRadPerSec,
                1f / (engineResponse + shaftResponse)) * engagement;
            return (overrunTorque, overrunTorque, 1f);
        }

        float stallRpm = specs.TorqueConverterStallRpm;
        float stallSpeed = stallRpm / RpmPerRadPerSecond;
        float stallTorque = EvaluateTorque(in specs, stallRpm);
        float pumpRatio = pumpSpeed / stallSpeed;
        float speedRatio = Math.Clamp(turbineSpeed / MathF.Max(pumpSpeed, 1f), 0f, 1f);
        float torqueRatio = float.Lerp(converter.StallTorqueRatio, 1f, Math.Clamp(speedRatio / converter.CouplingSpeedRatio, 0f, 1f));
        if (speedRatio > 0f) torqueRatio = MathF.Min(torqueRatio, 1f / speedRatio);
        float coupling = stallTorque / (stallSpeed * (1f - converter.CouplingSpeedRatio));
        float pumpTorque = MathF.Min(stallTorque * pumpRatio * pumpRatio, slip * coupling);
        pumpTorque = MathF.Min(pumpTorque, slip / (engineResponse + shaftResponse * torqueRatio)) * engagement;
        return (pumpTorque, pumpTorque * torqueRatio, torqueRatio);
    }

    private readonly record struct TransmissionStep(float Ratio, float FrontShare, float Dt, float ShaftInertia,
        float EngineResponse, float EngineFreeSpeed, float ShaftSpeed, float TurbineTorque,
        float Efficiency, SpoolAxles Spool);

    /// <summary>
    /// Spool axles of the step. A locked axle must cancel its speed difference after the tire resistance, which the
    /// wheel-side distributor does not see: the axle split is recomputed here from the resistance torques.
    /// </summary>
    private readonly struct SpoolAxles
    {
        private readonly bool _front, _rear;
        private readonly float _inertiaKgM2;
        private readonly Vector4 _speeds;

        public SpoolAxles(in VehicleSpecs specs, float wheelInertiaKgM2, ReadOnlySpan<float> wheelSpeeds)
        {
            _front = specs.Drivetrain != Contracts.Drivetrain.Rwd && specs.FrontDifferential.Kind == DifferentialKind.Spool;
            _rear = specs.Drivetrain != Contracts.Drivetrain.Fwd && specs.RearDifferential.Kind == DifferentialKind.Spool;
            _inertiaKgM2 = wheelInertiaKgM2;
            _speeds = new Vector4(wheelSpeeds[0], wheelSpeeds[1], wheelSpeeds[2], wheelSpeeds[3]);
        }

        public void Apply(ReadOnlySpan<float> resistanceTorques, float dt, Span<float> wheelDriveTorques)
        {
            if (_front) Lock(0, _speeds.X - _speeds.Y, resistanceTorques, dt, wheelDriveTorques);
            if (_rear) Lock(2, _speeds.Z - _speeds.W, resistanceTorques, dt, wheelDriveTorques);
        }

        private void Lock(int left, float speedDifference, ReadOnlySpan<float> resistanceTorques, float dt, Span<float> wheelDriveTorques)
        {
            float axleTorque = wheelDriveTorques[left] + wheelDriveTorques[left + 1];
            wheelDriveTorques[left] = SpoolDifferential.AxleLeftTorque(axleTorque, speedDifference,
                resistanceTorques[left] - resistanceTorques[left + 1], _inertiaKgM2, dt);
            wheelDriveTorques[left + 1] = axleTorque - wheelDriveTorques[left];
        }
    }

    private readonly record struct CouplingSolution(float ShaftSpeed, float RequiredClutchTorque, float ClutchTorque,
        float ShaftInputTorque, float ShaftTorqueAfterLoss, float Residual);

    private CouplingSolution SolveCoupling(in TransmissionStep step, float capacity,
        ReadOnlySpan<float> resistanceTorques, Span<float> wheelDriveTorques)
    {
        CouplingSolution result = EvaluateCoupling(in step, 0f, capacity, resistanceTorques, wheelDriveTorques);
        if (MathF.Abs(result.Residual) <= 0.002f) return result;

        // Wheel acceleration and brake clamping are monotone in axle torque. A safeguarded
        // secant solve crosses the finite number of brake branches without an unstable stiff spring.
        float leftTorque = 0f, leftResidual = result.Residual;
        float rightTorque = -result.Residual / step.Efficiency * 1.05f;
        result = EvaluateCoupling(in step, rightTorque, capacity, resistanceTorques, wheelDriveTorques);
        float rightResidual = result.Residual;
        for (int iteration = 0; iteration < 14 && MathF.Abs(result.Residual) > 0.002f; iteration++)
        {
            float fraction = leftResidual / (leftResidual - rightResidual);
            if (iteration >= 7) fraction = Math.Clamp(fraction, 0.1f, 0.9f);
            float torque = float.Lerp(leftTorque, rightTorque, fraction);
            result = EvaluateCoupling(in step, torque, capacity, resistanceTorques, wheelDriveTorques);
            if (MathF.CopySign(1f, result.Residual) == MathF.CopySign(1f, leftResidual))
                (leftTorque, leftResidual) = (torque, result.Residual);
            else
                (rightTorque, rightResidual) = (torque, result.Residual);
        }
        return result;
    }

    private CouplingSolution EvaluateCoupling(in TransmissionStep step, float wheelTorque, float capacity,
        ReadOnlySpan<float> resistanceTorques, Span<float> wheelDriveTorques)
    {
        _distributeWheelTorque(wheelTorque * step.Ratio, step.FrontShare, step.Dt, wheelDriveTorques);
        step.Spool.Apply(resistanceTorques, step.Dt, wheelDriveTorques);
        Span<float> nextSpeeds = stackalloc float[4];
        _predictWheelSpeeds(wheelDriveTorques, resistanceTorques, step.Dt, nextSpeeds);

        float shaftSpeed = DrivenShaftSpeed(step.Ratio, step.FrontShare, nextSpeeds);
        float torqueAfterLoss = wheelTorque + step.ShaftInertia * (shaftSpeed - step.ShaftSpeed) / step.Dt;
        // A positive efficiency loss consumes shaft work with either end driving. Smooth its
        // directional transition over the first few rad/s so it remains continuous at rest.
        float speedFactor = Math.Clamp((shaftSpeed + step.ShaftSpeed) / 12f, -1f, 1f);
        float lossScale = speedFactor * torqueAfterLoss >= 0f
            ? 1f - (1f - step.Efficiency) * MathF.Abs(speedFactor)
            : 1f + (1f / step.Efficiency - 1f) * MathF.Abs(speedFactor);
        float shaftInputTorque = torqueAfterLoss / lossScale;
        float desiredClutchTorque = (MathF.Max(0f, step.EngineFreeSpeed) - shaftSpeed) / step.EngineResponse;
        float clutchTorque = Math.Clamp(desiredClutchTorque, -capacity, capacity);
        return new(shaftSpeed, desiredClutchTorque, clutchTorque, shaftInputTorque, torqueAfterLoss,
            shaftInputTorque - step.TurbineTorque - clutchTorque);
    }

    private static float DrivenShaftSpeed(float ratio, float frontShare, ReadOnlySpan<float> wheelSpeeds) =>
        ratio * 0.5f * (frontShare * (wheelSpeeds[0] + wheelSpeeds[1]) + (1f - frontShare) * (wheelSpeeds[2] + wheelSpeeds[3]));
}
