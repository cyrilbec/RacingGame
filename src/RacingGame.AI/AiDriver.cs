using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.AI;

/// <summary>
/// A virtual driver that follows a <see cref="RacingLine"/> at the speeds of a <see cref="SpeedProfile"/>. It is an
/// <see cref="IDriverCommandSource"/> like a wheel or a replay, so the session drives any vehicle with it, in a test or
/// in the game. It reads only the <see cref="DriverObservation"/> (pose, speed, yaw rate): no solver internals.
/// </summary>
public sealed class AiDriver : IDriverCommandSource
{
    private const float Gravity = DriverCapability.Gravity;
    private readonly VehicleSpecs _specs;
    private readonly RacingLine _line;
    private readonly DriverCapability _capability;
    private readonly float[] _target;
    private readonly Vector2[] _tangent;
    private bool _placed;
    private int _index, _gear = 1;
    private float _shiftCooldown, _filteredLateralG, _throttle, _brake, _wheel, _filteredYawError;
    private bool _hasWheel;
    private float _stuckSeconds, _recoverySeconds;
    private bool _recovering;
    private readonly WetGripField? _wetGrip;
    private float _wetClock = WetGripField.RefreshSeconds;

    /// <param name="wetGrip">Water on the track under the line; when given, the profile is recomputed from it every
    /// <see cref="WetGripField.RefreshSeconds"/> of simulated time (and at the first command). Null leaves the dry profile untouched.</param>
    /// <param name="speedScale">Optional coefficient per node on the cornering limit of the speed profile (see
    /// <see cref="SpeedProfile.Compute(RacingLine, DriverCapability, float, IReadOnlyList{float}?)"/>); null leaves the profile as is.</param>
    public AiDriver(in VehicleSpecs specs, RacingLine line, DriverCapability capability, float pace = 1f,
        IReadOnlyList<float>? speedScale = null, WetGripField? wetGrip = null)
    {
        RequireDrivable(in specs);
        _specs = specs;
        _line = line;
        _capability = capability;
        _target = SpeedProfile.Compute(line, capability, pace, speedScale);
        _wetGrip = wetGrip;
        _tangent = Tangents(line);
        Pace = pace;
        SpeedScale = speedScale is null ? null : [.. speedScale];
    }

    /// <summary>
    /// A driver in trajectory mode: it follows the line of <paramref name="trajectory"/> (an <see cref="OptimalTrajectory"/>, or the raw
    /// solver trajectory turned into one) with its feed-forward of steering and of throttle and brake, read 0.1 s ahead, on top of the
    /// usual feedback. <paramref name="speedFactor"/> scales the speeds asked (1 is the optimal lap); the steering and longitudinal
    /// feed-forward follow it as the square of the speed.
    /// </summary>
    public AiDriver(in VehicleSpecs specs, OptimalTrajectory trajectory, DrivableCorridor corridor, float speedFactor = 1f)
    {
        RequireDrivable(in specs);
        if (!(speedFactor > 0f) || !float.IsFinite(speedFactor)) throw new ArgumentOutOfRangeException(nameof(speedFactor), "The speed factor must be positive.");
        _specs = specs;
        _line = new RacingLine(corridor, trajectory.LineOffsetsMeters);
        _capability = trajectory.Capability;
        _feedforward = new TrajectoryFeedforward(corridor, trajectory, specs.WheelbaseMeters, specs.SteeringRatio);
        _target = [.. trajectory.TargetSpeedMps.Select(v => v * speedFactor)];
        _tangent = Tangents(_line);
        SpeedFactor = speedFactor;
        Pace = trajectory.Pace;
    }

    private static void RequireDrivable(in VehicleSpecs specs)
    {
        if (specs.ForwardGearRatios is not { Length: > 0 } || specs.WheelbaseMeters <= 0 || specs.SteeringRatio <= 0)
            throw new ArgumentException("The vehicle needs gear ratios, a wheelbase and a steering ratio to be driven.");
    }

    /// <summary>Direction of the line at every node, over the neighbouring nodes (so it varies smoothly between them).</summary>
    private static Vector2[] Tangents(RacingLine line)
    {
        DrivableCorridor corridor = line.Corridor;
        Vector2[] tangent = new Vector2[corridor.Count];
        for (int i = 0; i < tangent.Length; i++)
        {
            Vector2 chord = line.Points[corridor.Index(i + 1)] - line.Points[corridor.Index(i - 1)];
            tangent[i] = chord.LengthSquared() > 1e-9f ? Vector2.Normalize(chord) : Vector2.UnitX;
        }
        return tangent;
    }

    /// <summary>Gain of the speed error on the throttle and brake in trajectory mode, per m/s: the feed-forward does the rest.</summary>
    private const float TrajectorySpeedGain = .25f;
    private readonly TrajectoryFeedforward? _feedforward;
    /// <summary>Factor on the speeds of the trajectory (trajectory mode); 1 otherwise.</summary>
    public float SpeedFactor { get; } = 1f;
    /// <summary>True when the driver follows a trajectory with feed-forward.</summary>
    public bool HasTrajectory => _feedforward is not null;

    /// <summary>Fastest the commanded steering-wheel angle may change, in rad/s (the angle at the wheel, not at the road wheels);
    /// zero removes the limit. A hand turns a wheel at about 4 rad/s; the default is looser so the driver keeps up with a
    /// car that rotates quickly, but it still removes the jumps a bump or a kerb would cause.</summary>
    public float MaxWheelRateRadPerSec { get; init; } = 16f;
    /// <summary>Time constant of the filter on the yaw-rate error that feeds the steering damping, in seconds.</summary>
    public float YawDampingFilterSeconds { get; init; } = .04f;
    public float Pace { get; }
    /// <summary>Coefficient per node applied to the cornering limit of the profile; null when none was given.</summary>
    public IReadOnlyList<float>? SpeedScale { get; }
    public RacingLine Line => _line;
    public bool ReadsSharedTrackState => _wetGrip is not null;
    /// <summary>Heading error of the last command (desired minus actual yaw), in radians; a large value means the car is spinning.</summary>
    public float HeadingErrorRad { get; private set; }
    /// <summary>Yaw rate minus the one the path asks for at the last command, in rad/s: the car rotates more or less than the line.</summary>
    public float YawErrorRadPerSec { get; private set; }
    /// <summary>Target speed read ahead of the vehicle at the last command, in m/s.</summary>
    public float TargetSpeedMps { get; private set; }
    /// <summary>True while the driver restarts a stalled engine or backs out of a spot it cannot leave forward.</summary>
    public bool IsRecovering => _recovering;
    public IReadOnlyList<float> TargetSpeeds => _target;
    /// <summary>Node of the line the vehicle is currently closest to.</summary>
    public int NodeIndex => _index;
    /// <summary>Laps of a loop completed since the last reset (node zero passed).</summary>
    public int LoopsCompleted { get; private set; }
    /// <summary>Distance covered along the line since the first node it was placed on, in metres.</summary>
    public float ProgressMeters => LoopsCompleted * _line.Corridor.LengthMeters + _index * _line.Corridor.SpacingMeters - _startIndex * _line.Corridor.SpacingMeters;
    /// <summary>Signed distance from the line to the vehicle, positive to the left of the line, at the last command.</summary>
    public float OffLineMeters { get; private set; }
    private int _startIndex;

    public void Reset()
    {
        _placed = false;
        _gear = 1;
        _shiftCooldown = _filteredLateralG = _throttle = _brake = _wheel = _filteredYawError = 0;
        _hasWheel = false;
        _stuckSeconds = _recoverySeconds = 0;
        _recovering = false;
        LoopsCompleted = 0;
        _wetClock = WetGripField.RefreshSeconds;
        OffLineMeters = HeadingErrorRad = YawErrorRadPerSec = TargetSpeedMps = 0;
    }

    public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
    {
        if (observation.Kinematics is not { } body)
            throw new InvalidOperationException("AiDriver needs the pose of the vehicle: use a session observation.");
        DrivableCorridor corridor = _line.Corridor;
        IReadOnlyList<Vector2> line = _line.Points;
        float dt = step.DeltaSeconds;
        if (_wetGrip is not null) RefreshWetProfile(dt);
        Vector2 point = new(body.PositionMeters.X, body.PositionMeters.Y);
        float speed = body.LinearVelocityMps.Length();

        if (!_placed)
        {
            _index = 0;
            for (int i = 1; i < corridor.Count; i++)
                if (Vector2.DistanceSquared(point, line[i]) < Vector2.DistanceSquared(point, line[_index])) _index = i;
            _startIndex = _index;
            _placed = true;
        }
        // Advance along the ordered line: a global nearest-point search could jump to another stretch of a tight circuit.
        while (true)
        {
            int next = corridor.Index(_index + 1);
            if (next == _index || Vector2.DistanceSquared(point, line[next]) >= Vector2.DistanceSquared(point, line[_index])) break;
            _index = next;
            if (_index == 0 && corridor.IsLoop) LoopsCompleted++;
        }

        Vector3 forward = Vector3.Transform(Vector3.UnitX, body.Orientation);
        Vector2 heading = Vector2.Normalize(new(forward.X, forward.Y));
        // Everything the controller reads from the line is interpolated at the position of the car between two nodes:
        // a value taken at the nearest node changes by steps every few metres, and the steering ratio turns each step
        // into a jump of the wheel.
        float s = FractionalNode(point);
        int node = (int)MathF.Floor(s);
        float fraction = s - node;
        Vector2 along = Vector2.Lerp(_tangent[corridor.Index(node)], _tangent[corridor.Index(node + 1)], fraction);
        along = along.LengthSquared() > 1e-8f ? Vector2.Normalize(along) : _tangent[corridor.Index(node)];
        Vector2 left = new(-along.Y, along.X);
        Vector2 onLine = Vector2.Lerp(line[corridor.Index(node)], line[corridor.Index(node + 1)], fraction);
        float lateralError = Vector2.Dot(onLine - point, left);
        OffLineMeters = -lateralError;

        // Line tracking with a short preview: curvature feed-forward, heading and lateral-offset feedback, and yaw
        // damping. A far pure-pursuit target reacts too slowly for a car rotating on the brakes.
        // Trajectory mode reads the curvature where the car is: the preview belongs to the feed-forward, and a yaw reference taken
        // further ahead would make the yaw damping fight it at every change of curvature.
        float pathCurvature = Interpolate(_line.Curvature, _feedforward is null ? s + 1f + speed * .12f / corridor.SpacingMeters : s);
        float desiredYaw = MathF.Atan2(along.Y, along.X) + MathF.Atan(lateralError / (8f + .3f * speed));
        float headingError = MathF.IEEERemainder(desiredYaw - MathF.Atan2(heading.Y, heading.X), MathF.Tau);
        // Trajectory mode: the kinematic term is part of the wheel feed-forward added below.
        float steer = _feedforward is null ? MathF.Atan(_specs.WheelbaseMeters * pathCurvature) + .8f * headingError : .8f * headingError;
        float yawError = body.YawRateRadPerSec - speed * pathCurvature;
        // The damping reads the yaw rate through a short filter: the steering ratio multiplies the vibration that kerbs and
        // bumps put on it, which would shake the wheel at every surface irregularity.
        _filteredYawError = _hasWheel ? _filteredYawError + (yawError - _filteredYawError) * (dt / (YawDampingFilterSeconds + dt)) : yawError;
        steer -= .2f * _filteredYawError;
        HeadingErrorRad = headingError;
        YawErrorRadPerSec = yawError;

        float preview = _feedforward is null ? s + 1f + speed * .1f / corridor.SpacingMeters : s + speed * TrajectoryFeedforward.PreviewSeconds / corridor.SpacingMeters;
        float targetSpeed = Interpolate(_target, preview), nextSpeed = Interpolate(_target, preview + 1f);
        if (UpdateRecovery(dt, observation.ForwardSpeedMps, speed, targetSpeed, headingError, observation.EngineRpm, out DriverInputs recovery))
        {
            TargetSpeedMps = targetSpeed;
            return recovery;
        }
        float required = (nextSpeed * nextSpeed - targetSpeed * targetSpeed) / (2 * corridor.SpacingMeters);
        float error = targetSpeed - speed;
        TargetSpeedMps = targetSpeed;
        float wantedThrottle = 0, wantedBrake = 0;
        // Drive and brake force only within the grip left by the cornering load (friction ellipse).
        float lateralUse = Math.Clamp(_filteredLateralG * Gravity / _capability.LateralMps2(speed), 0f, 1f);
        float available = MathF.Sqrt(MathF.Max(.05f, 1 - lateralUse * lateralUse));
        if (_feedforward is not null)
        {
            // Trajectory mode: the stored command, plus a correction on the speed error.
            float command = _feedforward.Longitudinal(s, speed, SpeedFactor) + TrajectorySpeedGain * error;
            if (command < 0f)
            {
                wantedBrake = MathF.Min(1f, -command);
                if (MathF.Abs(yawError) > .15f) wantedBrake *= .6f;
            }
            else
            {
                wantedThrottle = MathF.Min(MathF.Min(1f, command), MathF.Max(.15f, available));
                if (MathF.Abs(yawError) > .12f) wantedThrottle *= .5f;
            }
        }
        else if (error < -.5f || (required < -1.5f && error < 1f))
        {
            wantedBrake = Math.Clamp(MathF.Max(0, -required) / _capability.Deceleration(speed) + .2f * -error, 0f, 1f);
            // The profile already accounts for the friction ellipse; only back off when the car rotates too fast.
            if (MathF.Abs(yawError) > .15f) wantedBrake *= .6f;
        }
        else
        {
            wantedThrottle = Math.Clamp(MathF.Max(0, required) / _capability.Acceleration(speed) + .25f * error + .15f, 0f, 1f);
            wantedThrottle = MathF.Min(wantedThrottle, MathF.Max(.15f, available));
            if (MathF.Abs(yawError) > .12f) wantedThrottle *= .5f;
        }
        _throttle = Approach(_throttle, wantedThrottle, (wantedThrottle > _throttle ? 4f : 8f) * dt);
        _brake = Approach(_brake, wantedBrake, 10f * dt);

        _shiftCooldown = MathF.Max(0, _shiftCooldown - dt);
        // Downshift only once the actual speed allows it, as a driver does on the brakes.
        int wanted = RequiredGear(speed);
        if (_shiftCooldown <= 0 && wanted != _gear)
        {
            _gear += Math.Sign(wanted - _gear);
            _shiftCooldown = .22f;
        }
        float lateralG = MathF.Abs(body.YawRateRadPerSec * speed) / Gravity;
        _filteredLateralG += (lateralG - _filteredLateralG) * MathF.Min(1f, dt / .2f);
        // The wheel turns at a limited rate, as under a pair of hands: a kerb or a bump that jolts the yaw rate must not
        // snap the wheel in one step. The first command of an attempt is not limited (the wheel starts where it is told).
        float wheel = steer * _specs.SteeringRatio;
        if (_feedforward is not null) wheel += _feedforward.Steer(s, speed);
        if (MaxWheelRateRadPerSec > 0f && _hasWheel)
            wheel = Approach(_wheel, wheel, MaxWheelRateRadPerSec * dt);
        _wheel = wheel;
        _hasWheel = true;
        return new DriverInputs
        {
            RequestedGear = _gear,
            SteeringWheelAngleRad = wheel,
            Throttle = _throttle,
            Brake = _brake,
        };
    }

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
            _stuckSeconds = speed < 1f && targetSpeed > 8f ? _stuckSeconds + dt : 0f;
            if (_stuckSeconds < StuckSeconds) return false;
            _recovering = true;
            _recoverySeconds = 0f;
        }
        _recoverySeconds += dt;
        bool running = engineRpm > _specs.EngineIdleRpm * .6f;
        bool aligned = running && _recoverySeconds > 1f && (MathF.Abs(headingError) < .5f || _recoverySeconds > MaxRecoverySeconds);
        if (aligned && MathF.Abs(forwardSpeed) > .5f)
        {
            // The gearbox refuses a forward gear while the car still rolls backwards: stop first.
            _wheel = Approach(_wheel, 0f, MaxWheelRateRadPerSec * dt);
            inputs = new DriverInputs { RequestedGear = -1, SteeringWheelAngleRad = _wheel, Brake = 1f };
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
        inputs = running
            ? new DriverInputs { RequestedGear = -1, SteeringWheelAngleRad = wheel, Throttle = .4f }
            : new DriverInputs { RequestedGear = 0, SteeringWheelAngleRad = wheel, RestartEngine = true };
        return true;
    }

    /// <summary>Time at a standstill before the driver considers itself stuck, in seconds.</summary>
    public float StuckSeconds { get; init; } = 2f;
    /// <summary>Longest back-out before the driver tries the line forward again, in seconds.</summary>
    public float MaxRecoverySeconds { get; init; } = 4f;

    /// <summary>Re-reads the water under the line every few simulated seconds and rebuilds the speed profile in place.</summary>
    private void RefreshWetProfile(float dt)
    {
        _wetClock += dt;
        if (_wetClock < WetGripField.RefreshSeconds) return;
        _wetClock = 0f;
        _wetGrip!.Refresh();
        SpeedProfile.Fill(_target, _line, _capability, Pace, SpeedScale, _wetGrip.Grip, _wetGrip.SpeedCap);
    }

    /// <summary>
    /// Position of the vehicle along the line as a fractional node index around the nearest node: the projection on the
    /// segment ahead of it, or on the segment behind when it has not reached the node yet.
    /// </summary>
    private float FractionalNode(Vector2 point)
    {
        DrivableCorridor corridor = _line.Corridor;
        IReadOnlyList<Vector2> line = _line.Points;
        Vector2 here = line[_index], ahead = line[corridor.Index(_index + 1)];
        Vector2 forwardSegment = ahead - here;
        float forwardLength = forwardSegment.LengthSquared();
        float t = forwardLength > 1e-9f ? Vector2.Dot(point - here, forwardSegment) / forwardLength : 0f;
        if (t >= 0f) return _index + MathF.Min(t, 1f);
        int previousIndex = corridor.Index(_index - 1);
        if (previousIndex == _index) return _index; // start of an open course
        Vector2 previous = line[previousIndex], backSegment = here - previous;
        float backLength = backSegment.LengthSquared();
        float u = backLength > 1e-9f ? Vector2.Dot(point - previous, backSegment) / backLength : 1f;
        return _index - 1 + Math.Clamp(u, 0f, 1f);
    }

    /// <summary>A per-node value read at a fractional node index, wrapped on a loop and held at the ends of an open course.</summary>
    private float Interpolate(IReadOnlyList<float> values, float position)
    {
        DrivableCorridor corridor = _line.Corridor;
        int node = (int)MathF.Floor(position);
        return float.Lerp(values[corridor.Index(node)], values[corridor.Index(node + 1)], position - node);
    }

    private int RequiredGear(float speed)
    {
        float[] ratios = _specs.ForwardGearRatios!;
        float wheelRpm = speed / (_specs.WheelRadiusMeters * .97f) * 60f / MathF.Tau;
        for (int g = 1; g <= ratios.Length; g++)
            if (wheelRpm * ratios[g - 1] * _specs.FinalDriveRatio < _specs.EngineRedlineRpm * .94f) return g;
        return ratios.Length;
    }

    private static float Approach(float value, float target, float step) =>
        value < target ? MathF.Min(target, value + step) : MathF.Max(target, value - step);
}
