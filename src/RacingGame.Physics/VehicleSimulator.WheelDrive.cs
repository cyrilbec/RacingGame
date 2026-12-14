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

    private float PredictWheelSpeed(int wheel, float wheelSpeed, float driveTorque, float brakeTorque, float resistanceTorque,
        float dt, out float brakeDelta)
    {
        float inertia = _specs.GetTireModel(wheel < 2).InertiaKgM2;
        float freeSpeed = wheelSpeed + (driveTorque - resistanceTorque) / inertia * dt;
        brakeDelta = MathF.Min(MathF.Abs(freeSpeed), brakeTorque / inertia * dt);
        return Math.Clamp(MathF.CopySign(MathF.Abs(freeSpeed) - brakeDelta, freeSpeed), -260f, 260f);
    }

    private void UpdateWheelRotation(int wheel, float driveTorque, float brakeTorque, float resistanceTorque, float dt)
    {
        float wheelSpeed = _wheelAngularSpeed[wheel];
        float inertia = _specs.GetTireModel(wheel < 2).InertiaKgM2;
        float nextSpeed = PredictWheelSpeed(wheel, wheelSpeed, driveTorque, brakeTorque, resistanceTorque, dt, out float brakeDelta);
        float brakeHeatWatts = (brakeDelta * inertia / dt) * (MathF.Abs(wheelSpeed) + MathF.Abs(nextSpeed)) * 0.5f;
        if (_specs.BrakeThermal is { } thermal)
        {
            BrakeDiscThermalSpecs disc = wheel < 2 ? thermal.Front : thermal.Rear;
            _brakeDiscTempC[wheel] = (float)BrakeThermal.StepTemperature(_brakeDiscTempC[wheel], _tireAirC, brakeHeatWatts, _velocity.Length(), dt,
                disc.DiscMassKg, disc.SpecificHeatJPerKgK, disc.CoolingAreaM2, disc.ConvectionBaseWPerM2K, disc.ConvectionSpeedCoefficient,
                disc.Emissivity, disc.HeatToDiscFraction, disc.MaxTemperatureC);
        }
        else
            _brakeDiscTempC[wheel] = Math.Clamp(_brakeDiscTempC[wheel] +
                (brakeHeatWatts / 7000f - (_brakeDiscTempC[wheel] - 20f) * 0.003f) * dt, 20f, 950f);
        _wheelAngularSpeed[wheel] = nextSpeed;
        float spinDelta = nextSpeed * dt;
        _wheelSpinDelta[wheel] = spinDelta;
        _wheelSpinAngle[wheel] = MathF.IEEERemainder(_wheelSpinAngle[wheel] + spinDelta, MathF.Tau) is var a && a < 0f ? a + MathF.Tau : a;
    }
}
