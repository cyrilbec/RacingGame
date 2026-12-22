using RacingGame.AI.Limit;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.AI;

public sealed partial class AiDriver
{
    /// <summary>Driver at the limit of the grip (<see cref="LimitControl"/>) in place of the historical controller; null (default): the historical driver, to the bit.
    /// The line position, the lap count and the way out of a spot the car is stuck in stay those of this class.</summary>
    public LimitControl? Limit { get; init; }

    private DriverInputs LimitCommand(float dt, in DriverKinematics body, in DriverObservation observation, float speed)
    {
        LimitControl limit = Limit!;
        DriverInputs command = limit.GetCommand(dt, in body, in observation, MaxWheelRateRadPerSec);
        OffLineMeters = limit.LeftOfLineMeters;
        HeadingErrorRad = -limit.CourseErrorRad;
        YawErrorRadPerSec = limit.YawErrorRadPerSec;
        TargetSpeedMps = limit.TargetSpeedMps;
        FrontSlipRad = limit.FrontSlipRad;
        return UpdateRecovery(dt, observation.ForwardSpeedMps, speed, limit.TargetSpeedMps, HeadingErrorRad, observation.EngineRpm, out DriverInputs recovery)
            ? recovery : command;
    }
}
