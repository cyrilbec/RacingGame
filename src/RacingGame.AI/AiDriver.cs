using System.Numerics;
using RacingGame.AI.Limit;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.AI;

/// <summary>
/// A virtual driver that follows a <see cref="RacingLine"/> at the speeds of a <see cref="SpeedProfile"/>. It is an
/// <see cref="IDriverCommandSource"/> like a wheel or a replay, so the session drives any vehicle with it, in a test or
/// in the game. It reads only the <see cref="DriverObservation"/> (pose, speed, yaw rate): no solver internals.
/// </summary>
public sealed partial class AiDriver : IDriverCommandSource
{
    private const float Gravity = DriverCapability.Gravity;
    private readonly VehicleSpecs _specs;
    private readonly RacingLine _line;
    private readonly DriverCapability _capability;
    private readonly float[] _target;
    private readonly Vector2[] _tangent;
    private bool _placed;
    private int _index, _gear = 1;
    private float _shiftCooldown, _filteredLateralG, _throttle, _brake, _wheel, _filteredYawError, _understeer;
    private bool _hasWheel;
    private float _stuckSeconds, _recoverySeconds, _sinceRecoveryMeters = float.PositiveInfinity;
    private int _recoveryRank;
    private bool _recovering;
    private WetGripField? _wetGrip;
    private LimitWet? _limitWet;
    private float _wetClock = WetGripField.RefreshSeconds;
    private bool _wetStaggered;
    private readonly float _brakeFraction;

    /// <param name="brakeFraction">Share of the measured braking capability the speed profile asks for, in (0, 1] (see
    /// <see cref="SpeedProfile.Compute(RacingLine, DriverCapability, float, IReadOnlyList{float}?, float)"/>). One (default) leaves the profile as it always was.</param>
    /// <param name="wetGrip">Water on the track under the line; when given, the profile is recomputed from it every
    /// <see cref="WetGripField.RefreshSeconds"/> of simulated time (and at the first command). Null leaves the dry profile untouched.</param>
    /// <param name="speedScale">Optional coefficient per node on the cornering limit of the speed profile (see
    /// <see cref="SpeedProfile.Compute(RacingLine, DriverCapability, float, IReadOnlyList{float}?)"/>); null leaves the profile as is.</param>
    public AiDriver(in VehicleSpecs specs, RacingLine line, DriverCapability capability, float pace = 1f,
        IReadOnlyList<float>? speedScale = null, WetGripField? wetGrip = null, float brakeFraction = 1f)
    {
        if (specs.ForwardGearRatios is not { Length: > 0 } || specs.WheelbaseMeters <= 0 || specs.SteeringRatio <= 0)
            throw new ArgumentException("The vehicle needs gear ratios, a wheelbase and a steering ratio to be driven.");
        _specs = specs;
        _line = line;
        _capability = capability;
        _brakeFraction = brakeFraction;
        _target = SpeedProfile.Compute(line, capability, pace, speedScale, brakeFraction);
        _wetGrip = wetGrip;
        // Direction of the line at every node, over the neighbouring nodes (so it varies smoothly between them).
        DrivableCorridor corridor = line.Corridor;
        _tangent = new Vector2[corridor.Count];
        for (int i = 0; i < _tangent.Length; i++)
        {
            Vector2 chord = line.Points[corridor.Index(i + 1)] - line.Points[corridor.Index(i - 1)];
            _tangent[i] = chord.LengthSquared() > 1e-9f ? Vector2.Normalize(chord) : Vector2.UnitX;
        }
        Pace = pace;
        SpeedScale = speedScale is null ? null : [.. speedScale];
    }

    /// <summary>Fastest the commanded steering-wheel angle may change, in rad/s (the angle at the wheel, not at the road wheels);
    /// zero removes the limit. A hand turns a wheel at about 4 rad/s; the default is looser so the driver keeps up with a
    /// car that rotates quickly, but it still removes the jumps a bump or a kerb would cause.</summary>
    public float MaxWheelRateRadPerSec { get; init; } = 16f;
    /// <summary>Time constant of the filter on the yaw-rate error that feeds the steering damping, in seconds.</summary>
    public float YawDampingFilterSeconds { get; init; } = .04f;
    /// <summary>Learning rate of the understeer allowance, in 1/s (see <see cref="UnderSteerMetersPerMps2"/>); zero keeps the proportional-only loop.</summary>
    public float UnderSteerLearnRate { get; init; } = .4f;
    /// <summary>Allowance the driver learns for the offset a proportional loop leaves in a corner, in metres per m/s² of lateral acceleration
    /// (positive: the car runs wide of the line, as an understeering car does). It is added to the lateral error the steering reads, so the
    /// wheel anticipates the extra angle the car needs instead of waiting for a lateral error that grows until the loop pushes it back.</summary>
    public float UnderSteerMetersPerMps2 => _understeer;
    private const float MaxUnderSteerMetersPerMps2 = .25f, MinUnderSteerMetersPerMps2 = -.05f, MaxUnderSteerShiftMeters = .3f;
    public float Pace { get; }
    /// <summary>Style du pilote (niveau, régularité, erreurs) ; null : le pilote reste identique au bit près. Avec un style, le rythme
    /// change à chaque tour (<see cref="LapFactor"/>) et le tirage d'erreur a lieu à l'entrée de chaque zone de freinage.</summary>
    public DriverStyle? Style
    {
        get => _style;
        init
        {
            _style = value;
            if (value is not null) FindBrakingZones();
        }
    }
    private readonly DriverStyle? _style;
    private int[] _zoneStart = [], _zoneEnd = [];
    private float _lapFactor = 1f;
    private bool _styleStarted, _mistakeActive;
    private int _currentZone = -1;
    /// <summary>Facteur de rythme du tour en cours (un sans style).</summary>
    public float LapFactor => _lapFactor;
    private bool IsWet => _wetGrip is not null && _wetGrip.MeanGrip < .97f;
    /// <summary>Share of the measured braking capability the speed profile asks for (one: the full capability).</summary>
    public float BrakeFraction => _brakeFraction;
    /// <summary>Coefficient per node applied to the cornering limit of the profile; null when none was given.</summary>
    public IReadOnlyList<float>? SpeedScale { get; }
    public RacingLine Line => _line;
    public bool ReadsSharedTrackState => _wetGrip is not null;
    /// <summary>Vrai : à <see cref="BindTrackState"/>, avec une eau non nulle, le pilote crée son propre champ d'adhérence mouillée (s'il n'en a pas) et
    /// ralentit sous la pluie. Faux (défaut) : le pilote ignore l'eau et reste identique au bit près.</summary>
    public bool BindsWetGrip { get; init; }

    public void BindTrackState(TrackWaterState? water)
    {
        if (!BindsWetGrip || water is null || _wetGrip is not null) return;
        _wetGrip = new WetGripField(_line, water, in _specs);
        // The driver at the limit reads the water through arrays of its own line, refreshed with the field (LimitWet); the historical one rebuilds its speed profile.
        if (Limit is not null) _limitWet = new LimitWet(_wetGrip, _line.Corridor, Limit.Course.Envelope);
    }
    /// <summary>Heading error of the last command (desired minus actual yaw), in radians; a large value means the car is spinning.</summary>
    public float HeadingErrorRad { get; private set; }
    /// <summary>Yaw rate minus the one the path asks for at the last command, in rad/s: the car rotates more or less than the line.</summary>
    public float YawErrorRadPerSec { get; private set; }
    /// <summary>Target speed read ahead of the vehicle at the last command, in m/s.</summary>
    public float TargetSpeedMps { get; private set; }
    /// <summary>Throttle and brake pedals of the last command, in [0, 1] (diagnostic tools).</summary>
    public float ThrottleCommand => Limit?.ThrottleCommand ?? _throttle;
    public float BrakeCommand => Limit?.BrakeCommand ?? _brake;
    /// <summary>True while the driver restarts a stalled engine or backs out of a spot it cannot leave forward.</summary>
    public bool IsRecovering => _recovering;
    /// <summary>Number of back-outs (<see cref="UpdateRecovery"/>) since the last <see cref="Reset"/>: tools and tests.</summary>
    public int RecoveryCount { get; private set; }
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
        _shiftCooldown = _filteredLateralG = _throttle = _brake = _wheel = _filteredYawError = _understeer = 0;
        _hasWheel = false;
        _stuckSeconds = _recoverySeconds = 0;
        _recovering = false;
        RecoveryCount = _recoveryRank = 0;
        _sinceRecoveryMeters = float.PositiveInfinity;
        LoopsCompleted = 0;
        Limit?.Reset();
        _wetClock = WetGripField.RefreshSeconds;
        _wetStaggered = false;
        OffLineMeters = HeadingErrorRad = YawErrorRadPerSec = TargetSpeedMps = 0;
        if (Tactics is not null) ClearPlan();
        if (_style is not null) StartStyle();
    }

    /// <summary>First lap factor of an attempt: the style restarts its draws and the profile is rebuilt for the factor.</summary>
    private void StartStyle()
    {
        _style!.Reset();
        // The first lap reads the water as it is now: until the first refresh the field still holds the dry value (or the one of the previous attempt).
        if (_limitWet is not null) _limitWet.Refresh(); else _wetGrip?.Refresh();
        _styleStarted = true;
        _currentZone = -1;
        _mistakeActive = false;
        if (Limit is not null) StartLimitShare();
        ApplyLapFactor();
    }

    private void ApplyLapFactor()
    {
        // The driver at the limit reads a share of the grip from the profiles it already has: no profile is rebuilt.
        if (Limit is not null) { SetLimitShareTarget(); return; }
        _lapFactor = _style!.NextLapFactor(IsWet);
        FillProfile();
    }

    /// <summary>Rebuilds the speed profile at the pace of the current lap, from the water under the line when there is some.</summary>
    private void FillProfile() =>
        SpeedProfile.Fill(_target, _line, _capability, Pace * _lapFactor, SpeedScale, _wetGrip?.Grip, _wetGrip?.SpeedCap, _brakeFraction);

    /// <summary>Braking zones of the base profile: from a node where the target starts to fall to the next local minimum.</summary>
    private void FindBrakingZones()
    {
        DrivableCorridor corridor = _line.Corridor;
        int count = corridor.Count;
        const float Drop = .5f;
        var starts = new List<int>();
        var ends = new List<int>();
        for (int i = 0; i < count; i++)
        {
            bool falling = _target[corridor.Index(i + 1)] < _target[i] - Drop;
            bool wasFalling = _target[i] < _target[corridor.Index(i - 1)] - Drop;
            if (!falling || wasFalling) continue;
            int end = i;
            for (int step = 1; step < count; step++)
            {
                int j = corridor.Index(i + step);
                end = j;
                if (_target[corridor.Index(j + 1)] >= _target[j]) break;
            }
            starts.Add(i);
            ends.Add(end);
        }
        _zoneStart = [.. starts];
        _zoneEnd = [.. ends];
    }

    /// <summary>Zone of braking that holds a node, or -1.</summary>
    private int ZoneOf(int node)
    {
        for (int z = 0; z < _zoneStart.Length; z++)
        {
            int start = _zoneStart[z], end = _zoneEnd[z];
            if (start <= end ? node >= start && node <= end : node >= start || node <= end) return z;
        }
        return -1;
    }

    public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
    {
        if (observation.Kinematics is not { } body)
            throw new InvalidOperationException("AiDriver needs the pose of the vehicle: use a session observation.");
        DrivableCorridor corridor = _line.Corridor;
        IReadOnlyList<Vector2> line = _line.Points;
        float dt = step.DeltaSeconds;
        if (_style is not null && !_styleStarted) StartStyle();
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
        int loopsBefore = LoopsCompleted;
        while (true)
        {
            int next = corridor.Index(_index + 1);
            if (next == _index || Vector2.DistanceSquared(point, line[next]) >= Vector2.DistanceSquared(point, line[_index])) break;
            _index = next;
            if (_index == 0 && corridor.IsLoop) LoopsCompleted++;
        }
        if (_style is not null && LoopsCompleted != loopsBefore) ApplyLapFactor();
        _planActive = _view is not null && Tactics is not null;
        if (_planActive) PlanStep(dt, point, speed);
        if (Limit is not null)
        {
            if (_planActive) Limit.Impose(_shift, SpeedCapMps);
            return LimitCommand(dt, in body, in observation, speed);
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
        // The line of the plan is the line shifted to the left: the error to correct is against it, the distance reported stays against the line.
        if (_planActive) lateralError += _shift;

        // Line tracking with a short preview: curvature feed-forward, heading and lateral-offset feedback, and yaw
        // damping. A far pure-pursuit target reacts too slowly for a car rotating on the brakes.
        float pathCurvature = Interpolate(_line.Curvature, s + 1f + speed * .12f / corridor.SpacingMeters);
        // A loop that only reacts to the lateral error leaves, in a corner, an offset proportional to the lateral acceleration whenever the car needs
        // more wheel angle than the kinematic feed-forward gives (understeer: tyre, compliance, load transfer). The offset has the sign of the
        // acceleration whatever the side of the corner, so one coefficient learns it (gradient of the squared error, normalised) and the steering
        // reads the error plus that allowance, capped so that it never pulls the car far from its line. Nothing is learnt off the line (recovery, spin) nor at low speed.
        float lateralAcceleration = speed * speed * pathCurvature;
        float understeerShift = _understeer * lateralAcceleration;
        if (UnderSteerLearnRate > 0f && speed > 8f && MathF.Abs(lateralError) < 2f)
        {
            float learn = UnderSteerLearnRate * dt * lateralError * lateralAcceleration / (lateralAcceleration * lateralAcceleration + 16f);
            // No winding up: once the allowance has reached its cap, it only unwinds.
            if (MathF.Abs(understeerShift) < MaxUnderSteerShiftMeters || learn * understeerShift < 0f)
                _understeer = Math.Clamp(_understeer + learn, MinUnderSteerMetersPerMps2, MaxUnderSteerMetersPerMps2);
            understeerShift = _understeer * lateralAcceleration;
        }
        lateralError += Math.Clamp(understeerShift, -MaxUnderSteerShiftMeters, MaxUnderSteerShiftMeters);
        float desiredYaw = MathF.Atan2(along.Y, along.X) + MathF.Atan(lateralError / (8f + .3f * speed));
        float headingError = MathF.IEEERemainder(desiredYaw - MathF.Atan2(heading.Y, heading.X), MathF.Tau);
        float steer = MathF.Atan(_specs.WheelbaseMeters * pathCurvature) + .8f * headingError;
        float yawError = body.YawRateRadPerSec - speed * pathCurvature;
        // The damping reads the yaw rate through a short filter: the steering ratio multiplies the vibration that kerbs and
        // bumps put on it, which would shake the wheel at every surface irregularity.
        _filteredYawError = _hasWheel ? _filteredYawError + (yawError - _filteredYawError) * (dt / (YawDampingFilterSeconds + dt)) : yawError;
        steer -= .2f * _filteredYawError;
        HeadingErrorRad = headingError;
        YawErrorRadPerSec = yawError;

        float preview = s + 1f + speed * .1f / corridor.SpacingMeters;
        float targetSpeed = Interpolate(_target, preview), nextSpeed = Interpolate(_target, preview + 1f);
        if (_style is not null)
        {
            // A mistake is drawn once, on entering a braking zone, and holds until its end: the target read there is too high.
            int zone = ZoneOf(corridor.Index((int)MathF.Floor(preview)));
            if (zone != _currentZone)
            {
                _currentZone = zone;
                _mistakeActive = zone >= 0 && _style.NextMistake();
            }
            if (_mistakeActive)
            {
                targetSpeed *= 1f + DriverStyle.MistakeOvershoot;
                nextSpeed *= 1f + DriverStyle.MistakeOvershoot;
            }
        }
        if (_planActive)
        {
            targetSpeed = MathF.Min(targetSpeed, SpeedCapMps);
            nextSpeed = MathF.Min(nextSpeed, SpeedCapMps);
        }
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
        if (error < -.5f || (required < -1.5f && error < 1f))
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
        inputs = running
            ? new DriverInputs { RequestedGear = -1, SteeringWheelAngleRad = wheel, Throttle = Limit is null ? .4f : Math.Clamp(.3f * (4f - MathF.Abs(forwardSpeed)), 0f, 1f) }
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
        // In a field, each car reads the water at its own step: 31 readings in the same step would show in the cadence.
        if (!_wetStaggered && _view is not null && Tactics is not null)
        {
            _wetStaggered = true;
            _wetClock = _viewId % 32 * WetGripField.RefreshSeconds / 32f;
        }
        if (_limitWet is not null) { _limitWet.Refresh(); return; }
        _wetGrip!.Refresh();
        SpeedProfile.Fill(_target, _line, _capability, Pace * _lapFactor, SpeedScale, _wetGrip.Grip, _wetGrip.SpeedCap, _brakeFraction);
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
