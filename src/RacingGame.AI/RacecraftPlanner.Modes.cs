using RacingGame.Race.Protocol;
using RacingGame.Session.Race;

namespace RacingGame.AI;

public sealed partial class RacecraftPlanner
{
    private void UpdateStart(RaceView view, int selfId, float s, float v, float lateral, float deceleration, float dt)
    {
        bool waiting = view.Phase is RacePhase.Grid or RacePhase.Lights;
        // A planner that first sees its car at a standstill starts from there, even without lights.
        if (waiting || (!_seen && v < 2f))
        {
            (_lane, _laneHeld, _startProtected) = (lateral, true, true);
            (_startSeconds, _startMeters) = (0f, 0f);
            _startExit = MathF.Min(_track.ExitMeters(s), Settings.StartMaxMeters);
        }
        else if (_startProtected)
        {
            _startSeconds += dt;
            _startMeters += v * dt;
            if (_startSeconds >= Settings.StartLaneMaxSeconds || (_startSeconds >= Settings.StartLaneSeconds && v >= Settings.StartLaneSpeedMps)) _laneHeld = false;
            if (_startMeters >= _startExit) _startProtected = _laneHeld = false;
        }
        (_seen, _waiting) = (true, waiting);
        if (_laneHeld) _base = _lane - Tactics.SelfAt(view, selfId, s, 0f, deceleration).LineLateralMeters;
    }

    // The defence is available again once the corner is behind, even on a course with a single braking point.
    private void UpdateStraight(float s)
    {
        int onset = _track.Onset(s);
        bool passed = _track.InCorner(s) && _track.BrakeMeters(s) > 0f;
        if (passed || onset != _defendedOnset) _defendedOnset = -2;
        if (passed || onset != _drawnOnset) _drawnOnset = -2;
    }

    /// <summary>The level and the wet weather reach the shared speeds through the speed the driver reports. Slow filter: the driver may read its speed a little ahead.</summary>
    private void UpdateSpeedScale(float s, float lineSpeed, float dt)
    {
        float table = _track.Speed(_track.Node(s));
        if (table > 1f && float.IsFinite(lineSpeed))
            _speedScale += (Math.Clamp(lineSpeed / table, .4f, 1.15f) - _speedScale) * MathF.Min(1f, dt / 5f);
    }

    // The shift of an attack is not an excursion: only what goes past it counts. Once rejoining, the shift follows the car and the raw distance decides.
    private bool Rejoining(in RacecraftSelf self, float v)
    {
        if (self.Recovering) return true;
        if (_laneHeld) return false;
        if (_mode == RacecraftMode.Rejoin)
            return MathF.Abs(self.OffLineMeters) > 1.5f && v < (Settings.RejoinSpeedShare + .15f) * self.LineSpeedMps;
        float low = MathF.Min(0f, _applied), high = MathF.Max(0f, _applied);
        float excess = MathF.Max(low - self.OffLineMeters, self.OffLineMeters - high);
        return excess > Settings.RejoinOffLineMeters && v < Settings.RejoinSpeedShare * self.LineSpeedMps;
    }

    private (float Shift, float Cap) PlanRejoin(in RacecraftSelf self, in Room room, float lateral, float v, float dt)
    {
        float side = room.Clamp(Math.Clamp(self.OffLineMeters, -Settings.MaxShiftMeters, Settings.MaxShiftMeters));
        bool threatened = false;
        for (int i = 0; i < _count && !threatened; i++)
        {
            ref readonly Neighbour o = ref _cars[i];
            if (o.Ahead) continue;
            float closing = o.Speed - v, line = lateral - self.OffLineMeters, other = lateral + o.Lateral;
            threatened = closing > 0f && MathF.Max(o.Gap, 0f) < Settings.RejoinClearSeconds * closing &&
                other > MathF.Min(lateral, line) - o.Clearance && other < MathF.Max(lateral, line) + o.Clearance;
        }
        if (_modeSeconds == 0f) _base = side;
        if (threatened && _waitSeconds < Settings.RejoinMaxWaitSeconds)
        {
            _waitSeconds += dt;
            _base = side;
            return (side, Settings.RejoinSpeedMps);
        }
        return (_base, float.PositiveInfinity);
    }

    // Straight line only: away from the inside of the next corner, which the faster car takes, unless that car has already chosen its side: never move across it.
    private void PlanYield(in Situation now, in Room room, ref float shift, ref float cap)
    {
        if (_track.StraightMeters(now.Node) < MathF.Max(15f, .5f * now.Speed)) return;
        int turn = _track.Turn(now.Node), behind = NearestBehind();
        float side = turn != 0 ? -turn : room.Left > -room.Right ? 1f : -1f;
        float clearance = behind < 0 ? 2.5f : _cars[behind].Clearance, taken = behind < 0 ? 0f : _cars[behind].Offset - _applied;
        if (behind >= 0 && MathF.Abs(taken) > .5f * _cars[behind].Width) side = -MathF.Sign(taken);
        shift = side * (clearance + Settings.ExtraClearanceMeters);
        cap = Settings.YieldSpeedShare * now.LineSpeed;
    }

    private void UpdateSlower(in Situation now, float dt)
    {
        int id = now.Blocker < 0 ? -1 : _cars[now.Blocker].Id;
        // During an attack the target leaves the path of the car: keep judging it.
        if (_mode == RacecraftMode.Attack && Find(_target) >= 0) id = _target;
        if (id != _slowerId) (_slowerId, _slower) = (id, 0f);
        if (id < 0) return;
        ref readonly Neighbour o = ref _cars[Find(id)];
        float share = Math.Clamp(LineSpeedAt(in o) / MathF.Max(o.Speed, 1f) - 1f, -.1f, .2f);
        _slower += (share - _slower) * MathF.Min(1f, dt / Settings.AttackSlowerSeconds);
    }

    private float LineSpeedAt(in Neighbour o) => _track.Speed(_track.Node(o.Node)) * _speedScale;

    private bool StartsAttack(RaceView view, int selfId, in Situation now, out int target, out int side)
    {
        (target, side) = (-1, 0);
        if (now.Blocker < 0) return false;
        ref readonly Neighbour o = ref _cars[now.Blocker];
        if (_cooldown > 0f) return Refuse(o.Id, AttackRefusal.Cooldown);
        if (now.Speed < Settings.AttackMinSpeedMps) return Refuse(o.Id, AttackRefusal.Speed);
        // A car to drive round is not attacked: not a refusal.
        if (IsObstacle(in o, now.Speed)) return false;
        if (o.Gap > Settings.AttackRangeSeconds * now.Speed) return Refuse(o.Id, AttackRefusal.Range);
        if (now.BrakeMeters < MathF.Max(2f * Settings.AttackAbortMeters, Settings.AttackMinSeconds * now.Speed)) return Refuse(o.Id, AttackRefusal.Braking);
        float closing = now.Speed - o.Speed, seconds = MathF.Min(now.BrakeMeters / now.Speed, 8f);
        bool gains = closing > Settings.AttackMinClosingMps &&
            o.Gap < closing * seconds + Settings.AttackGapMeters + Settings.AttackAggressionMeters * _aggression;
        if (!gains && _slower < Settings.AttackSlowerShare) return Refuse(o.Id, AttackRefusal.Gain);
        Room room = AttackRoom(view, selfId, in now, in o);
        int inside = _track.Turn(now.Node);
        if (inside == 0) inside = NearestSide(in o);
        if (SideIsFree(in o, inside, in room, now.Speed, AttackShift(in o, inside))) side = inside;
        else if (MathF.Max(closing, LineSpeedAt(in o) - o.Speed) > Settings.AttackOutsideMps && SideIsFree(in o, -inside, in room, now.Speed, AttackShift(in o, -inside))) side = -inside;
        else return Refuse(o.Id, AttackRefusal.Side);
        target = o.Id;
        return true;
    }

    private bool AttackHolds(RaceView view, int selfId, in Situation now, out int target)
    {
        target = _target;
        int index = Find(_target);
        if (index < 0) return Abort(AttackAbort.Lost);
        ref readonly Neighbour o = ref _cars[index];
        if (!o.Ahead) return Abort(AttackAbort.Other);
        if (o.Gap > (Settings.AttackRangeSeconds + .4f) * now.Speed) return Abort(AttackAbort.Lost);
        if (_modeSeconds > Settings.AttackMaxSeconds) return Abort(AttackAbort.Time);
        if (o.Gap > 0f && now.BrakeMeters <= Settings.AttackAbortMeters) return Abort(AttackAbort.Braking);
        // As far as at the start: a side that runs out is left while the car is still behind, not once the two overlap.
        Room room = AttackRoom(view, selfId, in now, in o);
        return SideIsFree(in o, _side, in room, now.Speed, AttackShift(in o, _side)) || Abort(AttackAbort.Side);
    }

    /// <summary>Distance the own car travels before it comes up with the tail of the target, both run on the speeds of the line, the target at the share of them it holds now;
    /// +∞ when it does not get there before the next apex.</summary>
    private float MeetMeters(in Neighbour o, in Situation now)
    {
        float limit = MathF.Min(_track.ApexMeters(now.Node), Settings.MeetMaxMeters), step = _track.SpacingMeters, acceleration = Settings.MeetAccelerationMps2;
        float share = MathF.Min(1f, o.Speed / MathF.Max(LineSpeedAt(in o), 1f));
        float own = MathF.Max(now.Speed, 5f), other = MathF.Max(o.Speed, 1f), gap = o.Gap, node = o.Node;
        for (float x = 0f; x < limit; x += step)
        {
            float next = MathF.Min(MathF.Sqrt(own * own + 2f * acceleration * step), _track.Speed(_track.Node(_track.Move(now.Node, x + step))) * _speedScale);
            float seconds = step / MathF.Max(.5f * (own + next), 5f);
            own = next;
            other = MathF.Min(MathF.Sqrt(other * other + 2f * acceleration * other * seconds), _track.Speed(_track.Node(node)) * _speedScale * share);
            node = _track.Move(node, other * seconds);
            gap += other * seconds - step;
            if (gap <= 0f) return x + step;
        }
        return float.PositiveInfinity;
    }

    /// <summary>Room over what the attack drives: up to a little past the point where it reaches its target, the next apex at most. A side that runs out further on does not count.
    /// Out of reach, the time a pass takes up to the braking point. Never less than what the car sees for its own shift.</summary>
    private Room AttackRoom(RaceView view, int selfId, in Situation now, in Neighbour o)
    {
        float meet = MeetMeters(in o, in now);
        float meters = float.IsFinite(meet) ? meet + Settings.AttackRoomAfterSeconds * now.Speed
            : MathF.Min(Math.Clamp(Settings.AttackRoomSeconds * now.Speed, 20f, 200f), now.BrakeMeters);
        meters = MathF.Max(MathF.Min(meters, _track.ApexMeters(now.Node)), .6f * now.Speed + 10f);
        return RoomOver(view, selfId, now.Node, meters, now.Deceleration);
    }

    private bool StartsDefence(int selfId, in Situation now, in Room room, out int target, out float shift)
    {
        (target, shift) = (-1, 0f);
        int onset = _track.Onset(now.Node), turn = _track.Turn(now.Node), index = NearestBehind();
        if (_aggression < Settings.DefendMinAggression || onset < 0 || turn == 0 || index < 0 || onset == _defendedOnset) return false;
        if (now.BrakeMeters < Settings.DefendMinBrakeMeters || now.BrakeMeters > 6f * now.Speed || _track.StraightMeters(now.Node) <= 0f) return false;
        ref readonly Neighbour o = ref _cars[index];
        float closing = o.Speed - now.Speed;
        if (closing < .3f || o.Gap > Settings.DefendRangeSeconds * now.Speed || MathF.Abs(o.Lateral) > o.Clearance + 1f) return false;
        if (o.Gap < Settings.DefendMinGapMeters && closing > Settings.DefendMaxClosingMps) return false;
        if (onset != _drawnOnset)
        {
            _drawnOnset = onset;
            _drawn = AiRandom.For((ulong)onset, selfId, (ulong)++_draws).NextFloat01() < _aggression;
        }
        float space = turn > 0 ? room.Left : -room.Right;
        if (!_drawn || Settings.DefendRoomShare * space < .5f) return false;
        (target, shift) = (o.Id, turn * Settings.DefendRoomShare * space);
        return true;
    }

    // The place taken is kept through the braking; the edge then brings the car back to the line at the apex.
    private bool DefenceHolds(in Situation now, out int target)
    {
        target = _target;
        int index = Find(_target);
        return index >= 0 && !_cars[index].Ahead && _cars[index].Gap < Settings.DefendReleaseSeconds * now.Speed &&
            _track.Onset(now.Node) == _defendedOnset && _modeSeconds < Settings.DefendMaxSeconds;
    }

    /// <summary>Goes round a car much slower than the own one. The side of the tactics comes first; the planner then keeps it, and finds one at a standstill or further than the tactics may go.</summary>
    private bool Avoid(RaceView view, int selfId, in Situation now, in TacticalPlan tactics, ref float shift)
    {
        if (now.Blocker < 0 || !IsObstacle(in _cars[now.Blocker], now.Speed))
        {
            _bypassId = -1;
            return false;
        }
        ref readonly Neighbour o = ref _cars[now.Blocker];
        if (o.Id != _bypassId) (_bypassId, _bypassSide) = (o.Id, 0);
        if (_bypassSide == 0 && tactics.LateralShiftMeters != 0f) _bypassSide = tactics.LateralShiftMeters > o.Offset ? 1 : -1;
        // Room until the car is passed, not only up to where it is now: giving the shift back at its tail leaves no distance to brake. Ten metres past it at speed, its length at walking pace.
        float reach = o.Distance + MathF.Min(10f, o.Distance - o.Gap + 1f + .3f * now.Speed), pass = reach * now.Speed / MathF.Max(now.Speed - o.Speed, 1f);
        Room room = RoomOver(view, selfId, now.Node, MathF.Min(MathF.Max(reach, pass), 200f), now.Deceleration);
        int first = _bypassSide != 0 ? _bypassSide : NearestSide(in o);
        if (SideIsFree(in o, first, in room, now.Speed, o.Offset + first * (o.Clearance + Settings.ExtraClearanceMeters))) _bypassSide = first;
        else if (SideIsFree(in o, -first, in room, now.Speed, o.Offset - first * (o.Clearance + Settings.ExtraClearanceMeters))) _bypassSide = -first;
        else
        {
            _bypassSide = 0;
            return false;
        }
        shift = o.Offset + _bypassSide * (o.Clearance + Settings.ExtraClearanceMeters);
        return true;
    }

    /// <summary>Shift that passes a car on one side: from the line, as far as its clearance asks and never towards it. A line that already goes by clear is kept.</summary>
    private float AttackShift(in Neighbour o, int side)
    {
        float beside = o.Offset + side * (o.Clearance + Settings.ExtraClearanceMeters);
        return side > 0 ? MathF.Max(beside, 0f) : MathF.Min(beside, 0f);
    }

    // Side whose clearance is closest to the line, the left one when both are equal.
    private static int NearestSide(in Neighbour o) => o.Offset <= 0f ? 1 : -1;

    /// <summary>A car to drive round rather than to follow: stopped, or slow for the own speed and for the place. A car at the normal speed of a hairpin is not one for a car that still brakes.</summary>
    private bool IsObstacle(in Neighbour o, float speed)
    {
        // Only for a car that can still stop behind it: a pass under way when the flag comes out is finished, not cut short onto the queue.
        if (_yellow && speed * speed < 1.6f * _deceleration * MathF.Max(o.Gap - 2f, 0f) + 1f && Queues(in o)) return false;
        if (o.Speed < Settings.StoppedMps) return !_laneHeld || _startSeconds >= Settings.StartGraceSeconds;
        float line = LineSpeedAt(in o);
        if (_yellow) return o.Speed < Settings.CautionObstacleShare * line;
        float share = Tactics.Settings.SlowRatio;
        return o.Speed < share * speed && o.Speed < share * line;
    }

    /// <summary>Under a yellow flag, a slow car right behind another slow one waits for its turn to go round it: it keeps its place, unless the wait has lasted too long to be one.</summary>
    private bool Queues(in Neighbour o)
    {
        if (_blockedSeconds >= Settings.CrawlWithoutSideSeconds) return false;
        for (int i = 0; i < _count; i++)
        {
            ref readonly Neighbour next = ref _cars[i];
            float apart = next.Distance - o.Distance;
            if (next.Id != o.Id && next.Ahead && apart > 0f && apart < Settings.QueueMeters && next.Speed < Settings.CautionObstacleShare * LineSpeedAt(in next)) return true;
        }
        return false;
    }

    // A free side holds the clearance within the edges, and no other car is there or about to be.
    private bool SideIsFree(in Neighbour target, int side, in Room room, float speed, float wanted)
    {
        float shift = room.Clamp(Math.Clamp(wanted, -Settings.MaxShiftMeters, Settings.MaxShiftMeters));
        if (side * (shift - target.Offset) < target.Clearance) return false;
        for (int i = 0; i < _count; i++)
        {
            ref readonly Neighbour o = ref _cars[i];
            if (o.Id == target.Id || o.Distance > target.Distance + 10f) continue;
            // Four metres at speed, next to none between two cars at a standstill: the first of a queue goes, the others wait for it.
            if (!o.Ahead && o.Gap > MathF.Min(4f, .5f + MathF.Max(o.Speed, speed)) + MathF.Max(0f, o.Speed - speed)) continue;
            // A car that follows in the same path is on neither side: a queue behind a stopped car would hold itself for ever.
            if (!o.Ahead && o.Gap > 0f && MathF.Abs(o.Lateral) < .5f * o.Width && o.Speed - speed < 1f) continue;
            if (MathF.Abs(o.Offset - shift) < o.Clearance) return false;
        }
        return true;
    }

    /// <summary>Offset from the line of a car alongside, the closest to the own path now and where the line leads in the next second. A car on a line of its own stays where it is
    /// on the road while this line moves across it: its place is owed there too, less what the driver can still move before getting there.</summary>
    private float OffsetAhead(RaceView view, int selfId, in Situation now, in Neighbour o)
    {
        float offset = o.Offset;
        // A car that holds its lane of the grid does not go where the line goes.
        if (_laneHeld || _stray[o.Id] < Settings.StrayMps) return offset;
        float length = MathF.Abs(o.Distance) - o.Gap;
        for (int k = 1; k <= 4; k++)
        {
            float t = .25f * k * Settings.AlongsideAheadSeconds;
            if (MathF.Abs(o.Distance + (o.Speed - now.Speed) * t) > length + Tactics.Settings.AlongsideMeters) continue;
            float there = o.RoadLateral - Tactics.SelfAt(view, selfId, _track.Move(now.Node, now.Speed * t), 0f, now.Deceleration).LineLateralMeters;
            float spare = .5f * AiDriver.MinShiftAccelerationMps2 * t * t;
            offset = o.OnLeft ? MathF.Min(offset, there + spare) : MathF.Max(offset, there - spare);
        }
        return offset;
    }

    /// <summary>Leaves every car alongside its clearance, and its width up to the edge. The car behind lifts when it has no right to the corner or when two cars do not fit.</summary>
    /// <returns>The shifts between which the cars alongside are clear; reversed when two of them do not fit.</returns>
    private (float Low, float High) KeepSides(RaceView view, int selfId, in Situation now, in Room room, in RaceViewCar me, ref float shift, ref float cap)
    {
        float low = float.NegativeInfinity, high = float.PositiveInfinity;
        for (int i = 0; i < _count; i++)
        {
            ref readonly Neighbour o = ref _cars[i];
            if (!o.Beside) continue;
            // A car that comes closer gets up to half a metre more.
            float clearance = o.Clearance + Math.Clamp((o.OnLeft ? -.3f : .3f) * o.LateralSpeed, 0f, .5f);
            bool obstacle = IsObstacle(in o, now.Speed);
            float offset = OffsetAhead(view, selfId, in now, in o);
            if (o.OnLeft) high = MathF.Min(high, (obstacle ? offset : MathF.Min(offset, room.Left)) - clearance);
            else low = MathF.Max(low, (obstacle ? offset : MathF.Max(offset, room.Right)) + clearance);
        }
        // Two cars that do not fit between the edges, or a car squeezed between two others.
        bool narrow = low > high + .2f || high < room.Right - .2f || low > room.Left + .2f;
        shift = low > high ? (low + high) / 2f : Math.Clamp(shift, low, high);
        bool corner = _track.InCorner(now.Node) || now.BrakeMeters < .5f * now.Speed;
        for (int i = 0; i < _count; i++)
        {
            ref readonly Neighbour o = ref _cars[i];
            // An obstacle is passed, never waited for.
            if (!o.Beside || !o.Ahead || IsObstacle(in o, now.Speed)) continue;
            if (narrow || (corner && o.Distance > me.HalfLengthMeters)) cap = MathF.Min(cap, MathF.Max(o.Speed - 1f, Settings.CrawlMps));
        }
        return (low, high);
    }
}
