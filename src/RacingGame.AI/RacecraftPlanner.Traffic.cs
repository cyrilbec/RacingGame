using RacingGame.Session.Race;

namespace RacingGame.AI;

public sealed partial class RacecraftPlanner
{
    /// <summary>A car around, seen from the own one.</summary>
    /// <param name="Node">Its fractional node on the line.</param>
    /// <param name="Distance">Centre to centre along the road, positive ahead.</param>
    /// <param name="Lateral">Its offset from the own car, positive to the left.</param>
    /// <param name="LateralSpeed">Rate of <paramref name="Lateral"/>.</param>
    /// <param name="Offset">Its offset from the line where it is: the shift a driver would need to be there.</param>
    /// <param name="Gap">Bumper to bumper, negative when the lengths overlap.</param>
    /// <param name="Clearance">Lateral distance between centres that keeps the two cars apart.</param>
    /// <param name="Width">Lateral distance between centres at which they touch.</param>
    /// <param name="Beside">Alongside: overlap in length, with the margins of the tactics.</param>
    private readonly record struct Neighbour(int Id, float Node, float Distance, float Lateral, float LateralSpeed, float Offset, float Gap, float Speed,
        float Clearance, float Width, bool Ahead, bool Beside, bool OnLeft);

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
        bool onLeft = MathF.Abs(lateral) < .05f ? id < selfId : lateral > 0f;
        _cars[_count++] = new(id, node, distance, lateral, o.SpeedLateralMps - me.SpeedLateralMps, offset, gap, MathF.Max(o.SpeedAlongMps, 0f),
            clearance, width, ahead, beside, onLeft);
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

    /// <summary>Following cap of the tactics (<c>contrat-planificateur.md</c>, § 2.4) over every car ahead still in the path, now or once the shift is applied.
    /// Under a yellow flag the gap is doubled and a car on another path is not passed either, unless it is an obstacle.</summary>
    private float FollowCap(in Situation now, float shift)
    {
        float cap = float.PositiveInfinity, brake = Tactics.Settings.BrakeShare * now.Deceleration, factor = _yellow ? Settings.CautionGapFactor : 1f;
        for (int i = 0; i < _count; i++)
        {
            ref readonly Neighbour o = ref _cars[i];
            if (!o.Ahead) continue;
            bool held = _yellow && !IsObstacle(in o, now.Speed);
            bool overlaps = o.Beside ? MathF.Abs(o.Lateral) < o.Width
                : MathF.Abs(o.Lateral) < o.Clearance || MathF.Abs(o.Offset - shift) < o.Clearance - .25f;
            if (!held && !overlaps) continue;
            float limit;
            if (o.Gap <= 0f) limit = MathF.Max(o.Speed - (overlaps ? 2f : .5f), Settings.CrawlMps);
            else
            {
                float free = o.Gap - factor * (Tactics.Settings.StandstillGapMeters + Tactics.HeadwaySeconds * o.Speed);
                limit = free >= 0f ? MathF.Sqrt(o.Speed * o.Speed + 2f * brake * free) : MathF.Max(0f, o.Speed + .5f * free);
            }
            cap = MathF.Min(cap, limit);
        }
        return cap;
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

    /// <summary>A car held at a standstill behind another one never waits for ever: it creeps round it, then loses its cap so that the driver sees it is stuck and backs out.</summary>
    private float Unblock(in Situation now, bool recovering, float cap, float dt)
    {
        int held = now.Blocker;
        // Against the side or the tail of another car: no longer a car to follow, still one that holds this one.
        for (int i = 0; i < _count && held < 0; i++)
            if (_cars[i].Ahead && _cars[i].Beside && MathF.Abs(_cars[i].Lateral) < _cars[i].Width) held = i;
        if (recovering || held < 0 || now.Speed > 4f)
        {
            _blockedSeconds = 0f;
            return cap;
        }
        if (now.Speed < 1.5f && cap <= Settings.CrawlMps) _blockedSeconds += dt;
        ref readonly Neighbour o = ref _cars[held];
        if (o.Speed >= Settings.StoppedMps || _blockedSeconds < Settings.CrawlAfterSeconds) return cap;
        if (_blockedSeconds >= Settings.ReleaseAfterSeconds) return float.PositiveInfinity;
        return o.Gap > .5f ? MathF.Max(cap, Settings.CrawlMps) : cap;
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
