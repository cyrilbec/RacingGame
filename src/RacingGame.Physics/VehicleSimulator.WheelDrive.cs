using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

/// <summary>Wheel side of the drivetrain: differentials and wheel-speed prediction, called back by <see cref="PowertrainModel"/>.</summary>
public sealed partial class VehicleSimulator
{
    private void DistributeWheelTorque(float totalTorque, float frontDriveShare, float dt, Span<float> wheelDriveTorques)
    {
        float frontSpeed = (_wheelAngularSpeed[0] + _wheelAngularSpeed[1]) * 0.5f;
        float rearSpeed = (_wheelAngularSpeed[2] + _wheelAngularSpeed[3]) * 0.5f;
        float frontTorque = frontDriveShare == 0.5f
            ? GetCenterDifferentialFrontTorque(totalTorque, frontSpeed, rearSpeed, dt)
            : totalTorque * frontDriveShare;
        float rearTorque = totalTorque - frontTorque;
        wheelDriveTorques[0] = _specs.Drivetrain == Drivetrain.Rwd ? 0f :
            GetLeftWheelTorque(frontTorque, _wheelAngularSpeed[0] - _wheelAngularSpeed[1], in _specs.FrontDifferential, dt);
        wheelDriveTorques[1] = frontTorque - wheelDriveTorques[0];
        wheelDriveTorques[2] = _specs.Drivetrain == Drivetrain.Fwd ? 0f :
            GetLeftWheelTorque(rearTorque, _wheelAngularSpeed[2] - _wheelAngularSpeed[3], in _specs.RearDifferential, dt);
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
}
