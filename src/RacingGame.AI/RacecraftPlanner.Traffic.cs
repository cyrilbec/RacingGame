using RacingGame.Session.Race;

namespace RacingGame.AI;

public sealed partial class RacecraftPlanner
{
    /// <summary>A car around, seen from the own one.</summary>
    /// <param name="Node">Its fractional node on the line.</param>
    /// <param name="Distance">Centre to centre along the road, positive ahead.</param>
    /// <param name="Lateral">Its offset from the own car, positive to the left.</param>
    /// <param name="LateralSpeed">Rate of <paramref name="Lateral"/>.</param>
    /// <param name="RoadLateral">Its offset from the axis of the road, and its rate.</param>
    /// <param name="Offset">Its offset from the line where it is: the shift a driver would need to be there.</param>
    /// <param name="Drift">Rate of <paramref name="Offset"/>: zero for a car that follows the line at any shift, whatever the line does on the road.</param>
    /// <param name="Gap">Bumper to bumper, negative when the lengths overlap.</param>
    /// <param name="Clearance">Lateral distance between centres that keeps the two cars apart.</param>
    /// <param name="Width">Lateral distance between centres at which they touch.</param>
    /// <param name="Beside">Alongside: overlap in length, with the margins of the tactics.</param>
    /// <param name="Age">Age of its state in the view.</param>
    private readonly record struct Neighbour(int Id, float Node, float Distance, float Lateral, float LateralSpeed, float RoadLateral, float RoadLateralSpeed, float Offset, float Drift, float Gap, float Speed,
        float Clearance, float Width, bool Ahead, bool Beside, bool OnLeft, float Age);

    /// <summary>Shifts the edges allow, zero always included: the line itself is legal even where it runs closer to the edge than the margins.</summary>
    private readonly record struct Room(float Left, float Right)
    {
        public float Clamp(float shift) => Math.Clamp(shift, Right, Left);
    }

    private readonly record struct Situation(float Node, float Speed, float BrakeMeters, float LineSpeed, float Deceleration, int Blocker);

    private void Scan(RaceView view, int selfId, in RaceViewCar me, float s, float deceleration, float ahead, float behind)
    {
        _count = 0;
        int count = view.Count, rank = view.RankOf(selfId), most = Math.Min(Tactics.Settings.Neighbours, count - 1);
        if (rank < 0) return;
        for (int k = 1; k <= most; k++)
        {
            int id = view.IdAtRank((rank + k) % count);
            float distance = view.GapAhead(selfId, id);
            if (!IsAhead(selfId, id, distance) || distance > ahead) break;
            Add(view, selfId, id, in me, s, deceleration, distance, true);
        }
        for (int k = 1; k <= most; k++)
        {
            int id = view.IdAtRank((rank - k + count) % count);
            float distance = view.GapAhead(selfId, id);
            if (IsAhead(selfId, id, distance) || -distance > behind) break;
            Add(view, selfId, id, in me, s, deceleration, distance, false);
        }
    }

    // At the same station exactly one of the two cars is ahead of the other; the ring sorts them by index too.
    private static bool IsAhead(int selfId, int id, float distance) => distance > 0f || (distance == 0f && id > selfId);

    private void Add(RaceView view, int selfId, int id, in RaceViewCar me, float s, float deceleration, float distance, bool ahead)
    {
        ref readonly RaceViewCar o = ref view.Car(id);
        TacticalSettings tactical = Tactics.Settings;
        float node = _track.Move(s, distance), lateral = o.LateralMeters - me.LateralMeters;
        float length = me.HalfLengthMeters + o.HalfLengthMeters, width = me.HalfWidthMeters + o.HalfWidthMeters;
        float clearance = width + tactical.SideMarginMeters + MathF.Min(o.SigmaMeters, Settings.MaxSigmaMeters);
        float gap = MathF.Abs(distance) - length, reach = tactical.AlongsideMeters + (_mode == RacecraftMode.Alongside && _target == id ? 1f : 0f);
        // Bumper to bumper on the same path is following, not running side by side.
        bool beside = gap < reach && MathF.Abs(lateral) < clearance + 3f && (gap < 0f || MathF.Abs(lateral) > .8f * width);
        float offset = o.LateralMeters - Tactics.SelfAt(view, selfId, node, 0f, deceleration).LineLateralMeters;
        float step = _track.SpacingMeters, slope = (Tactics.SelfAt(view, selfId, _track.Move(node, step), 0f, deceleration).LineLateralMeters
            - Tactics.SelfAt(view, selfId, _track.Move(node, -step), 0f, deceleration).LineLateralMeters) / (2f * step);
        float drift = o.SpeedLateralMps - slope * MathF.Max(o.SpeedAlongMps, 0f);
        _stray[id] += (MathF.Min(MathF.Abs(drift), Settings.StrayMps * 4f) - _stray[id]) * MathF.Min(1f, _dt / Settings.StraySeconds);
        bool onLeft = MathF.Abs(lateral) < .05f ? id < selfId : lateral > 0f;
        _cars[_count++] = new(id, node, distance, lateral, o.SpeedLateralMps - me.SpeedLateralMps, o.LateralMeters, o.SpeedLateralMps, offset, drift, gap, MathF.Max(o.SpeedAlongMps, 0f),
            clearance, width, ahead, beside, onLeft, o.AgeSeconds);
    }

    private int Find(int id)
    {
        for (int i = 0; i < _count; i++)
            if (_cars[i].Id == id) return i;
        return -1;
    }

    // Nearest car ahead in the path of the car, or in the one it goes back to.
    private int Blocker()
    {
        int best = -1;
        float hysteresis = Tactics.Settings.AlongsideHysteresisMeters;
        for (int i = 0; i < _count; i++)
        {
            ref readonly Neighbour o = ref _cars[i];
            if (!o.Ahead || o.Beside || (best >= 0 && o.Gap >= _cars[best].Gap)) continue;
            if (MathF.Abs(o.Lateral) < o.Clearance + hysteresis || MathF.Abs(o.Offset - _base) < o.Clearance) best = i;
        }
        return best;
    }

    private int NearestBeside()
    {
        int best = -1;
        for (int i = 0; i < _count; i++)
            if (_cars[i].Beside && (best < 0 || _cars[i].Gap < _cars[best].Gap)) best = i;
        return best;
    }

    private int NearestBehind()
    {
        int best = -1;
        for (int i = 0; i < _count; i++)
            if (!_cars[i].Ahead && !_cars[i].Beside && (best < 0 || _cars[i].Gap < _cars[best].Gap)) best = i;
        return best;
    }

    // The edges are compared with the line at the same place: over a distance the line itself crosses the road.
    private Room RoomOver(RaceView view, int selfId, float s, float meters, float deceleration)
    {
        float left = float.PositiveInfinity, right = float.NegativeInfinity;
        float step = MathF.Max(_track.SpacingMeters, meters / 8f);
        int samples = (int)MathF.Ceiling(meters / step);
        for (int i = 0; i <= samples; i++)
        {
            TacticalSelf at = Tactics.SelfAt(view, selfId, _track.Move(s, MathF.Min(i * step, meters)), 0f, deceleration);
            left = MathF.Min(left, at.LeftLimitMeters - at.LineLateralMeters);
            right = MathF.Max(right, at.RightLimitMeters - at.LineLateralMeters);
        }
        return new(MathF.Max(left, 0f), MathF.Min(right, 0f));
    }

    /// <summary>The edges on the path of the car: in full over the preview, then, up to two seconds ahead, less what a gentle return makes up before them.
    /// A shift is then given back before the place runs out, not in the corner that takes it.</summary>
    private Room RoomAhead(RaceView view, int selfId, float s, float speed, float preview, in Room near, float deceleration)
    {
        float left = near.Left, right = near.Right, step = MathF.Max(_track.SpacingMeters, speed / 5f);
        for (float d = preview + step; d < 2f * speed + 10f; d += step)
        {
            TacticalSelf at = Tactics.SelfAt(view, selfId, _track.Move(s, d), 0f, deceleration);
            float spare = Settings.EdgeReturnMps * (d - preview) / speed;
            left = MathF.Min(left, at.LeftLimitMeters - at.LineLateralMeters + spare);
            right = MathF.Max(right, at.RightLimitMeters - at.LineLateralMeters - spare);
        }
        return new(MathF.Max(left, 0f), MathF.Min(right, 0f));
    }

    /// <summary>Following cap of the tactics (<c>contrat-planificateur.md</c>, § 2.4) over every car ahead still in the path, now or once the shift is applied.
    /// Under a yellow flag the gap is doubled and a car on another path is not passed either, unless it is an obstacle.</summary>
    private float FollowCap(RaceView view, int selfId, in Situation now, float shift)
    {
        float cap = float.PositiveInfinity, factor = _yellow ? Settings.CautionGapFactor : 1f;
        for (int i = 0; i < _count; i++)
        {
            ref readonly Neighbour o = ref _cars[i];
            if (!o.Ahead) continue;
            bool held = _yellow && !IsObstacle(in o, now.Speed);
            bool overlaps = o.Beside ? MathF.Abs(o.Lateral) < o.Width
                : MathF.Abs(o.Lateral) < o.Clearance || MathF.Abs(o.Offset - shift) < o.Clearance - .25f;
            // The side of a defence is given back in the corner: it does not clear the car ahead, which brakes on the line it comes back to.
            overlaps |= _mode == RacecraftMode.Defend && !o.Beside && MathF.Abs(o.Offset - _base) < o.Clearance - .25f;
            overlaps |= Converges(view, selfId, in now, in o, shift);
            if (!held && !overlaps) continue;
            float limit;
            bool prepare = Preparing(in o, now.Speed);
            float brake = (prepare ? Settings.PrepareBrakeShare : Tactics.Settings.BrakeShare) * now.Deceleration;
            if (o.Gap <= 0f) limit = MathF.Max(o.Speed - (overlaps ? 2f : .5f), Settings.CrawlMps);
            else
            {
                bool stopped = o.Speed < Settings.StoppedMps && IsObstacle(in o, now.Speed);
                // Past a stopped car the full clearance is not needed at walking pace: a grid column goes by the one that has stalled beside it.
                if (stopped && MathF.Min(MathF.Abs(o.Lateral), MathF.Abs(o.Offset - shift)) > o.Width + Settings.CrawlClearanceMeters && o.Lateral * (o.Offset - shift) > 0f)
                {
                    cap = MathF.Min(cap, MathF.Max(Settings.CrawlMps, MathF.Sqrt(2f * brake * MathF.Max(o.Gap - Settings.StoppedGapMeters, 0f))));
                    continue;
                }
                float standoff = factor * (Tactics.Settings.StandstillGapMeters + (prepare ? Settings.PrepareHeadwaySeconds + o.Age : Tactics.HeadwaySeconds) * o.Speed);
                // Closing to pass, the two cars brake alike at best: the speed the one ahead can shed without warning is lost over the whole time of the answer.
                if (prepare) standoff += (Settings.PrepareReactionSeconds - Settings.PrepareHeadwaySeconds) * MathF.Max(0f, o.Speed - Settings.PrepareSlowMps);
                if (stopped) standoff = MathF.Max(standoff, Settings.StoppedGapMeters);
                float free = o.Gap - standoff;
                limit = free >= 0f ? MathF.Sqrt(o.Speed * o.Speed + 2f * brake * free) : MathF.Max(0f, o.Speed + .5f * free);
            }
            cap = MathF.Min(cap, limit);
        }
        return cap;
    }

    /// <summary>The slower car ahead that this one closes on to pass it: in a race, one it may attack.</summary>
    private bool Preparing(in Neighbour o, float speed) => _racing && _mode is RacecraftMode.Follow or RacecraftMode.Attack or RacecraftMode.Defend
        && o.Id == _slowerId && _slower >= Settings.AttackSlowerShare && !o.Beside && !IsObstacle(in o, speed);

    /// <summary>A car ahead that is clear of the path now and will not be when this one gets there: it moves across the line, or it drives a line of its own (a human),
    /// and two lines metres apart before a corner meet at its apex. The second one is taken to stay where it is on the road, while the own line crosses it.</summary>
    private bool Converges(RaceView view, int selfId, in Situation now, in Neighbour o, float shift)
    {
        float apart = o.Offset - shift, travel = o.Drift * Settings.DriftSeconds;
        if (apart * travel < 0f && MathF.Abs(o.Drift) > Settings.DriftMinMps && MathF.Abs(apart) - MathF.Abs(travel) < o.Width) return true;
        if (_stray[o.Id] < Settings.StrayMps) return false;
        float length = MathF.Abs(o.Distance) - o.Gap, top = MathF.Max(now.Speed, now.LineSpeed);
        for (int k = 1; k <= 8; k++)
        {
            // The own speed is the one the car would reach without a cap: a car already held back must not believe itself free.
            float t = .25f * k, mine = MathF.Min(top, now.Speed + 2.5f * t) * t;
            if (MathF.Abs(o.Distance + o.Speed * t - mine) > length + Tactics.Settings.AlongsideMeters) continue;
            float line = Tactics.SelfAt(view, selfId, _track.Move(now.Node, mine), 0f, now.Deceleration).LineLateralMeters + shift;
            if (MathF.Abs(o.RoadLateral + o.RoadLateralSpeed * MathF.Min(t, .5f) - line) < o.Clearance) return true;
        }
        return false;
    }

    /// <summary>Speed the shifted line allows: the radius shrinks on the inside, v'² = v² (1 - κ d), with the braking left before each node.</summary>
    private float ShiftedLineCap(in Situation now, float shift)
    {
        if (MathF.Abs(shift) < .1f) return float.PositiveInfinity;
        int first = _track.Node(now.Node), nodes = Math.Min(24, 2 + (int)(now.Speed / _track.SpacingMeters));
        float lowest = float.PositiveInfinity, brake = 2f * .6f * now.Deceleration * _track.SpacingMeters;
        for (int i = 0; i < nodes; i++)
        {
            float tighter = _track.Curvature(first + i) * shift;
            if (tighter < .01f) continue;
            float speed = _track.Speed(first + i) * _speedScale;
            lowest = MathF.Min(lowest, speed * speed * MathF.Max(.3f, 1f - tighter) + brake * i);
        }
        return MathF.Sqrt(lowest);
    }

    /// <summary>A car held at a standstill behind another one never waits for ever: it creeps round it as soon as a side is free, and only later without one: against its bumper no way round is left.
    /// Held there, it loses its cap so that the driver sees it is stuck and backs out.</summary>
    private float Unblock(in Situation now, bool recovering, float cap, float dt)
    {
        int held = now.Blocker;
        // Against the side or the tail of another car: no longer a car to follow, still one that holds this one.
        for (int i = 0; i < _count && held < 0; i++)
            if (_cars[i].Ahead && _cars[i].Beside && MathF.Abs(_cars[i].Lateral) < _cars[i].Width) held = i;
        if (recovering || held < 0 || now.Speed > 4f)
        {
            _blockedSeconds = _creepSeconds = 0f;
            return cap;
        }
        if (now.Speed < 1.5f && cap <= Settings.CrawlMps) _blockedSeconds += dt;
        ref readonly Neighbour o = ref _cars[held];
        // Beside it, the side is already taken.
        bool side = o.Beside || (_bypassId == o.Id && _bypassSide != 0);
        if (o.Speed >= Settings.StoppedMps || _blockedSeconds < (side ? Settings.CrawlAfterSeconds : Settings.CrawlWithoutSideSeconds))
        {
            _creepSeconds = 0f;
            return cap;
        }
        if (now.Speed < 1.5f) _creepSeconds += dt;
        if (_creepSeconds >= Settings.ReleaseAfterSeconds) return float.PositiveInfinity;
        return o.Gap > .5f ? MathF.Max(cap, Settings.CrawlMps) : cap;
    }

    /// <summary>Less than a second from the tail of a much slower car, already clear of it on the side: the pass can only be finished.</summary>
    private bool GoesBy(float speed)
    {
        for (int i = 0; i < _count; i++)
        {
            ref readonly Neighbour o = ref _cars[i];
            if ((o.Ahead || o.Beside) && o.Speed < .5f * speed && o.Gap < speed - o.Speed && MathF.Abs(o.Offset - _applied) > o.Width) return true;
        }
        return false;
    }

    /// <summary>The line takes all the grip under the brakes and in a corner: a car that moves across there runs wide. A move that is not over before the braking point is paid for in speed,
    /// from the straight where it is still free to brake, until the car is back on its path.</summary>
    private float PaceShare(float s, float speed, float offLine)
    {
        float left = MathF.Abs(_shift - _applied);
        bool moving = left > Settings.SettledMeters;
        if (moving && !_laneHeld && (_track.InCorner(s) || _track.BrakeMeters(s) < (left / DriverShiftRateMps + Settings.SettleSeconds) * speed)) _crossing = true;
        if (!_crossing) return 1f;
        _settledSeconds = moving || MathF.Abs(offLine - _applied) > Settings.SettledMeters ? 0f : _settledSeconds + _dt;
        if (_settledSeconds < Settings.SettleSeconds) return Settings.CrossingShare;
        (_crossing, _settledSeconds) = (false, 0f);
        return 1f;
    }

    private float AirShare(float speed)
    {
        float share = 1f, fast = Math.Clamp((speed - 30f) / 40f, 0f, 1f);
        for (int i = 0; i < _count; i++)
        {
            ref readonly Neighbour o = ref _cars[i];
            if (o.Ahead && MathF.Abs(o.Lateral) < Settings.AirWidthMeters)
                share = MathF.Min(share, 1f - Settings.AirLoss * Math.Clamp(1f - o.Gap / Settings.AirRangeMeters, 0f, 1f) * fast);
        }
        return share;
    }
}
