using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.AI.Limit;

/// <summary>Gains of <see cref="LimitControl"/>. The defaults hold for every car measured by the envelope; nothing here depends on a circuit.</summary>
public sealed record LimitGains
{
    /// <summary>Steering per radian of course error (heading plus steady sideslip against the line).</summary>
    public float Course { get; init; } = .8f;
    /// <summary>Distance over which a lateral error is steered out, in metres: base and growth per m/s.</summary>
    public float LookAheadMeters { get; init; } = 8f;
    public float LookAheadSeconds { get; init; } = .3f;
    /// <summary>Steering per rad/s of yaw rate in excess of the line.</summary>
    public float YawDamping { get; init; } = .12f;
    /// <summary>Lead of the steering feedforward and of the speed reading, in seconds: the time the tyres and the pedals take to act.</summary>
    public float SteerLeadSeconds { get; init; } = .08f;
    public float SpeedLeadSeconds { get; init; } = .06f;
    /// <summary>Acceleration asked per m/s of speed error, in 1/s.</summary>
    public float Speed { get; init; } = 2.5f;
    /// <summary>Front and rear slip angles allowed over those of the steady limit, as a ratio, plus a constant (radians).</summary>
    public float SlipMargin { get; init; } = 1.15f;
    public float SlipMarginRad { get; init; } = .006f;
    /// <summary>Slip ratio held by the driver on the brakes and on the throttle.</summary>
    public float SlipTarget { get; init; } = .08f;
    /// <summary>Deceleration added per metre the car runs wide of the line in a corner, in 1/s², past <see cref="WideFreeMeters"/>.</summary>
    public float WideLift { get; init; } = 4f;
    public float WideFreeMeters { get; init; } = .25f;
    /// <summary>Weight of the measured sideslip against the steady one in the course error (0: steady only, robust; 1: the true course).</summary>
    public float MeasuredSideslip { get; init; }
    /// <summary>Share of the drive left by the envelope at the lateral acceleration in use.</summary>
    public float DriveUse { get; init; } = 1f;
    /// <summary>Highest share of the lateral limit the brakes make room for when the car enters a corner too fast.</summary>
    public float TrailShare { get; init; } = .9f;
}

/// <summary>
/// Driver at the limit of the grip (Kapania and Gerdes, 2015): the steering is a feedforward read from the measured steady state of the car (angle and
/// sideslip at the lateral acceleration of the line, brakes and throttle included), corrected by a look-ahead error built on the direction of travel
/// rather than on the nose of the car. The pedals follow the speed profile of the same envelope and are held at the slip of the best grip by the
/// wheel speeds, as a driver feels them. It only produces <see cref="DriverInputs"/>. No allocation in a step.
/// </summary>
public sealed class LimitControl
{
    private const float G = DriverCapability.Gravity;
    private readonly VehicleSpecs _specs;
    private readonly LimitPath _path;
    private readonly LimitEnvelope _envelope;
    private readonly float[] _speed;
    private readonly LimitGains _gains;
    private readonly float _halfFront, _halfRear, _frontRadius, _rearRadius;
    private readonly bool _frontDriven, _rearDriven;
    private int _station, _gear;
    private bool _placed;
    private float _shiftCooldown, _throttle, _brake, _wheel, _lateral, _acceleration, _lastSpeed, _brakeAsked;
    private bool _hasSpeed;
    private SlipRegulator _throttleRegulator, _brakeRegulator;

    public LimitControl(in VehicleSpecs specs, LimitPath path, LimitEnvelope envelope, LimitUse use, ReadOnlySpan<float> scale = default, LimitGains? gains = null)
    {
        if (specs.ForwardGearRatios is not { Length: > 0 } || specs.WheelbaseMeters <= 0 || specs.SteeringRatio <= 0)
            throw new ArgumentException("The vehicle needs gear ratios, a wheelbase and a steering ratio to be driven.");
        _specs = specs;
        _path = path;
        _envelope = envelope;
        _gains = gains ?? new LimitGains();
        Use = use;
        _speed = LimitProfile.Compute(path, envelope, use, scale);
        (_halfFront, _halfRear) = (specs.FrontTrackMeters / 2f, specs.RearTrackMeters / 2f);
        (_frontRadius, _rearRadius) = (specs.FrontWheelRadiusMeters * envelope.Data.FrontRollingRatio, specs.WheelRadiusMeters * envelope.Data.RearRollingRatio);
        _frontDriven = specs.Drivetrain != Drivetrain.Rwd;
        _rearDriven = specs.Drivetrain != Drivetrain.Fwd;
        Reset();
    }

    public LimitUse Use { get; }
    public LimitPath Path => _path;
    /// <summary>Speed profile, station by station, in m/s.</summary>
    public ReadOnlySpan<float> SpeedProfile => _speed;
    public float ProfileSeconds => LimitProfile.LapSeconds(_speed, _path.StepMeters);
    public int Station => _station;
    /// <summary>Distance to the left of the line at the last command, in metres.</summary>
    public float LeftOfLineMeters { get; private set; }
    public float TargetSpeedMps { get; private set; }
    public float CourseErrorRad { get; private set; }
    public float YawErrorRadPerSec { get; private set; }
    /// <summary>Slip angles of the axles at the last command (positive pushes the car to the left) and the largest slip ratios, for the diagnostic tools.</summary>
    public float FrontSlipRad { get; private set; }
    public float RearSlipRad { get; private set; }
    public float LockSlip { get; private set; }
    public float SpinSlip { get; private set; }
    /// <summary>The front axle was held at its slip limit.</summary>
    public bool FrontLimited { get; private set; }
    /// <summary>Pedal the driver adds to the one of the bench for the same deceleration (one: brakes as measured).</summary>
    public float BrakeGain { get; private set; } = 1f;
    public float ThrottleCommand => _throttle;
    public float BrakeCommand => _brake;

    public void Reset()
    {
        _placed = false;
        _station = 0;
        _gear = 1;
        _shiftCooldown = _throttle = _brake = _wheel = _lateral = _acceleration = _lastSpeed = _brakeAsked = 0f;
        _hasSpeed = false;
        BrakeGain = 1f;
        _throttleRegulator = _brakeRegulator = SlipRegulator.Released;
        LeftOfLineMeters = TargetSpeedMps = CourseErrorRad = YawErrorRadPerSec = FrontSlipRad = RearSlipRad = LockSlip = SpinSlip = 0f;
        FrontLimited = false;
    }

    public DriverInputs GetCommand(float dt, in DriverKinematics body, in DriverObservation observation, float maxWheelRate)
    {
        Vector2 point = new(body.PositionMeters.X, body.PositionMeters.Y), velocity = new(body.LinearVelocityMps.X, body.LinearVelocityMps.Y);
        float speed = velocity.Length(), v = MathF.Max(speed, 3f);
        float s = Locate(point);
        Vector2 tangent = Read(_path.Tangents, s), onLine = Read(_path.Points, s), left = new(-tangent.Y, tangent.X);
        float e = Vector2.Dot(point - onLine, left);
        LeftOfLineMeters = e;

        Vector3 nose = Vector3.Transform(Vector3.UnitX, body.Orientation);
        float yaw = MathF.Atan2(nose.Y, nose.X), pathYaw = MathF.Atan2(tangent.Y, tangent.X);
        float beta = speed > 3f ? Math.Clamp(MathF.IEEERemainder(MathF.Atan2(velocity.Y, velocity.X) - yaw, MathF.Tau), -.6f, .6f) : 0f;

        float step = _path.StepMeters;
        float ahead = s + v * _gains.SteerLeadSeconds / step, reading = s + v * _gains.SpeedLeadSeconds / step;
        float curvature = Read(_path.Curvature, ahead), here = Read(_path.Curvature, s);
        float target = Read(_speed, reading), after = Read(_speed, reading + 1f);
        float planned = (after * after - target * target) / (2f * step);
        TargetSpeedMps = target;

        // Longitudinal demand: the plan, the speed error, and a lift when the car runs wide of a corner it is already loaded in.
        float demand = speed * speed * curvature - G * Read(_path.Bank, ahead), load = MathF.Abs(demand);
        _lateral += (MathF.Abs(speed * body.YawRateRadPerSec) - _lateral) * MathF.Min(1f, dt / .08f);
        float wide = here > 0f ? -e : e;
        float lift = MathF.Abs(here) > .002f && speed > 6f ? _gains.WideLift * Math.Clamp(wide - _gains.WideFreeMeters, 0f, 1.5f) : 0f;
        float wanted = planned + _gains.Speed * (target - speed) - lift + G * Read(_path.Grade, reading);

        // Steering: steady state of the car at this load, then the look-ahead error on the direction of travel.
        _envelope.SteadyState(speed, Math.Clamp(planned, -30f, 30f), demand, out float extra, out float steadySlip);
        float slipReference = float.Lerp(steadySlip, beta, _gains.MeasuredSideslip);
        float course = MathF.IEEERemainder(yaw + slipReference - pathYaw, MathF.Tau) + MathF.Atan(e / (_gains.LookAheadMeters + _gains.LookAheadSeconds * speed));
        float yawError = body.YawRateRadPerSec - speed * here;
        CourseErrorRad = MathF.IEEERemainder(yaw - pathYaw, MathF.Tau);
        YawErrorRadPerSec = yawError;
        float steer = _specs.WheelbaseMeters * curvature + extra - _gains.Course * course - _gains.YawDamping * yawError;

        // Slip angles of the axles against those of the steady limit at this speed: past them, more steering or more pedal only slides.
        float turn = body.YawRateRadPerSec / v;
        _envelope.SteadyState(speed, 0f, 100f, out float limitExtra, out float limitSlip);
        float limitCurvature = MathF.Min(_envelope.LateralLimit(speed, 0f) / (v * v), .12f);
        float frontOffset = _specs.FrontAxleOffsetMeters, rearOffset = -_specs.RearAxleOffsetMeters;
        float frontLimit = MathF.Max(limitExtra - limitSlip + rearOffset * limitCurvature, .03f) * _gains.SlipMargin + _gains.SlipMarginRad;
        float rearLimit = MathF.Max(rearOffset * limitCurvature - limitSlip, .03f) * _gains.SlipMargin + _gains.SlipMarginRad;
        float frontFlow = beta + frontOffset * turn;
        RearSlipRad = rearOffset * turn - beta;
        FrontLimited = false;
        if (speed > 8f)
        {
            float held = Math.Clamp(steer, frontFlow - frontLimit, frontFlow + frontLimit);
            FrontLimited = held != steer;
            steer = held;
        }
        FrontSlipRad = steer - frontFlow;
        float lockAngle = _specs.EffectiveMaximumRoadWheelAngleRadians;
        steer = Math.Clamp(steer, -lockAngle, lockAngle);

        // What the brakes give for the pedal, felt from one corner to the next: they fade as they heat up.
        float slowing = _hasSpeed ? (speed - _lastSpeed) / dt + G * Read(_path.Grade, s) : 0f;
        _acceleration += (slowing - _acceleration) * MathF.Min(1f, dt / .1f);
        (_lastSpeed, _hasSpeed) = (speed, true);
        Pedals(dt, speed, wanted, load, body.YawRateRadPerSec, beta, steer, rearLimit, in observation);
        Shift(dt, speed, observation.EngineRpm);
        float wheel = steer * _specs.SteeringRatio;
        _wheel = maxWheelRate > 0f ? Math.Clamp(wheel, _wheel - maxWheelRate * dt, _wheel + maxWheelRate * dt) : wheel;
        return new DriverInputs { RequestedGear = _gear, SteeringWheelAngleRad = _wheel, Throttle = _throttle, Brake = _brake };
    }

    private void Pedals(float dt, float speed, float wanted, float load, float yawRate, float beta, float steer, float rearLimit, in DriverObservation observation)
    {
        float used = MathF.Max(load, _lateral);
        _envelope.LongitudinalRange(speed, used, out _, out float drive);
        // Too fast into a corner, the brakes leave the front axle the grip the line asks for: a car that cannot turn does not come back.
        _envelope.LongitudinalRange(speed, MathF.Min(load, _gains.TrailShare * _envelope.LateralLimit(speed, 0f)), out float braking, out _);
        wanted = MathF.Max(wanted, braking);
        if (wanted > 0f) wanted = MathF.Min(wanted, MathF.Max(drive * _gains.DriveUse, .3f));
        float pedal = _envelope.Pedal(speed, wanted);
        // Planned at the very limit of the car: a pedal past the measured one leaves the slip regulation to decide.
        if (wanted >= _envelope.DriveLimit(speed) - .1f && used < .5f * _envelope.LateralLimit(speed, 0f)) pedal = 1f;
        float share = Math.Clamp(used / MathF.Max(_envelope.LateralLimit(speed, 0f), 1f), 0f, .95f);
        Slips(speed, yawRate, beta, steer, share, in observation);
        float target = SlipRegulator.Target(_gains.SlipTarget, share);
        // A tail past its best slip angle has no grip to give to the pedals.
        float tail = speed > 8f ? Math.Clamp(1f - (MathF.Abs(RearSlipRad) - rearLimit) / .05f, 0f, 1f) : 1f;
        float throttle = _throttleRegulator.Limit(dt, MathF.Max(pedal, 0f), SpinSlip, target) * tail;
        if (wanted < -3f && _brake > .15f && MathF.Abs(_brake - _brakeAsked) < .1f)
        {
            float missing = Math.Clamp((_acceleration - wanted) / -wanted, -.5f, .5f);
            if (missing < 0f || LockSlip < .7f * target) BrakeGain = Math.Clamp(BrakeGain + 1.5f * missing * dt, .8f, 2.5f);
        }
        _brakeAsked = MathF.Min(1f, MathF.Max(-pedal, 0f) * BrakeGain);
        float brake = _brakeRegulator.Limit(dt, _brakeAsked, LockSlip, target) * tail;
        _throttle = Math.Clamp(throttle, _throttle - 10f * dt, _throttle + 8f * dt);
        _brake = Math.Clamp(brake, _brake - 12f * dt, _brake + 12f * dt);
    }

    /// <summary>Largest braking and drive slip ratios of the wheels, from their rotation speeds; zero without them.</summary>
    private void Slips(float speed, float yawRate, float beta, float steer, float share, in DriverObservation observation)
    {
        LockSlip = SpinSlip = 0f;
        if (observation.WheelSpeedsRadPerSec is not { } wheels) return;
        float forward = speed * MathF.Cos(beta), side = speed * MathF.Sin(beta) + _specs.FrontAxleOffsetMeters * yawRate;
        float cos = MathF.Cos(steer), sin = MathF.Sin(steer);
        float Slip(float rotation, float radius, float ground) => (rotation * radius - ground) / MathF.Max(MathF.Abs(ground), 3f);
        float fl = Slip(wheels.X, _frontRadius, (forward - yawRate * _halfFront) * cos + side * sin);
        float fr = Slip(wheels.Y, _frontRadius, (forward + yawRate * _halfFront) * cos + side * sin);
        float rl = Slip(wheels.Z, _rearRadius, forward - yawRate * _halfRear), rr = Slip(wheels.W, _rearRadius, forward + yawRate * _halfRear);
        bool leftTurn = yawRate > 0f;
        LockSlip = MathF.Max(SlipRegulator.Axle(-(leftTurn ? fl : fr), -(leftTurn ? fr : fl), share), SlipRegulator.Axle(-(leftTurn ? rl : rr), -(leftTurn ? rr : rl), share));
        if (_frontDriven) SpinSlip = MathF.Max(SpinSlip, SlipRegulator.Axle(leftTurn ? fl : fr, leftTurn ? fr : fl, share));
        if (_rearDriven) SpinSlip = MathF.Max(SpinSlip, SlipRegulator.Axle(leftTurn ? rl : rr, leftTurn ? rr : rl, share));
    }

    private void Shift(float dt, float speed, float engineRpm)
    {
        _shiftCooldown = MathF.Max(0f, _shiftCooldown - dt);
        if (_shiftCooldown > 0f) return;
        float[] ratios = _specs.ForwardGearRatios!;
        float redline = _specs.EngineRedlineRpm, shaft = speed / _rearRadius * 60f / MathF.Tau * _specs.FinalDriveRatio;
        // The road speed gives the engine speed of every gear; the engine itself says when the driven wheels spin past it.
        int wanted = _gear;
        if (wanted < ratios.Length && MathF.Max(shaft * ratios[wanted - 1], speed > 15f ? MathF.Min(engineRpm, shaft * ratios[wanted - 1] * 1.08f) : 0f) > redline * .97f) wanted++;
        else if (wanted > 1 && shaft * ratios[wanted - 2] < redline * .88f) wanted--;
        if (wanted == _gear) return;
        _gear = wanted;
        _shiftCooldown = .12f;
    }

    /// <summary>Position along the line in stations, with its fraction: nearest station from the last one, then the projection on its segment.</summary>
    private float Locate(Vector2 point)
    {
        Vector2[] points = _path.Points;
        int count = points.Length;
        if (!_placed)
        {
            _station = 0;
            for (int i = 1; i < count; i++)
                if (Vector2.DistanceSquared(point, points[i]) < Vector2.DistanceSquared(point, points[_station])) _station = i;
            _placed = true;
        }
        for (int guard = 0; guard < 16; guard++)
        {
            int next = _station + 1 == count ? 0 : _station + 1;
            if (Vector2.DistanceSquared(point, points[next]) >= Vector2.DistanceSquared(point, points[_station])) break;
            _station = next;
        }
        return _station + Math.Clamp(Vector2.Dot(point - points[_station], _path.Tangents[_station]) / _path.StepMeters, -1f, 1f);
    }

    private static float Read(float[] values, float position)
    {
        int i = Cell(values.Length, position, out float t);
        return float.Lerp(values[i], values[i + 1 == values.Length ? 0 : i + 1], t);
    }

    private static Vector2 Read(Vector2[] values, float position)
    {
        int i = Cell(values.Length, position, out float t);
        return Vector2.Lerp(values[i], values[i + 1 == values.Length ? 0 : i + 1], t);
    }

    private static int Cell(int count, float position, out float t)
    {
        int i = (int)MathF.Floor(position);
        t = position - i;
        while (i < 0) i += count;
        while (i >= count) i -= count;
        return i;
    }
}
