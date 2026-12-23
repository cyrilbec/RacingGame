using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Brakes;
using RacingGame.Physics.Components.Drivetrain;

namespace RacingGame.Physics;

/// <summary>Wheel side of the drivetrain: differentials and wheel-speed prediction, called back by <see cref="PowertrainModel"/>.</summary>
public sealed partial class VehicleSimulator
{
    private void DistributeWheelTorque(float totalTorque, float frontDriveShare, float dt, Span<float> wheelDriveTorques)
    {
        float frontSpeed = (_wheelAngularSpeed[0] + _wheelAngularSpeed[1]) * 0.5f;
        float rearSpeed = (_wheelAngularSpeed[2] + _wheelAngularSpeed[3]) * 0.5f;
        float frontTorque = frontDriveShare == 0.5f
            ? DifferentialModel.CenterFrontTorque(in _specs.CenterDifferential, _specs.CenterViscousCouplingNmPerRadPerSec,
                new CenterDriverInputs(_inputs.Throttle, _inputs.Brake, _inputs.SteeringWheelAngleRad, _specs.SteeringRatio),
                totalTorque, frontSpeed, rearSpeed, _wheelInertiaKgM2 * 2f, dt)
            : totalTorque * frontDriveShare;
        float rearTorque = totalTorque - frontTorque;
        wheelDriveTorques[0] = _specs.Drivetrain == Drivetrain.Rwd ? 0f :
            DifferentialModel.AxleLeftTorque(in _specs.FrontDifferential, frontTorque * _powertrain.Gearbox.EngagedGear > 0f,
                frontTorque, _wheelAngularSpeed[0] - _wheelAngularSpeed[1], _wheelInertiaKgM2, dt);
        wheelDriveTorques[1] = frontTorque - wheelDriveTorques[0];
        wheelDriveTorques[2] = _specs.Drivetrain == Drivetrain.Fwd ? 0f :
            DifferentialModel.AxleLeftTorque(in _specs.RearDifferential, rearTorque * _powertrain.Gearbox.EngagedGear > 0f,
                rearTorque, _wheelAngularSpeed[2] - _wheelAngularSpeed[3], _wheelInertiaKgM2, dt);
        wheelDriveTorques[3] = rearTorque - wheelDriveTorques[2];
    }

    private void PredictNextWheelSpeeds(ReadOnlySpan<float> wheelDriveTorques, ReadOnlySpan<float> resistanceTorques,
        float dt, Span<float> nextSpeeds)
    {
        for (int wheel = 0; wheel < nextSpeeds.Length; wheel++)
        {
            float brake = GetWheelBrakeTorque(wheel);
            nextSpeeds[wheel] = PredictWheelSpeed(wheel, _wheelAngularSpeed[wheel], wheelDriveTorques[wheel], brake,
                resistanceTorques[wheel], dt, out _);
        }
    }

    /// <summary>Wheel speed bound (rad/s): the wheel speed at the limiter cut rpm in the longest gear, 15 % margin, never below 260 rad/s.</summary>
    private float _maxWheelSpeed = MinimumWheelSpeedBound;

    /// <summary>Rolling resistance moment per wheel (N·m, Crr·Fz·r), set each step from the tread forces and applied to the wheel against its rotation by <see cref="PredictWheelSpeed"/>.</summary>
    private readonly float[] _rollingMoment = new float[4];

    /// <summary>Effective rolling radius R - deflection / 3 from the loaded radius R - deflection; the tread speed uses it, the longitudinal force lever arm stays the loaded one.</summary>
    private static float EffectiveRollingRadius(float loadedRadius, float unloadedRadius) => loadedRadius + (unloadedRadius - loadedRadius) * (2f / 3f);
    private const float MinimumWheelSpeedBound = 260f;

    private void ConfigureWheelSpeedBound(in VehicleSpecs specs)
    {
        _maxWheelSpeed = MinimumWheelSpeedBound;
        float longest = 0f;
        if (specs.ForwardGearRatios is { } ratios)
            foreach (float ratio in ratios)
                if (ratio > 0f && (longest == 0f || ratio < longest)) longest = ratio;
        float overall = longest * specs.FinalDriveRatio;
        float cutRpm = specs.EngineLimiter?.CutRpm ?? specs.EngineRedlineRpm;
        if (overall > 0f && cutRpm > 0f)
            _maxWheelSpeed = MathF.Max(MinimumWheelSpeedBound, 1.15f * cutRpm / PowertrainModel.RpmPerRadPerSecond / overall);
    }

    /// <summary>
    /// Next wheel speed. The rolling resistance moment (<c>_rollingMoment</c>) and the brake torque are dissipative: each one only brings the
    /// speed toward zero and never reverses it; the rolling moment fades linearly under 1 rad/s to avoid chatter around rest.
    /// </summary>
    private float PredictWheelSpeed(int wheel, float wheelSpeed, float driveTorque, float brakeTorque, float resistanceTorque,
        float dt, out float brakeDelta)
    {
        if (_belt.RotationActive(wheel))
            return PredictBeltWheelSpeed(wheel, wheelSpeed, driveTorque, brakeTorque, resistanceTorque, dt, out brakeDelta, out _, out _);
        float inertia = _specs.GetTireModel(wheel < 2).InertiaKgM2;
        float freeSpeed = wheelSpeed + (driveTorque - resistanceTorque) / inertia * dt;
        float rollingTorque = _rollingMoment[wheel] * MathF.Min(1f, MathF.Abs(wheelSpeed));
        float rollingDelta = MathF.Min(MathF.Abs(freeSpeed), rollingTorque / inertia * dt);
        freeSpeed = MathF.CopySign(MathF.Abs(freeSpeed) - rollingDelta, freeSpeed);
        brakeDelta = MathF.Min(MathF.Abs(freeSpeed), brakeTorque / inertia * dt);
        return Math.Clamp(MathF.CopySign(MathF.Abs(freeSpeed) - brakeDelta, freeSpeed), -_maxWheelSpeed, _maxWheelSpeed);
    }

    private void UpdateWheelRotation(int wheel, float driveTorque, float brakeTorque, float resistanceTorque, float dt)
    {
        float wheelSpeed = _wheelAngularSpeed[wheel];
        float inertia = _specs.GetTireModel(wheel < 2).InertiaKgM2;
        float nextSpeed, brakeDelta;
        if (_belt.RotationActive(wheel))
        {
            // Ceinture : le frein décélère la jante seule ; la ceinture et l'enroulement avancent avec elle.
            nextSpeed = PredictBeltWheelSpeed(wheel, wheelSpeed, driveTorque, brakeTorque, resistanceTorque, dt, out brakeDelta, out float beltSpeed, out float windup);
            _belt.CommitRotation(wheel, windup, beltSpeed);
            inertia = _belt.RimInertia(wheel);
        }
        else nextSpeed = PredictWheelSpeed(wheel, wheelSpeed, driveTorque, brakeTorque, resistanceTorque, dt, out brakeDelta);
        float brakeHeatWatts = (brakeDelta * inertia / dt) * (MathF.Abs(wheelSpeed) + MathF.Abs(nextSpeed)) * 0.5f;
        _brakes.StepDisc(wheel, in _specs, brakeHeatWatts, _tireAirC, _velocity.Length(), dt);
        _wheelAngularSpeed[wheel] = nextSpeed;
        float spinDelta = nextSpeed * dt;
        _wheelSpinDelta[wheel] = spinDelta;
        _wheelSpinAngle[wheel] = MathF.IEEERemainder(_wheelSpinAngle[wheel] + spinDelta, MathF.Tau) is var a && a < 0f ? a + MathF.Tau : a;
    }
}
