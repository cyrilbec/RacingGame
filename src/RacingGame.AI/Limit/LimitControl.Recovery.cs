using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.AI.Limit;

public sealed partial class LimitControl
{
    /// <summary>Heading error from which the car is spinning (the threshold of <c>LapSimulation</c>), and the one under which it drives again, in radians.</summary>
    public const float SpinRad = 1.3f, RecoveredRad = .5f;
    /// <summary>Speed under which a car that spins stops braking and turns, in m/s.</summary>
    public const float TurnSpeedMps = 5f;
    /// <summary>Distance outside the line under which the driver does not lose any of its share, and the share lost per metre beyond it (<c>contrat-hors-ligne.md</c>, § 2).</summary>
    public const float FreeReturnMeters = 1.5f, ReturnSlope = .09f;
    /// <summary>Distance from its station beyond which the car is looked for again around it, and how far in each direction, in metres.</summary>
    public const float LostMeters = 15f, SearchMeters = 150f;
    /// <summary>Distance driven by cold tyres before the four are in their window, in metres (measured on Sebring at 20 °C without blankets, the longest of the four cars of the content: about 8 790 m for the GT3 R, 8 330 m for the Cup at physics revision 22, <c>IaLimiteScenarios.WarmUpDistance</c>).</summary>
    public const float ColdTireMeters = 9000f;
    /// <summary>Acceleration asked per m/s over a speed cap imposed from outside, in 1/s.</summary>
    public const float CapGain = 10f;
    /// <summary>How far under an imposed cap the car aims, in m/s.</summary>
    public const float CapMarginMps = 1f;
    /// <summary>Speed over a cap above which the brakes are fully pressed, in m/s.</summary>
    public const float CapBandMps = 2f;
    /// <summary>Share of the shift seen from the look-ahead point: the shifted line is steered to over a shorter distance than an error against the line (the shift is a decision, not a drift).</summary>
    public const float ShiftReach = .7f;

    /// <summary>Safeguard of the shifted curvature: the radius of the line followed is at least half of the one of the line.</summary>
    private const float MinShiftRadius = .5f;

    /// <summary>Curvature of a line shifted by <paramref name="shift"/> to the left (positive curvature to the left): <c>κ / (1 − κ d)</c>, the radius at least half of the line's (<c>contrat-hors-ligne.md</c>, § 1).</summary>
    public static float ShiftedCurvature(float curvature, float shift) => curvature / MathF.Max(1f - curvature * shift, MinShiftRadius);

    /// <summary>Factor on the speed aimed at on a line shifted to the inside of a bend: <c>min(1, √(1 − κ d))</c> (<c>contrat-hors-ligne.md</c>, § 1).</summary>
    public static float ShiftedSpeedScale(float curvature, float shift) => MathF.Min(1f, MathF.Sqrt(MathF.Max(1f - curvature * shift, MinShiftRadius)));

    /// <summary>Share of the driver kept at <paramref name="errorMeters"/> from the line it follows: 1 up to <see cref="FreeReturnMeters"/>, then 0.09 less per metre, at least 0.5 (<c>contrat-hors-ligne.md</c>, § 2).</summary>
    public static float ReturnShare(float errorMeters) =>
        MathF.Abs(errorMeters) > FreeReturnMeters ? Math.Clamp(1f - ReturnSlope * (MathF.Abs(errorMeters) - FreeReturnMeters), .5f, 1f) : 1f;

    private void UpdateState(float headError, float speed)
    {
        LimitState before = _state;
        switch (_state)
        {
            case LimitState.Drive:
                if (headError > SpinRad) _state = speed > TurnSpeedMps ? LimitState.Slide : LimitState.Turn;
                break;
            case LimitState.Slide:
                if (headError < RecoveredRad) _state = LimitState.Drive;
                else if (speed <= TurnSpeedMps) _state = LimitState.Turn;
                break;
            default:
                if (headError < RecoveredRad) _state = LimitState.Drive;
                break;
        }
        if (_state == before) return;
        // Whatever the new state, the slip regulators and the speed filters start again from what the car does now.
        _throttleRegulator = _brakeRegulator = SlipRegulator.Released;
        _hasSpeed = false;
        _lateral = 0f;
        if (_state == LimitState.Turn) _gears = GearSelector.First;
        else if (before == LimitState.Turn) Interrupt();
    }

    /// <summary>Forgets the turn in progress: another driver of the car (the back-out of <see cref="AiDriver"/>) has just moved it, the next turn starts from the standstill.</summary>
    public void Interrupt()
    {
        _turnDirection = 0f;
        _turnBackwards = _turnStopping = _turnCommitted = false;
    }

    /// <summary>The car spins or has stopped facing away from its line: slide, then turn, until its nose is back near the direction of the line (<c>contrat-hors-ligne.md</c>, § 4).</summary>
    private DriverInputs Recover(float dt, Vector2 point, float speed, float forwardSpeed, float headError, Vector2 velocity, float yaw, float maxWheelRate)
    {
        float lockAngle = _specs.EffectiveMaximumRoadWheelAngleRadians;
        CourseErrorRad = headError;
        YawErrorRadPerSec = 0f;
        FrontSlipRad = RearSlipRad = LockSlip = SpinSlip = 0f;
        FrontLimited = false;
        float steer, throttle, brake;
        int gear;
        if (_state == LimitState.Slide)
        {
            // The wheel goes where the car goes: toward the direction of travel, seen from the nose (from the tail when the car runs backwards).
            float travel = MathF.IEEERemainder(MathF.Atan2(velocity.Y, velocity.X) - yaw, MathF.Tau);
            if (MathF.Abs(travel) > MathF.PI / 2f) travel -= MathF.CopySign(MathF.PI, travel);
            steer = lockAngle * Math.Clamp(travel / .3f, -1f, 1f);
            (throttle, brake, gear) = (0f, .5f, _gears.Gear);
            TargetSpeedMps = _course.Speeds(0, 0)[_station];
        }
        else
        {
            (steer, throttle, brake, gear) = Turn(point, speed, forwardSpeed, headError, yaw, lockAngle);
            TargetSpeedMps = TurnTargetMps;
        }
        (_throttle, _brake) = (throttle, brake);
        float wheel = steer * _specs.SteeringRatio;
        _wheel = maxWheelRate > 0f ? Math.Clamp(wheel, _wheel - maxWheelRate * dt, _wheel + maxWheelRate * dt) : wheel;
        return new DriverInputs { RequestedGear = gear, SteeringWheelAngleRad = _wheel, Throttle = throttle, Brake = brake };
    }

    /// <summary>Number of times the turn has put the car in reverse since <see cref="Reset"/> (tools and tests; the back-outs of <see cref="AiDriver"/> are counted by it).</summary>
    public int TurnReversals { get; private set; }

    /// <summary>The driver at a standstill or nearly, nose away from its line: turns at full lock toward the side of the corridor with most room, forward until the nose
    /// is at the edge, then in reverse with the opposite lock until the tail is, and so on (a three-point turn), until the nose is back near the line.</summary>
    private (float Steer, float Throttle, float Brake, int Gear) Turn(Vector2 point, float speed, float forwardSpeed, float headError, float yaw, float lockAngle)
    {
        if (_turnDirection == 0f) (_turnDirection, _turnBackwards, _turnStopping, _turnCommitted) = (TurnSide(point, headError, yaw), false, false, true);
        float way = _turnBackwards ? -1f : 1f;
        // A move starts whatever the edge says (a car at both edges would only change its mind): the edge counts once the car rolls.
        if (_turnCommitted && speed > CommittedMps) _turnCommitted = false;
        if (!_turnStopping && !_turnCommitted && Beyond(point, yaw, way, speed)) _turnStopping = true;
        if (_turnStopping)
        {
            // Stopped in neutral (the gearbox refuses another way round while the car rolls), the wheel already at the lock of the next move.
            if (speed < StoppedMps)
            {
                (_turnStopping, _turnCommitted) = (false, true);
                _turnBackwards = !_turnBackwards;
                if (_turnBackwards) TurnReversals++;
            }
            return (-_turnDirection * -way * lockAngle, 0f, 1f, 0);
        }
        // Forward the nose turns toward the line when the wheel goes against the heading error; in reverse it is the other way round.
        float steer = -way * _turnDirection * lockAngle;
        float along = MathF.Abs(forwardSpeed);
        return (steer, Math.Clamp(.3f * (TurnSpeedMps - 1f - along), 0f, TurnThrottle), along > TurnSpeedMps ? .3f : 0f, _turnBackwards ? -1 : 1);
    }

    /// <summary>Side toward which the nose sweeps: +1 to the left of the line (the wheel turns right), −1 to the right. The shorter way round, except for a nose
    /// nearly opposite to the line, where both are as short and the side with more room wins.</summary>
    private float TurnSide(Vector2 point, float headError, float yaw)
    {
        if (MathF.Abs(headError) < OppositeRad) return MathF.Sign(headError);
        DrivableCorridor corridor = _path.Corridor;
        int node = (int)_path.NodeAt[_station];
        Vector2 centre = corridor.Centre(node), along = Vector2.Normalize(corridor.Centre(node + 1) - corridor.Centre(node - 1)), right = new(along.Y, -along.X);
        float offset = Vector2.Dot(point - centre, right);
        float room = (offset - corridor.LowerOffset(node)) - (corridor.UpperOffset(node) - offset);
        return room >= 0f ? 1f : -1f;
    }

    /// <summary>A corner of the end of the car that leads (<paramref name="way"/> 1: nose, −1: tail), carried on by the distance the car needs to stop, is within <see cref="EdgeStopMeters"/>
    /// of the edge of the tarmac. The limits of the corridor are those of the centre of the car, which keeps its half width from the edge: the edge is the limit plus the half width.</summary>
    private bool Beyond(Vector2 point, float yaw, float way, float speed)
    {
        DrivableCorridor corridor = _path.Corridor;
        int node = (int)_path.NodeAt[_station];
        Vector2 centre = corridor.Centre(node), along = Vector2.Normalize(corridor.Centre(node + 1) - corridor.Centre(node - 1)), right = new(along.Y, -along.X);
        Vector2 heading = new Vector2(MathF.Cos(yaw), MathF.Sin(yaw)) * way, normal = new(-heading.Y, heading.X);
        float half = TrackLimitsExtensions.CarHalfWidthMeters(in _specs);
        Vector2 lead = point + heading * (TurnReachShare * _specs.WheelbaseMeters + speed * speed / TurnBrakingMps2);
        float upper = corridor.UpperOffset(node) + half - EdgeStopMeters, lower = corridor.LowerOffset(node) - half + EdgeStopMeters;
        float left = Vector2.Dot(lead + normal * half - centre, right), rightSide = Vector2.Dot(lead - normal * half - centre, right);
        return left > upper || left < lower || rightSide > upper || rightSide < lower;
    }

    /// <summary>Engine speed, as a share of the idle, under which the engine counts as stalled and over which it counts as running again.</summary>
    public const float StalledShare = .45f, RunningShare = .85f;

    /// <summary>True while the engine is stalled, whatever the state: a driver does not wait for a stall to be noticed, the clutch goes and the starter is pressed (<c>contrat-hors-ligne.md</c>, § 4).</summary>
    public bool Stalled => _stalled;

    private bool UpdateStall(float engineRpm)
    {
        float idle = _specs.EngineIdleRpm;
        bool was = _stalled;
        _stalled = engineRpm < (was ? RunningShare : StalledShare) * idle;
        // The engine is back: the gearbox starts again from the first, the pedals from what the car does now.
        if (was && !_stalled)
        {
            _gears = GearSelector.First;
            _throttleRegulator = _brakeRegulator = SlipRegulator.Released;
            _throttle = _brake = 0f;
        }
        return _stalled;
    }

    /// <summary>Neutral, starter, no throttle; the brake holds a car that rolls.</summary>
    private DriverInputs Restart(float speed)
    {
        (_throttle, _brake) = (0f, speed > 1f ? .5f : 0f);
        return new DriverInputs { RequestedGear = 0, SteeringWheelAngleRad = _wheel, Brake = _brake, RestartEngine = true };
    }

    /// <summary>Speed under which the slip of the driven wheels does not cut the throttle (taking off), in m/s.</summary>
    public const float LaunchMps = 3f;

    /// <summary>Speed backwards over which the driver stops before it drives forward again, in m/s.</summary>
    public const float RollingBackMps = .5f;

    /// <summary>Neutral and full brakes.</summary>
    private DriverInputs Halt()
    {
        (_throttle, _brake) = (0f, 1f);
        _throttleRegulator = _brakeRegulator = SlipRegulator.Released;
        _gears = GearSelector.First;
        return new DriverInputs { RequestedGear = 0, SteeringWheelAngleRad = _wheel, Brake = 1f };
    }

    /// <summary>Distance from the edge of the tarmac at which the end of a car that turns stops, in metres.</summary>
    public const float EdgeStopMeters = .3f;
    /// <summary>Speed over which a move of the turn counts as started, in m/s.</summary>
    public const float CommittedMps = 1f;
    /// <summary>Share of the wheelbase between the centre of the car and its leading end, braking taken at this deceleration in m/s², speed under which the car is stopped in m/s, throttle of the turn.</summary>
    public const float TurnReachShare = .9f, TurnBrakingMps2 = 12f, StoppedMps = .3f, TurnThrottle = 1f;
    /// <summary>Heading error from which the nose is taken for opposite to the line, in radians.</summary>
    public const float OppositeRad = 2.6f;

    /// <summary>Speed aimed at while turning, in m/s: more than the 8 m/s under which a car is not considered stuck, so that one that cannot move backs out (<see cref="AiDriver"/>).</summary>
    public const float TurnTargetMps = 10f;
}
