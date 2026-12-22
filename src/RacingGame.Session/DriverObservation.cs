using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

/// <summary>Rigid-body pose and motion of the vehicle at the last completed step, in world axes (ISO 8855, Z up).</summary>
public readonly record struct DriverKinematics(
    Vector3 PositionMeters, Quaternion Orientation, Vector3 LinearVelocityMps, float YawRateRadPerSec);

/// <summary>Driving measurements from the last completed simulation step.</summary>
/// <param name="Kinematics">Pose and motion for sources that follow a path (virtual drivers). Null when the
/// observation is built without a simulated vehicle, as unit checks do.</param>
/// <param name="WheelSpeedsRadPerSec">Rotation speed of the wheels (front left, front right, rear left, rear right): what a driver feels of a wheel that
/// locks or spins. Null when the solver does not publish it.</param>
public readonly record struct DriverObservation(
    float SpeedMps, float EngineRpm, float ForwardSpeedMps, float? TarmacWeight = null,
    GearChangeTelemetry? GearChange = null, DriverKinematics? Kinematics = null, Vector4? WheelSpeedsRadPerSec = null)
{
    internal static DriverObservation FromState(Vector3 positionMeters, Quaternion orientation,
        Vector3 linearVelocityMps, float engineRpm, ITrackQuery? assistTrack, GearChangeTelemetry? gearChange,
        float yawRateRadPerSec = 0f, Vector4? wheelSpeedsRadPerSec = null)
    {
        float? tarmacWeight = null;
        if (assistTrack is not null && assistTrack.TryQuery(in positionMeters, out TrackSurfaceSample sample))
        {
            float secondaryWeight = sample.SecondarySurfaceWeight;
            tarmacWeight = (IsTarmac(sample.Surface) ? 1f - secondaryWeight : 0f)
                + (IsTarmac(sample.SecondarySurface) ? secondaryWeight : 0f);
        }

        float forwardSpeed = Vector3.Transform(linearVelocityMps, Quaternion.Inverse(orientation)).X;
        return new DriverObservation(linearVelocityMps.Length(), engineRpm, forwardSpeed, tarmacWeight, gearChange,
            new DriverKinematics(positionMeters, orientation, linearVelocityMps, yawRateRadPerSec), wheelSpeedsRadPerSec);
    }

    private static bool IsTarmac(SurfaceType surface) => surface is SurfaceType.TarmacDry or SurfaceType.TarmacWet or SurfaceType.Curb;
}
