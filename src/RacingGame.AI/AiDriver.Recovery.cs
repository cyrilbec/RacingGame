using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.AI;

/// <summary>Recovery of <see cref="AiDriver"/>: restart of a stalled engine and back-out of a spot the car cannot leave forward.</summary>
public sealed partial class AiDriver
{
    /// <summary>Set by the line follower from the last observation (<see cref="DirectionRefused"/>); the driver at the limit never sets it.</summary>
    private bool _directionRefused;

    /// <summary>
    /// A spin or a hit can leave the car nose-in against a wall, engine stalled: the line controller then holds the throttle
    /// forever. After <see cref="StuckSeconds"/> at a standstill with a target speed to reach, the driver restarts the
    /// engine (neutral, starter) and backs out while turning the nose back toward the line, then resumes the line.
    /// </summary>
    private bool UpdateRecovery(float dt, float forwardSpeed, float speed, float targetSpeed, float headingError, float engineRpm, out DriverInputs inputs)
    {
        inputs = default;
        if (!_recovering)
        {
            _sinceRecoveryMeters += speed * dt;
            _stuckSeconds = speed < 1f && targetSpeed > 8f ? _stuckSeconds + dt : 0f;
            if (_stuckSeconds < StuckSeconds) return false;
            _recovering = true;
            _recoverySeconds = 0f;
            RecoveryCount++;
            // Rank of the back-out: it counts from the last time the car drove 100 m without one.
            _recoveryRank = _sinceRecoveryMeters >= 100f ? 1 : _recoveryRank + 1;
            _sinceRecoveryMeters = 0f;
        }
        _recoverySeconds += dt;
        bool running = engineRpm > _specs.EngineIdleRpm * .6f;
        // The driver at the limit backs out for longer each time it is stuck again within 100 m: 4, 8, then 12 s at most.
        float longest = Limit is null ? MaxRecoverySeconds : MaxRecoverySeconds * MathF.Min(_recoveryRank, 3);
        bool aligned = running && _recoverySeconds > 1f && (MathF.Abs(headingError) < .5f || _recoverySeconds > longest);
        if (aligned && MathF.Abs(forwardSpeed) > .5f)
        {
            // The gearbox refuses a forward gear while the car still rolls backwards: stop first.
            _wheel = Approach(_wheel, 0f, MaxWheelRateRadPerSec * dt);
            // The driver at the limit brakes in neutral: with the reverse engaged the wheels would drag the engine to a stall.
            inputs = new DriverInputs { RequestedGear = Limit is null ? -1 : 0, SteeringWheelAngleRad = _wheel, Brake = 1f };
            return true;
        }
        if (aligned)
        {
            _recovering = false;
            _stuckSeconds = 0f;
            _gear = 1;
            _throttle = _brake = 0f;
            _shiftCooldown = .22f;
            return false;
        }
        // Reversing swaps the sense of the steering: the nose turns toward the line when the wheel turns away from the error.
        float steer = Math.Clamp(-1.5f * headingError, -.5f, .5f);
        float wheel = steer * _specs.SteeringRatio;
        if (MaxWheelRateRadPerSec > 0f && _hasWheel) wheel = Approach(_wheel, wheel, MaxWheelRateRadPerSec * dt);
        _wheel = wheel;
        // A car held against a wall under throttle spins its driven wheels, and the gearbox refuses the reverse for as long as they turn forward:
        // the throttle comes off and the brakes stop them.
        inputs = !running
            ? new DriverInputs { RequestedGear = 0, SteeringWheelAngleRad = wheel, RestartEngine = true }
            : _directionRefused
                ? new DriverInputs { RequestedGear = -1, SteeringWheelAngleRad = wheel, Brake = 1f }
                : new DriverInputs { RequestedGear = -1, SteeringWheelAngleRad = wheel, Throttle = Limit is null ? .4f : Math.Clamp(.3f * (4f - MathF.Abs(forwardSpeed)), 0f, 1f) };
        return true;
    }

    /// <summary>The gearbox refuses to go from forward to reverse, or back, because the driven wheels still turn the other way.</summary>
    private static bool DirectionRefused(in DriverObservation observation) =>
        observation.GearChange is { Refusal: GearEngagementRefusal.Overrev } change && change.RequestedGear * change.EngagedGear < 0;

    /// <summary>Time at a standstill before the driver considers itself stuck, in seconds.</summary>
    public float StuckSeconds { get; init; } = 2f;
    /// <summary>Longest back-out before the driver tries the line forward again, in seconds.</summary>
    public float MaxRecoverySeconds { get; init; } = 4f;
}
