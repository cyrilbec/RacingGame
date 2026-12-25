using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;
using RacingGame.Session.Race;

namespace RacingGame.AI;

/// <summary>What the driver is doing with the cars around it.</summary>
public enum RacecraftMode : byte { Free, Follow, Attack, Defend, Alongside, Yield, Caution, Rejoin }

/// <summary>State of the car at a decision: position on the line, own speed, speed the line allows there, deceleration available.</summary>
/// <param name="OffLineMeters">Signed distance to the line without its shift, positive to the left.</param>
public readonly record struct RacecraftSelf(float FractionalNode, float SpeedMps, float LineSpeedMps, float DecelerationMps2, float OffLineMeters, bool Recovering);

/// <summary>Decision of the race driver: shift of the line (positive to the left), cap on the speed (+∞: none), share of the grip left by the air of the car ahead (one: clean air).</summary>
public readonly record struct RacecraftPlan(float LateralShiftMeters, float SpeedCapMps, float AirGripShare, RacecraftMode Mode, int TargetId)
{
    /// <summary>Share of its grip the driver plans its speed on (one: all of it): the rest moves the car across under the brakes and in a corner.</summary>
    public float PaceShare { get; init; } = 1f;

    public static RacecraftPlan Neutral => new(0f, float.PositiveInfinity, 1f, RacecraftMode.Free, -1);
}

/// <summary>Races the cars around: overtakes, defends, stays side by side, obeys the flags and comes back safely (<c>contrat-course.md</c>, plan 144). It holds the state of one driver.</summary>
/// <remarks>Positions are compared relative to the line (<c>Neighbour.Offset</c>): two cars that keep their shifts stay clear of each other while the line crosses the road.
/// Of two cars, only the one behind ever lifts (<c>Neighbour.Ahead</c> is antisymmetric, even at the same station), so they never wait for each other.</remarks>
public sealed partial class RacecraftPlanner
{
    /// <summary>Rate at which the driver applies a shift (<c>contrat-course.md</c>, § 5): the planner only follows it to know where the car should be.</summary>
    private const float DriverShiftRateMps = 2.5f;

    private readonly RacecraftTrack _track;
    private readonly float _aggression;
    private readonly Neighbour[] _cars;
    // Mean speed at which each car wanders across the line, by identifier: what tells a car on a line of its own.
    private readonly float[] _stray = new float[RaceView.Capacity];
    private float _dt, _deceleration;
    private int _count;

    private RacecraftMode _mode;
    private bool _yellow, _racing;
    private float _modeSeconds, _cooldown, _shift, _applied, _base, _speedScale;
    private int _target, _side;
    // Slower car ahead, and the side chosen round an obstacle.
    private int _slowerId, _bypassId, _bypassSide;
    private float _slower, _blockedSeconds, _creepSeconds, _waitSeconds;
    // The car moves across at the wrong time, and since when it is settled again.
    private bool _crossing;
    private float _settledSeconds;
    // Defence: one draw and one move per straight, named by its braking point.
    private int _drawnOnset, _defendedOnset, _draws;
    private bool _drawn;
    private float _defendShift;
    // Start: lane of the grid, then no attack before the exit of the first corner.
    private bool _seen, _waiting, _laneHeld, _startProtected;
    private float _lane, _startSeconds, _startMeters, _startExit;

    /// <param name="lineSpeeds">Speed of the line at every node of its corridor, at the level of the driver, in m/s.</param>
    public RacecraftPlanner(RoadAlignment road, RacingLine line, IReadOnlyList<float> lineSpeeds, float aggression, TacticalPlanner tactics)
        : this(new RacecraftTrack(line, lineSpeeds), aggression, tactics) { }

    /// <summary>As the other constructor, with the tables of the line shared between the cars that drive it.</summary>
    public RacecraftPlanner(RacecraftTrack track, float aggression, TacticalPlanner tactics, RacecraftSettings? settings = null)
    {
        (_track, _aggression, Tactics, Settings) = (track, Math.Clamp(aggression, 0f, 1f), tactics, settings ?? new RacecraftSettings());
        _cars = new Neighbour[2 * tactics.Settings.Neighbours];
        Reset();
    }

    public TacticalPlanner Tactics { get; }
    public RacecraftSettings Settings { get; }
    public RacecraftMode Mode => _mode;

    public void Reset()
    {
        _count = _draws = _side = _bypassSide = 0;
        _mode = RacecraftMode.Free;
        _modeSeconds = float.PositiveInfinity;
        _cooldown = _shift = _applied = _base = _slower = _blockedSeconds = _creepSeconds = _waitSeconds = _defendShift = _settledSeconds = 0f;
        _lane = _startSeconds = _startMeters = _startExit = 0f;
        _speedScale = 1f;
        _target = _slowerId = _bypassId = -1;
        _drawnOnset = _defendedOnset = -2;
        Array.Clear(_stray);
        ResetCounters();
        _yellow = _racing = _drawn = _seen = _waiting = _laneHeld = _startProtected = _crossing = false;
    }

    /// <summary>Decides from the view and the state of the car, without any allocation. The only draw (whether to defend) depends on the car and the corner alone.</summary>
    public RacecraftPlan Decide(RaceView view, int selfId, in RacecraftSelf self, float dt)
    {
        ref readonly RaceViewCar me = ref view.Car(selfId);
        if (!me.Present) return RacecraftPlan.Neutral;
        RaceViewRace race = view.Race(selfId);
        bool blue = (race.Flags & RaceFlags.Blue) != 0;
        _yellow = (race.Flags & RaceFlags.Yellow) != 0;
        float s = self.FractionalNode, v = MathF.Max(me.SpeedAlongMps, 0f);
        _modeSeconds += _dt = dt;
        _deceleration = self.DecelerationMps2;
        _abort = AttackAbort.Other;
        _cooldown = MathF.Max(0f, _cooldown - dt);
        _applied = Approach(_applied, _shift, DriverShiftRateMps * dt);
        _base = Approach(_base, 0f, Settings.ReturnRateMps * dt);
        UpdateSpeedScale(s, self.LineSpeedMps, dt);
        UpdateStart(view, selfId, s, v, me.LateralMeters, self.DecelerationMps2, dt);
        UpdateStraight(s);

        bool rejoining = Rejoining(in self, v);
        TacticalSettings tactical = Tactics.Settings;
        float horizon = Math.Clamp(tactical.HorizonSeconds * v, tactical.MinHorizonMeters, tactical.MaxHorizonMeters);
        float behind = rejoining ? Settings.RejoinLookBehindMeters : MathF.Max(tactical.MinHorizonMeters, Settings.DefendReleaseSeconds * v + 10f);
        Scan(view, selfId, in me, s, self.DecelerationMps2, horizon, behind);
        if (_count == 0 && !_yellow && !blue)
        {
            _abort = AttackAbort.Lost;
            SetMode(RacecraftMode.Free, -1);
            _base = _shift = _blockedSeconds = _creepSeconds = 0f;
            return RacecraftPlan.Neutral with { PaceShare = PaceShare(s, v, self.OffLineMeters) };
        }

        float preview = v * .6f + 10f;
        // The place beside a slow car is given back once it is passed, not while going by.
        bool goesBy = GoesBy(v);
        Room near = RoomOver(view, selfId, s, goesBy ? 5f + .3f * v : preview, self.DecelerationMps2);
        Room room = goesBy ? near : RoomAhead(view, selfId, s, v, preview, near, self.DecelerationMps2);
        if (_waiting)
        {
            SetMode(RacecraftMode.Free, -1);
            _shift = room.Clamp(_base);
            return new(_shift, float.PositiveInfinity, 1f, RacecraftMode.Free, -1);
        }
        TacticalPlan tactics = Tactics.Decide(view, selfId, s, preview, self.DecelerationMps2);
        Situation now = new(s, v, _track.BrakeMeters(s), self.LineSpeedMps, self.DecelerationMps2, Blocker());
        UpdateSlower(in now, dt);

        bool racing = _racing = !_startProtected && !race.Finished && !_yellow;
        RacecraftMode wanted = Select(view, selfId, in now, in room, rejoining, blue, racing, out int target, out int side, out float defendShift);
        // A change that comes too early goes through the plain following, whose plan always exists.
        if (wanted != _mode && !MayEnter(wanted)) (wanted, target) = (RacecraftMode.Follow, now.Blocker < 0 ? -1 : _cars[now.Blocker].Id);
        if (wanted != _mode)
        {
            if (wanted == RacecraftMode.Attack) _side = side;
            if (wanted == RacecraftMode.Defend) (_defendShift, _defendedOnset) = (defendShift, _track.Onset(s));
        }
        SetMode(wanted, target);

        float shift = _base, cap = float.PositiveInfinity;
        switch (_mode)
        {
            case RacecraftMode.Rejoin:
                (shift, cap) = PlanRejoin(in self, in room, me.LateralMeters, v, dt);
                break;
            case RacecraftMode.Attack:
                ref readonly Neighbour attacked = ref _cars[Find(_target)];
                shift = AttackShift(in attacked, _side);
                break;
            case RacecraftMode.Defend:
                shift = _defendShift;
                break;
            case RacecraftMode.Yield:
                if (!Avoid(view, selfId, in now, in tactics, ref shift)) PlanYield(in now, in room, ref shift, ref cap);
                break;
            case RacecraftMode.Follow:
                Avoid(view, selfId, in now, in tactics, ref shift);
                // The following of the tactics keeps its distance: not from the car that is about to be passed.
                if (now.Blocker < 0 || !Preparing(in _cars[now.Blocker], v)) cap = tactics.SpeedCapMps;
                break;
            // The neighbour of the grid does not keep a car behind one that has stalled ahead of it.
            case RacecraftMode.Alongside:
            case RacecraftMode.Caution:
                Avoid(view, selfId, in now, in tactics, ref shift);
                break;
        }
        if (_yellow) cap = MathF.Min(cap, Settings.CautionSpeedShare * self.LineSpeedMps);
        (float low, float high) = KeepSides(view, selfId, in now, in room, in me, ref shift, ref cap);
        if (!_laneHeld) shift = Math.Clamp(shift, -Settings.MaxShiftMeters, Settings.MaxShiftMeters);
        shift = room.Clamp(shift);
        // The place given back ahead of time waits for a car alongside: the shift already taken is kept, never widened, while the edges on the preview allow it.
        if (low <= high)
            shift = Math.Clamp(shift, MathF.Min(low, MathF.Min(near.Left, MathF.Max(_applied, 0f))), MathF.Max(high, MathF.Max(near.Right, MathF.Min(_applied, 0f))));
        cap = MathF.Min(cap, FollowCap(view, selfId, in now, shift));
        cap = MathF.Min(cap, ShiftedLineCap(in now, shift));
        cap = Unblock(in now, self.Recovering, cap, dt);
        _shift = shift;
        return new(shift, cap, AirShare(v), _mode, _target) { PaceShare = PaceShare(s, v, self.OffLineMeters) };
    }

    private RacecraftMode Select(RaceView view, int selfId, in Situation now, in Room room, bool rejoining, bool blue, bool racing,
        out int target, out int side, out float defendShift)
    {
        (target, side, defendShift) = (-1, 0, 0f);
        int blocker = now.Blocker < 0 ? -1 : _cars[now.Blocker].Id;
        if (rejoining) return RacecraftMode.Rejoin;
        if (_yellow)
        {
            target = blocker;
            return RacecraftMode.Caution;
        }
        int beside = NearestBeside();
        if (beside >= 0)
        {
            target = _cars[beside].Id;
            return RacecraftMode.Alongside;
        }
        if (blue)
        {
            int behind = NearestBehind();
            target = behind < 0 ? -1 : _cars[behind].Id;
            return RacecraftMode.Yield;
        }
        if (racing)
        {
            if (_mode == RacecraftMode.Attack ? AttackHolds(view, selfId, in now, out target)
                : MayEnter(RacecraftMode.Attack) && StartsAttack(view, selfId, in now, out target, out side)) return RacecraftMode.Attack;
            if (_mode == RacecraftMode.Defend ? DefenceHolds(in now, out target)
                : MayEnter(RacecraftMode.Defend) && StartsDefence(selfId, in now, in room, out target, out defendShift)) return RacecraftMode.Defend;
        }
        target = blocker;
        return blocker >= 0 ? RacecraftMode.Follow : RacecraftMode.Free;
    }

    private bool MayEnter(RacecraftMode mode) =>
        mode is RacecraftMode.Alongside or RacecraftMode.Caution or RacecraftMode.Follow || _modeSeconds >= Settings.MinModeSeconds;

    private void SetMode(RacecraftMode mode, int target)
    {
        if (mode != _mode)
        {
            CountModeChange(mode, target);
            // An attack that did not lead alongside, or a car alongside that stayed ahead: wait before the next one.
            int previous = Find(_target);
            if ((_mode == RacecraftMode.Attack && mode != RacecraftMode.Alongside) ||
                (_mode == RacecraftMode.Alongside && previous >= 0 && _cars[previous].Ahead))
                _cooldown = float.Lerp(Settings.AttackCooldownAtZeroAggression, Settings.AttackCooldownAtFullAggression, _aggression);
            if (_mode == RacecraftMode.Rejoin) _waitSeconds = 0f;
            (_mode, _modeSeconds) = (mode, 0f);
        }
        _target = target;
    }

    private static float Approach(float value, float target, float step) => value + Math.Clamp(target - value, -step, step);
}
