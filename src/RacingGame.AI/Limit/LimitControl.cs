using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.AI.Limit;

/// <summary>Gains of <see cref="LimitControl"/>. The defaults hold for every car measured by the envelope; nothing here depends on a circuit.</summary>
public sealed record LimitGains
{
    /// <summary>Steering per radian of course error (heading plus steady sideslip against the line).</summary>
    public float Course { get; init; } = 1.6f;
    /// <summary>Distance over which a lateral error is steered out, in metres: base and growth per m/s.</summary>
    public float LookAheadMeters { get; init; } = 8f;
    public float LookAheadSeconds { get; init; } = .3f;
    /// <summary>Steering per rad/s of yaw rate in excess of the line.</summary>
    public float YawDamping { get; init; } = .12f;
    /// <summary>Lead of the steering feedforward and of the speed reading, in seconds: the time the tyres and the pedals take to act.</summary>
    public float SteerLeadSeconds { get; init; } = .1f;
    public float SpeedLeadSeconds { get; init; } = .04f;
    /// <summary>Acceleration asked per m/s of speed error, in 1/s.</summary>
    public float Speed { get; init; } = 3f;
    /// <summary>Front and rear slip angles allowed over those of the steady limit, as a ratio, plus a constant (radians).</summary>
    public float SlipMargin { get; init; } = 1.15f;
    public float SlipMarginRad { get; init; } = .006f;
    /// <summary>Slip ratio held by the driver on the brakes and on the throttle.</summary>
    public float SlipTarget { get; init; } = .08f;
    /// <summary>Drive asked over what the envelope leaves at the lateral acceleration in use: the slip regulation finds the rest.</summary>
    public float DriveUse { get; init; } = 1.2f;
    /// <summary>What the driver takes off its speed in a corner, per second of slide past the limit of an axle or outside the line, the share of it taken off the
    /// other corners and what it gives back per second without a slide: see <see cref="CornerConfidence"/>.</summary>
    public float Caution { get; init; } = .008f;
    public float CautionShared { get; init; } = .05f;
    public float CautionReturn { get; init; } = .003f;
    /// <summary>Distance outside the line past which the car is running wide, in metres.</summary>
    public float WideMeters { get; init; } = 1.2f;
    /// <summary>Deceleration taken by a driver whose front axle slides wide, in m/s², and how much faster it learns from it.</summary>
    public float WideLift { get; init; } = 4f;
    public float WideLesson { get; init; } = 5f;
    /// <summary>Highest share of the lateral limit the brakes make room for when the car enters a corner too fast.</summary>
    public float TrailShare { get; init; } = .9f;
    /// <summary>Energy a hybrid car takes from its storage in a lap, in kJ (<see cref="HybridPlan"/>). INDYCAR capped it at 280 kJ for the 3.6 km of Mid-Ohio in 2024.</summary>
    public float HybridKilojoules { get; init; }
}

/// <summary>State of <see cref="LimitControl"/>: the line is followed (<see cref="Drive"/>), the car slides past a heading error of 1.3 rad (<see cref="Slide"/>) or
/// has nearly stopped facing away from its line (<see cref="Turn"/>). Only <see cref="Drive"/> learns anything.</summary>
public enum LimitState { Drive, Slide, Turn }

/// <summary>
/// Driver at the limit of the grip (Kapania and Gerdes, 2015): the steering is a feedforward read from the measured steady state of the car (angle and
/// sideslip at the lateral acceleration of the line, brakes and throttle included), corrected by a look-ahead error built on the direction of travel
/// rather than on the nose of the car. The pedals follow the speed profile of the same envelope and are held at the slip of the best grip by the
/// wheel speeds, as a driver feels them. It only produces <see cref="DriverInputs"/>. No allocation in a step.
/// </summary>
public sealed partial class LimitControl
{
    private const float G = DriverCapability.Gravity;
    private readonly VehicleSpecs _specs;
    private readonly LimitPath _path;
    private readonly LimitEnvelope _envelope;
    private readonly LimitCourse _course;
    private readonly float _driveCeiling;
    private readonly float _pedalNeeded;
    private readonly LimitGains _gains;
    private readonly float _halfFront, _halfRear, _frontRadius, _rearRadius;
    private readonly bool _frontDriven, _rearDriven;
    private int _station;
    private GearSelector _gears;
    private bool _placed;
    private float _throttle, _brake, _wheel, _lateral, _acceleration, _lastSpeed, _brakeAsked, _sliding;
    private bool _hasSpeed;
    private SlipRegulator _throttleRegulator, _brakeRegulator;
    private float _shift, _shiftSeen, _shiftRate, _cap = float.PositiveInfinity, _paceShare = 1f, _distance, _coldFloor = 1f, _coldPlateau = 1f;
    private LimitState _state;
    private bool _stalled, _turnBackwards, _turnStopping, _turnCommitted;
    private float _turnDirection;


    /// <summary>Driver of a line with its own profiles (one grip row, no allocation later): what the line search and the tools use.</summary>
    public LimitControl(in VehicleSpecs specs, LimitPath path, LimitEnvelope envelope, LimitUse use, ReadOnlySpan<float> scale = default, LimitGains? gains = null, ReadOnlySpan<float> brakeScale = default)
        : this(in specs, Build(in specs, path, envelope, use, scale, gains ?? new LimitGains(), brakeScale), gains)
    {
    }

    /// <summary>Driver of a course whose profiles are shared with the other drivers of the same line.</summary>
    public LimitControl(in VehicleSpecs specs, LimitCourse course, LimitGains? gains = null)
    {
        Check(in specs);
        _specs = specs;
        _course = course;
        _path = course.Path;
        _envelope = course.Envelope;
        _gains = gains ?? new LimitGains();
        Use = course.Use;
        LimitUse use = course.Use;
        LimitEnvelope envelope = _envelope;
        foreach (float drive in envelope.Data.DriveMps2) _driveCeiling = MathF.Max(_driveCeiling, drive);
        for (float v = 15f; v < envelope.MaxSpeedMps; v += 5f)
        {
            envelope.LongitudinalRange(v, 0f, out float braking, out _);
            _pedalNeeded = MathF.Max(_pedalNeeded, -envelope.Pedal(v, use.Brake * braking));
        }
        (_halfFront, _halfRear) = (specs.FrontTrackMeters / 2f, specs.RearTrackMeters / 2f);
        (_frontRadius, _rearRadius) = (specs.FrontWheelRadiusMeters * envelope.Data.FrontRollingRatio, specs.WheelRadiusMeters * envelope.Data.RearRollingRatio);
        Confidence = new(course.Speeds(0, 0), _gains.Caution, _gains.CautionShared, _gains.CautionReturn);
        _frontDriven = specs.Drivetrain != Drivetrain.Rwd;
        _rearDriven = specs.Drivetrain != Drivetrain.Fwd;
        Reset();
    }

    private static void Check(in VehicleSpecs specs)
    {
        if (specs.ForwardGearRatios is not { Length: > 0 } || specs.WheelbaseMeters <= 0 || specs.SteeringRatio <= 0)
            throw new ArgumentException("The vehicle needs gear ratios, a wheelbase and a steering ratio to be driven.");
    }

    private static LimitCourse Build(in VehicleSpecs specs, LimitPath path, LimitEnvelope envelope, LimitUse use, ReadOnlySpan<float> scale, LimitGains gains, ReadOnlySpan<float> brakeScale)
    {
        Check(in specs);
        float[] boost = HybridPlan.Boost(path, envelope, use, LimitProfile.Compute(path, envelope, use, scale, brakeScale), in specs, gains.HybridKilojoules);
        return new LimitCourse(path, envelope, use, scale, brakeScale, allGrips: false, boost);
    }

    public LimitUse Use { get; }
    public LimitState State => _state;
    public LimitPath Path => _path;
    /// <summary>Speed profile, station by station, in m/s.</summary>
    public ReadOnlySpan<float> SpeedProfile => _course.Speeds(0, 0);
    public LimitCourse Course => _course;
    /// <summary>Share of the grip the driver takes (ρ, from 0 to 1): level, personality, error. It only lowers the speed aimed at. One: the profile as measured.</summary>
    public float DriverShare { get; set; } = 1f;
    /// <summary>Share of the grip the track gives (μ, from 0 to 1): water, cold tyres. It lowers the speed aimed at and changes the command (similarity of the tyre). One: the envelope as measured.</summary>
    public float TrackGrip { get; set; } = 1f;
    /// <summary>Cap on the speed aimed at that the water sets (aquaplaning, propagated back by <see cref="LimitWet"/>), in m/s; infinity when the track is dry.</summary>
    public float WetCapMps { get; set; } = float.PositiveInfinity;
    public float ProfileSeconds => LimitProfile.LapSeconds(_course.Speeds(0, 0), _path.StepMeters);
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
    /// <summary>Factor on the cornering speeds of the profile, one with tyres as measured.</summary>
    public CornerConfidence Confidence { get; }
    public float ThrottleCommand => _throttle;
    public float BrakeCommand => _brake;

    /// <summary>Lateral shift of the line asked from outside (positive to the left, already smoothed by the caller), a cap on the speed and the share of the grip the speed is planned on
    /// (the rest is left to move across: only the speed aimed at follows it, as with <see cref="DriverShare"/>); neutral: 0, +∞ and one.
    /// They hold until the next call; <see cref="Reset"/> restores the neutral values (<c>contrat-hors-ligne.md</c>, § 1).</summary>
    public void Impose(float shiftLeftMeters, float speedCapMps, float paceShare = 1f)
    {
        _paceShare = paceShare;
        _shift = shiftLeftMeters;
        // A cap is a limit, not a target: the car aims a little under it so that it is under it when it arrives, not just reaching it.
        // Never under zero: a car stopped behind another one aims at a standstill, not at a negative speed.
        _cap = MathF.Max(0f, speedCapMps - CapMarginMps);
    }

    /// <summary>Tells the driver how the tyres start: the grip it reads is lowered over the first <see cref="ColdTireMeters"/> when one axle starts under its window
    /// (the blanket if there is one, else the air). Null: the conditions of the game, 20 °C without blankets. Not called: tyres as measured.</summary>
    public void StartTires(TireStartConditions? start, float plateau = 1f)
    {
        TireStartConditions conditions = start ?? new TireStartConditions();
        TireModelSettings front = _specs.GetTireModel(true), rear = _specs.GetTireModel(false);
        float frontC = conditions.BlanketFrontC > 0f ? conditions.BlanketFrontC : conditions.AirTemperatureC;
        float rearC = conditions.BlanketRearC > 0f ? conditions.BlanketRearC : conditions.AirTemperatureC;
        _coldFloor = frontC < front.OptimalMinC || rearC < rear.OptimalMinC ? MathF.Min(front.ColdGripFloor, rear.ColdGripFloor) : 1f;
        _coldPlateau = plateau;
    }

    /// <summary>Share of the grip cold tyres give after <paramref name="distance"/> metres: <c>c + (1 − c) × min(1, d / D_f)</c>.</summary>
    public static float ColdGrip(float floor, float distance, float fullMeters = ColdTireMeters, float plateau = 1f) => floor + (plateau - floor) * MathF.Min(1f, distance / fullMeters);

    /// <summary>Share of the grip the tyres give now (one when they started in their window).</summary>
    public float TireGrip => _coldFloor >= 1f ? 1f : ColdGrip(_coldFloor, _distance, plateau: _coldPlateau);

    public void Reset()
    {
        _state = LimitState.Drive;
        _stalled = _turnBackwards = _turnStopping = _turnCommitted = false;
        _turnDirection = 0f;
        TurnReversals = 0;
        _shift = _shiftSeen = _shiftRate = 0f;
        _cap = float.PositiveInfinity;
        _paceShare = 1f;
        _distance = 0f;
        _placed = false;
        _station = 0;
        _gears = GearSelector.First;
        _throttle = _brake = _wheel = _lateral = _acceleration = _lastSpeed = _brakeAsked = _sliding = 0f;
        _hasSpeed = false;
        BrakeGain = 1f;
        Confidence.Reset();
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
        // Against the line shifted from outside: the error to correct (e' = e − d).
        // The line shifted turns as fast as the shift moves: the nose follows its direction. The rate is read from the shifts asked from one step to the next.
        if (dt > 0f && (_shift != _shiftSeen || _shiftRate != 0f))
        {
            _shiftRate += ((_shift - _shiftSeen) / dt - _shiftRate) * MathF.Min(1f, dt / .05f);
            _shiftSeen = _shift;
            if (MathF.Abs(_shiftRate) < 1e-4f) _shiftRate = 0f;
        }
        float shifted = _shift == 0f ? e : e - _shift;

        Vector3 nose = Vector3.Transform(Vector3.UnitX, body.Orientation);
        float yaw = MathF.Atan2(nose.Y, nose.X), pathYaw = MathF.Atan2(tangent.Y, tangent.X);
        float beta = speed > 3f ? Math.Clamp(MathF.IEEERemainder(MathF.Atan2(velocity.Y, velocity.X) - yaw, MathF.Tau), -.6f, .6f) : 0f;
        float headError = MathF.IEEERemainder(yaw - pathYaw, MathF.Tau);
        _distance += speed * dt;
        UpdateState(MathF.Abs(headError), speed);
        if (UpdateStall(observation.EngineRpm)) return Restart(speed);
        // The gearbox refuses a forward gear while the car rolls backwards (a turn that ends in reverse): neutral and brakes until it has stopped.
        if (_state == LimitState.Drive && observation.ForwardSpeedMps < -RollingBackMps) return Halt();
        if (_state != LimitState.Drive) return Recover(dt, point, speed, observation.ForwardSpeedMps, headError, velocity, yaw, maxWheelRate);

        float step = _path.StepMeters;
        float ahead = s + v * _gains.SteerLeadSeconds / step, reading = s + v * _gains.SpeedLeadSeconds / step;
        float curvature = Read(_path.Curvature, ahead), here = Read(_path.Curvature, s), shiftSpeed = 1f;
        if (_shift != 0f)
        {
            // The line the car follows is the one shifted: a curvature of 1 / (R − d) and, to the inside, less speed (v² = a × R).
            shiftSpeed = ShiftedSpeedScale(here, _shift);
            curvature = ShiftedCurvature(curvature, _shift);
            here = ShiftedCurvature(here, _shift);
        }
        // The braking points move back when the full pedal no longer gives the planned braking.
        float brakes = Math.Clamp(.95f / (BrakeGain * MathF.Max(_pedalNeeded, .1f)), LimitCourse.BrakeRows[^1], 1f);
        // Cold tyres lower the share of the track; a car far from its line gives back some of its share to come back (0.6 per 6 m).
        float mu = Math.Clamp(_coldFloor >= 1f ? TrackGrip : TrackGrip * ColdGrip(_coldFloor, _distance, plateau: _coldPlateau), MinGrip, 1f);
        float share = DriverShare * ReturnShare(shifted) * _paceShare;
        float grip = share >= 1f && mu >= 1f ? 1f : Math.Clamp(share, MinGrip, 1f) * mu;
        float target = _course.ReadSpeed(reading, grip, brakes), after = _course.ReadSpeed(reading + 1f, grip, brakes);
        // A course with a single grip row (the line search, the generation) reads no lower grip: the speed follows the root of it, as below the last row of the others.
        if (grip < 1f && _course.GripCount == 1) (target, after) = (target * MathF.Sqrt(grip), after * MathF.Sqrt(grip));
        if (_shift != 0f) (target, after) = (target * shiftSpeed, after * shiftSpeed);
        if (_cap < float.PositiveInfinity) (target, after) = (MathF.Min(target, _cap), MathF.Min(after, _cap));
        if (WetCapMps < float.PositiveInfinity) (target, after) = (MathF.Min(target, WetCapMps), MathF.Min(after, WetCapMps));
        float planned = (after * after - target * target) / (2f * step);
        // Into a corner and through it; out of it the grip left decides, not the profile.
        if (planned < .3f) target *= Confidence.At(_station);
        TargetSpeedMps = target;

        // Longitudinal demand: the plan and the speed error.
        float demand = speed * speed * curvature - G * Read(_path.Bank, ahead), load = MathF.Abs(demand);
        _lateral += (MathF.Abs(speed * body.YawRateRadPerSec) - _lateral) * MathF.Min(1f, dt / .08f);
        float wanted = planned + _gains.Speed * (target - speed) + G * Read(_path.Grade, reading);
        // Over a cap asked from outside the car brakes at the limit up to it, with a tighter gain than the profile has: it is not a plan, it is a limit.
        if (speed > _cap) wanted = MathF.Min(wanted, CapGain * (_cap - speed));

        // Steering: steady state of the car at this load, then the look-ahead error on the direction of travel.
        Steady(_envelope, mu, speed, Math.Clamp(planned, -30f, 30f), demand, out float extra, out float steadySlip);
        float course = MathF.IEEERemainder(yaw + steadySlip - pathYaw, MathF.Tau) + LateralAim(e, speed) - _shiftRate / v;
        float yawError = body.YawRateRadPerSec - speed * here;
        // The front axle washes out: only less speed brings the car back to its line.
        float outside = here > 0f ? -shifted : shifted, washing = _sliding * Math.Clamp((outside - .4f * _gains.WideMeters) / _gains.WideMeters, 0f, 1f);
        wanted = MathF.Min(wanted, float.Lerp(wanted, -_gains.WideLift, washing));
        CourseErrorRad = headError;
        YawErrorRadPerSec = yawError;
        float steer = _specs.WheelbaseMeters * curvature + extra - _gains.Course * course - _gains.YawDamping * yawError;

        // Slip angles of the axles against those of the steady limit at this speed: past them, more steering or more pedal only slides.
        float turn = body.YawRateRadPerSec / v;
        Steady(_envelope, mu, speed, 0f, 100f, out float limitExtra, out float limitSlip);
        float lateralLimit = LateralLimit(_envelope, mu, speed, 0f);
        float limitCurvature = MathF.Min(lateralLimit / (v * v), .12f);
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
        bool loaded = load > .6f * lateralLimit, sliding = FrontLimited || MathF.Abs(RearSlipRad) > rearLimit || outside > _gains.WideMeters;
        _sliding += ((loaded && sliding ? 1f : 0f) - _sliding) * MathF.Min(1f, dt / .25f);
        Confidence.Learn(_station, _sliding > .6f, dt * (1f + _gains.WideLesson * washing));
        float lockAngle = _specs.EffectiveMaximumRoadWheelAngleRadians;
        steer = Math.Clamp(steer, -lockAngle, lockAngle);

        // What the brakes give for the pedal, felt from one corner to the next: they fade as they heat up.
        float slowing = _hasSpeed ? (speed - _lastSpeed) / dt + G * Read(_path.Grade, s) : 0f;
        _acceleration += (slowing - _acceleration) * MathF.Min(1f, dt / .1f);
        (_lastSpeed, _hasSpeed) = (speed, true);
        Pedals(dt, speed, wanted, load, body.YawRateRadPerSec, beta, steer, rearLimit, mu, lateralLimit, in observation);
        int gear = _gears.Update(dt, speed, observation.EngineRpm, _rearRadius, in _specs);
        float wheel = steer * _specs.SteeringRatio;
        _wheel = maxWheelRate > 0f ? Math.Clamp(wheel, _wheel - maxWheelRate * dt, _wheel + maxWheelRate * dt) : wheel;
        return new DriverInputs { RequestedGear = gear, SteeringWheelAngleRad = _wheel, Throttle = _throttle, Brake = _brake, HybridDeploy = _course.Boost[_station] > 0f && _throttle > .95f };
    }

    /// <summary>Angle at which the look-ahead point is seen from the car: the error against the line shifted from outside, zero only on it (a car held short of its shift stays in the path of the one it passes).</summary>
    private float LateralAim(float e, float speed)
    {
        float ahead = _gains.LookAheadMeters + _gains.LookAheadSeconds * speed;
        // Round a stopped car the wheel goes to the lock: seen from the racing distance, a shift takes ten metres and more at walking pace. Without a shift nothing changes.
        if (_shift != 0f) ahead *= float.Lerp(ManoeuvreReach, 1f, Math.Clamp((speed - 3f) / 7f, 0f, 1f));
        return MathF.Atan((e - _shift) / ahead);
    }

    private void Pedals(float dt, float speed, float wanted, float load, float yawRate, float beta, float steer, float rearLimit, float mu, float lateralLimit, in DriverObservation observation)
    {
        float used = MathF.Max(load, _lateral);
        Range(mu, speed, used, out _, out float drive);
        // Too fast into a corner, the brakes leave the front axle the grip the line asks for: a car that cannot turn does not come back.
        Range(mu, speed, MathF.Min(load, _gains.TrailShare * lateralLimit), out float braking, out _);
        wanted = MathF.Max(wanted, braking);
        if (wanted > 0f) wanted = MathF.Min(wanted, MathF.Max(drive * _gains.DriveUse, .3f));
        float pedal = _envelope.Pedal(speed, wanted);
        // Planned at the very limit of the car: a pedal past the measured one leaves the slip regulation to decide.
        // So does a fast bend that leaves the car all of its drive: there the engine is the limit, not the grip.
        float full = _envelope.DriveLimit(speed) - .1f;
        if (wanted >= full && (used < .5f * lateralLimit || drive >= full)) pedal = 1f;
        float share = Math.Clamp(used / MathF.Max(lateralLimit, 1f), 0f, .95f);
        Slips(speed, yawRate, beta, steer, share, in observation);
        float target = SlipRegulator.Target(_gains.SlipTarget, share) * mu;
        // A tail past its best slip angle has no grip to give to the pedals.
        float tail = speed > 8f ? Math.Clamp(1f - (MathF.Abs(RearSlipRad) - rearLimit) / .05f, 0f, 1f) : 1f;
        // Taking off, the wheel speeds say nothing of the grip (the slip ratio of a standing wheel is a ratio of nothing): cutting the throttle there stalls the engine as the clutch bites.
        float throttle;
        if (speed < LaunchMps) (throttle, _throttleRegulator) = (MathF.Max(pedal, 0f) * tail, SlipRegulator.Released);
        else throttle = _throttleRegulator.Limit(dt, MathF.Max(pedal, 0f), SpinSlip, target) * tail;
        if (wanted < -3f && _brake > .15f && MathF.Abs(_brake - _brakeAsked) < .1f)
        {
            float missing = Math.Clamp((_acceleration - wanted) / -wanted, -.5f, .5f);
            if (missing < 0f || LockSlip < .7f * target) BrakeGain = Math.Clamp(BrakeGain + 1.5f * missing * dt, .8f, 2.5f);
        }
        _brakeAsked = MathF.Min(1f, MathF.Max(-pedal, 0f) * BrakeGain);
        // Well over a cap imposed from outside: the full pedal, the slip regulation holds it at the best grip.
        if (speed > _cap + CapBandMps) _brakeAsked = 1f;
        float brake = _brakeRegulator.Limit(dt, _brakeAsked, LockSlip, target) * tail;
        _throttle = Math.Clamp(throttle, _throttle - 10f * dt, _throttle + 8f * dt);
        _brake = Math.Clamp(brake, _brake - 12f * dt, _brake + 12f * dt);
    }

    /// <summary>Lowest share of the grip read: below it the profile and the command are no longer meaningful.</summary>
    private const float MinGrip = .05f;

    /// <summary>Steady state of the car on a track that gives the share <paramref name="mu"/> of the grip: the tyre gives the same angles for the loads divided by it, and forces multiplied by it.</summary>
    internal static void Steady(LimitEnvelope envelope, float mu, float speed, float longitudinal, float lateral, out float extraSteerRad, out float sideslipRad)
    {
        if (mu >= 1f) { envelope.SteadyState(speed, longitudinal, lateral, out extraSteerRad, out sideslipRad); return; }
        envelope.SteadyState(speed, longitudinal / mu, lateral / mu, out extraSteerRad, out sideslipRad);
        (extraSteerRad, sideslipRad) = (mu * extraSteerRad, mu * sideslipRad);
    }

    internal static float LateralLimit(LimitEnvelope envelope, float mu, float speed, float longitudinal) =>
        mu >= 1f ? envelope.LateralLimit(speed, longitudinal) : mu * envelope.LateralLimit(speed, longitudinal / mu);

    /// <summary>Longitudinal range at a lateral acceleration on a track of grip <paramref name="mu"/>: the brakes follow the tyres, the throttle is also held by the power, which the grip does not take away.</summary>
    internal static void Range(LimitEnvelope envelope, float driveCeiling, float mu, float speed, float lateral, out float braking, out float drive)
    {
        if (mu >= 1f) { envelope.LongitudinalRange(speed, lateral, out braking, out drive); return; }
        envelope.LongitudinalRange(speed, lateral / mu, out float b, out float d);
        braking = mu * b;
        drive = MathF.Min(d, mu * driveCeiling);
    }

    private void Range(float mu, float speed, float lateral, out float braking, out float drive) => Range(_envelope, _driveCeiling, mu, speed, lateral, out braking, out drive);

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
        else if (Vector2.DistanceSquared(point, points[_station]) > LostMeters * LostMeters)
        {
            // Far from the station (a jump, a spin, a tow): the nearest one within SearchMeters either way, found once per step.
            int reach = Math.Min((int)MathF.Ceiling(SearchMeters / _path.StepMeters), (count - 1) / 2), best = _station;
            float bestDistance = float.PositiveInfinity;
            for (int k = -reach; k <= reach; k++)
            {
                int i = _station + k;
                i = i < 0 ? i + count : i >= count ? i - count : i;
                float distance = Vector2.DistanceSquared(point, points[i]);
                if (distance < bestDistance) (best, bestDistance) = (i, distance);
            }
            _station = best;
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
