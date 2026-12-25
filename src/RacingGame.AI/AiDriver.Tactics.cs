using System.Numerics;
using RacingGame.AI.Limit;
using RacingGame.Session.Race;

namespace RacingGame.AI;

public sealed partial class AiDriver
{
    /// <summary>Time between two decisions of the planner, in seconds (<c>contrat-planificateur.md</c>, § 4).</summary>
    public const float PlanPeriodSeconds = .05f;

    /// <summary>Fastest the applied shift of the line moves, in m/s.</summary>
    public const float ShiftRateMps = 2.5f;

    /// <summary>Lateral acceleration given to a change of shift in a straight line, and the least left to it in a bend that takes all the grip, in m/s²: a shift that starts, stops
    /// or turns back at once asks the wheel for a step, and the tail goes.</summary>
    public const float ShiftAccelerationMps2 = 5f, MinShiftAccelerationMps2 = 1.5f;

    /// <summary>Gap between two cars of the timer of the plan, in seconds per index modulo 16: the drivers do not all decide at the same step.</summary>
    private const float PlanTimerSpreadSeconds = .003f;

    /// <summary>Follows and avoids the cars around; null (default): the driver ignores them and stays the same to the bit.</summary>
    public TacticalPlanner? Tactics { get; init; }

    /// <summary>Races them as well (overtaking, defence, flags); needs <see cref="Tactics"/>. Null: follow and avoid only. When it is set it decides, and calls <see cref="Tactics"/> itself.</summary>
    public RacecraftPlanner? Racecraft { get; init; }

    /// <summary>Time the driver waits after the lights go out before it moves, in seconds; zero (default) leaves the start as it is. Set by the composition of the AIs (<c>contrat-course.md</c>, § 4).</summary>
    public float StartReactionSeconds { get; init; }

    private RaceView? _view;
    private int _viewId;
    private bool _planActive, _planReady;
    private float _planTimer, _planSince, _shift, _shiftRate, _shiftAcceleration = ShiftAccelerationMps2, _targetShift, _targetCap = float.PositiveInfinity, _airGrip = 1f, _paceShare = 1f;

    public bool UsesRaceView => Tactics is not null;

    public void BindRaceView(RaceView? view, int participantId)
    {
        _view = view;
        if (participantId != _viewId)
        {
            _viewId = participantId;
            _planTimer = PlanTimerOffset(participantId);
        }
        if (view is null) ClearPlan();
    }

    /// <summary>Shift of the line applied at the last command, positive to the left; zero without a plan.</summary>
    public float LateralShiftMeters { get; private set; }

    /// <summary>Cap on the speed applied at the last command; +∞ without a plan.</summary>
    public float SpeedCapMps { get; private set; } = float.PositiveInfinity;

    /// <summary>What the race driver was doing at its last decision.</summary>
    public RacecraftMode RaceMode { get; private set; }

    /// <summary>Distance to the line the driver follows, that is the line shifted by the plan, positive to the left: what tells a car that overtakes from one that has lost control.</summary>
    public float OffShiftedLineMeters => OffLineMeters - LateralShiftMeters;

    /// <summary>Share of the grip left by the air of the car ahead at the last decision (one: clean air).</summary>
    public float AirGripShare => _airGrip;

    private static float PlanTimerOffset(int participantId) => (participantId & 15) * PlanTimerSpreadSeconds;

    /// <summary>Plan neutral, the shift and the timer back to their start; what the driver at the limit holds from outside goes with it.</summary>
    private void ClearPlan()
    {
        _planActive = _planReady = false;
        _planTimer = PlanTimerOffset(_viewId);
        _planSince = _shift = _shiftRate = _targetShift = 0f;
        _shiftAcceleration = ShiftAccelerationMps2;
        _targetCap = SpeedCapMps = float.PositiveInfinity;
        _airGrip = _paceShare = 1f;
        LateralShiftMeters = 0f;
        RaceMode = RacecraftMode.Free;
        Racecraft?.Reset();
        if (Limit is null) return;
        Limit.Impose(0f, float.PositiveInfinity);
        if (_limitWet is null) Limit.TrackGrip = 1f;
    }

    /// <summary>One step of the plan, before the command: decision every <see cref="PlanPeriodSeconds"/>, shift approached at <see cref="ShiftRateMps"/> at most, without a jump of that rate.</summary>
    private void PlanStep(float dt, Vector2 point, float speed)
    {
        // The first step only places the car on its line: a decision reads the station it holds. On the grid the lane of the car is where it already stands,
        // taken at once and without an approach from the line, which would send the whole grid towards it.
        if (!_planReady)
        {
            _planReady = true;
            if (speed >= 2f) return;
            Decide(_view!, point, speed);
            LateralShiftMeters = _shift = _targetShift;
            SpeedCapMps = _targetCap;
            return;
        }
        _planTimer += dt;
        _planSince += dt;
        if (_planTimer >= PlanPeriodSeconds)
        {
            _planTimer -= PlanPeriodSeconds;
            if (_planTimer > PlanPeriodSeconds) _planTimer = 0f;
            Decide(_view!, point, speed);
            _planSince = 0f;
        }
        MoveShift(dt);
        LateralShiftMeters = _shift;
        SpeedCapMps = _targetCap;
    }

    /// <summary>Moves the applied shift towards the one asked: its rate changes by the acceleration at most, and falls early enough to stop on it.</summary>
    private void MoveShift(float dt)
    {
        float left = _targetShift - _shift, step = _shiftAcceleration * dt;
        if (MathF.Abs(left) <= step * dt && MathF.Abs(_shiftRate) <= step)
        {
            (_shift, _shiftRate) = (_targetShift, 0f);
            return;
        }
        float wanted = MathF.CopySign(MathF.Min(ShiftRateMps, MathF.Sqrt(2f * _shiftAcceleration * MathF.Abs(left))), left);
        _shiftRate = Approach(_shiftRate, wanted, step);
        float next = _shift + _shiftRate * dt;
        // Never past the shift asked while going to it.
        if (_shiftRate * left > 0f && (_targetShift - next) * left < 0f) (next, _shiftRate) = (_targetShift, 0f);
        _shift = next;
    }

    /// <summary>The bend takes its share of the grip first: what is left of it moves the car across.</summary>
    private float ShiftAccelerationAt(float node, float speed)
    {
        float use = MathF.Min(1f, speed * speed * MathF.Abs(Interpolate(_line.Curvature, node)) / MathF.Max(_capability.LateralMps2(speed), 1f));
        return MathF.Max(MinShiftAccelerationMps2, ShiftAccelerationMps2 * MathF.Sqrt(1f - use * use));
    }

    private void Decide(RaceView view, Vector2 point, float speed)
    {
        if (!view.Car(_viewId).Present)
        {
            (_targetShift, _targetCap, _airGrip, _paceShare, RaceMode) = (0f, float.PositiveInfinity, 1f, 1f, RacecraftMode.Free);
            return;
        }
        float node = FractionalNode(point), deceleration = _capability.Deceleration(speed);
        _shiftAcceleration = ShiftAccelerationAt(node, speed);
        if (Racecraft is { } race)
        {
            bool recovering = _recovering || Limit is { State: not LimitState.Drive };
            RacecraftSelf self = new(node, speed, LineSpeedAt(node), deceleration, OffLineMeters, recovering);
            RacecraftPlan plan = race.Decide(view, _viewId, in self, _planSince);
            (_targetShift, _targetCap, _airGrip, _paceShare, RaceMode) = (plan.LateralShiftMeters, plan.SpeedCapMps, plan.AirGripShare, plan.PaceShare, plan.Mode);
            return;
        }
        TacticalPlan tactical = Tactics!.Decide(view, _viewId, node, speed * .6f + 10f, deceleration);
        (_targetShift, _targetCap, _airGrip) = (tactical.LateralShiftMeters, tactical.SpeedCapMps, 1f);
    }

    /// <summary>Speed the line allows at a fractional node: the profile of the lap for the historical driver, the profile of the limit at the share the driver takes for the other.
    /// Both follow the water under the line: the race driver reads the level and the wet weather in this speed (flags, rejoin, gaps).</summary>
    internal float LineSpeedAt(float node)
    {
        if (Limit is not { } limit) return Interpolate(_target, node);
        if (_limitWet is null) return limit.Course.ReadSpeed(limit.Station, limit.DriverShare, 1f);
        int at = (int)limit.Path.NodeAt[limit.Station];
        float grip = limit.DriverShare * MathF.Min(1f, _limitWet.GripAt(at));
        return MathF.Min(limit.Course.ReadSpeed(limit.Station, grip, 1f), _limitWet.CapAt(at));
    }
}
