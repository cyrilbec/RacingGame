using RacingGame.Physics.Track;
using RacingGame.Session.Race;

namespace RacingGame.AI;

/// <summary>Constants of <see cref="TacticalPlanner"/> (<c>contrat-planificateur.md</c>, § 1, plan 142).</summary>
public sealed record TacticalSettings
{
    public float HorizonSeconds { get; init; } = 3f;
    public float MinHorizonMeters { get; init; } = 40f;
    public float MaxHorizonMeters { get; init; } = 120f;
    /// <summary>Cars looked at on each side in the ring.</summary>
    public int Neighbours { get; init; } = 6;
    public float StandstillGapMeters { get; init; } = 3f;
    public float HeadwayAtZeroAggression { get; init; } = .45f;
    public float HeadwayAtFullAggression { get; init; } = .25f;
    /// <summary>Share of the largest deceleration taken to follow a slower car.</summary>
    public float BrakeShare { get; init; } = .5f;
    public float SideMarginMeters { get; init; } = .4f;
    public float AlongsideMeters { get; init; } = 2f;
    public float AlongsideHysteresisMeters { get; init; } = .3f;
    public float EdgeMarginMeters { get; init; } = .5f;
    public float MaxShiftMeters { get; init; } = 3f;
    /// <summary>A car is slow under this share of the own speed.</summary>
    public float SlowRatio { get; init; } = .6f;
}

/// <summary>Where the line is ahead of the car and how far it may move: offsets in the frame of the road, positive to the left.</summary>
public readonly record struct TacticalSelf(float LineLateralMeters, float LeftLimitMeters, float RightLimitMeters, float DecelerationMps2);

/// <summary>Shift of the line (positive to the left) and cap on the speed; +∞: no cap.</summary>
public readonly record struct TacticalPlan(float LateralShiftMeters, float SpeedCapMps)
{
    public static TacticalPlan Neutral => new(0f, float.PositiveInfinity);
}

/// <summary>Follows and avoids the cars around: no state, no allocation (<c>contrat-planificateur.md</c>, plan 142).</summary>
public sealed class TacticalPlanner
{
    private readonly float _aggression;
    private readonly DrivableCorridor? _corridor;
    private readonly float[] _lineLateral = [];
    private readonly float[] _leftEdge = [];
    private readonly float[] _rightEdge = [];

    public TacticalPlanner(float aggression, TacticalSettings? settings = null)
    {
        _aggression = aggression;
        Settings = settings ?? new TacticalSettings();
    }

    public TacticalPlanner(RoadAlignment road, RacingLine line, float aggression, TacticalSettings? settings = null) : this(aggression, settings)
    {
        DrivableCorridor corridor = line.Corridor;
        _corridor = corridor;
        int count = corridor.Count;
        _lineLateral = new float[count];
        _leftEdge = new float[count];
        _rightEdge = new float[count];
        for (int i = 0; i < count; i++)
        {
            _lineLateral[i] = road.Project(line.Points[i]).Offset;
            float a = road.Project(corridor.Point(i, corridor.LowerOffset(i))).Offset;
            float b = road.Project(corridor.Point(i, corridor.UpperOffset(i))).Offset;
            _leftEdge[i] = MathF.Max(a, b);
            _rightEdge[i] = MathF.Min(a, b);
        }
    }

    public TacticalSettings Settings { get; }

    public float HeadwaySeconds =>
        float.Lerp(Settings.HeadwayAtZeroAggression, Settings.HeadwayAtFullAggression, Math.Clamp(_aggression, 0f, 1f));

    /// <summary>Reads the tables of the line from the node of the car to the preview distance.</summary>
    public TacticalSelf SelfAt(RaceView view, int selfId, float fractionalNode, float previewMeters, float decelerationMps2)
    {
        DrivableCorridor corridor = _corridor ?? throw new InvalidOperationException("The planner was built without the tables of the line.");
        int count = corridor.Count;
        float end = fractionalNode + MathF.Max(previewMeters, 0f) / corridor.SpacingMeters;
        int first = (int)MathF.Floor(fractionalNode);
        int last = (int)MathF.Ceiling(end);
        if (!corridor.IsLoop)
        {
            first = Math.Clamp(first, 0, count - 1);
            last = Math.Clamp(last, first, count - 1);
        }
        else if (last - first >= count) last = first + count - 1;

        float left = float.PositiveInfinity, right = float.NegativeInfinity;
        for (int i = first; i <= last; i++)
        {
            int n = corridor.Index(i);
            if (_leftEdge[n] < left) left = _leftEdge[n];
            if (_rightEdge[n] > right) right = _rightEdge[n];
        }

        int endLow = (int)MathF.Floor(end);
        float frac = end - endLow;
        float lineLateral = float.Lerp(_lineLateral[corridor.Index(endLow)], _lineLateral[corridor.Index(endLow + 1)], frac);

        float halfWidth = view.Car(selfId).HalfWidthMeters;
        float margin = halfWidth + Settings.EdgeMarginMeters;
        return new TacticalSelf(lineLateral, left - margin, right + margin, decelerationMps2);
    }

    public TacticalPlan Decide(RaceView view, int selfId, float fractionalNode, float previewMeters, float decelerationMps2) =>
        Decide(view, selfId, SelfAt(view, selfId, fractionalNode, previewMeters, decelerationMps2));

    public TacticalPlan Decide(RaceView view, int selfId, in TacticalSelf self)
    {
        ref readonly RaceViewCar me = ref view.Car(selfId);
        if (!me.Present) return TacticalPlan.Neutral;
        int count = view.Count;
        int rank = view.RankOf(selfId);
        if (rank < 0 || count < 2) return TacticalPlan.Neutral;

        TacticalSettings s = Settings;
        float v = MathF.Max(me.SpeedAlongMps, 0f);
        float horizon = Math.Clamp(s.HorizonSeconds * v, s.MinHorizonMeters, s.MaxHorizonMeters);
        int reach = Math.Min(s.Neighbours, count - 1);

        Scan scan = new() { BlockerId = -1, BlockerGap = float.PositiveInfinity, LeftTarget = float.PositiveInfinity, RightTarget = float.NegativeInfinity };
        for (int k = 1; k <= reach; k++)
        {
            int index = rank + k;
            if (!view.IsLoop && index >= count) break;
            int id = view.IdAtRank(index % count);
            if (id == selfId) continue;
            ref readonly RaceViewCar o = ref view.Car(id);
            if (!o.Present) continue;
            float ds = view.GapAhead(selfId, id);
            if (ds < 0f || ds > horizon) break;
            Consider(ref scan, in me, in o, id, ds, horizon);
        }
        for (int k = 1; k <= reach; k++)
        {
            int index = rank - k;
            if (!view.IsLoop && index < 0) break;
            int id = view.IdAtRank(((index % count) + count) % count);
            if (id == selfId) continue;
            ref readonly RaceViewCar o = ref view.Car(id);
            if (!o.Present) continue;
            float ds = view.GapAhead(selfId, id);
            if (-ds > me.HalfLengthMeters + o.HalfLengthMeters + s.AlongsideMeters) break;
            Consider(ref scan, in me, in o, id, ds, horizon);
        }

        float shift = 0f;
        bool shifted = false;
        if (scan.HasLeft && scan.HasRight) shifted = true;
        else if (scan.HasLeft || scan.HasRight)
        {
            float target = scan.HasLeft ? scan.LeftTarget : scan.RightTarget;
            target = MathF.Max(self.RightLimitMeters, MathF.Min(self.LeftLimitMeters, target));
            target = Math.Clamp(target, self.LineLateralMeters - s.MaxShiftMeters, self.LineLateralMeters + s.MaxShiftMeters);
            shift = target - self.LineLateralMeters;
            shifted = true;
        }

        float cap = float.PositiveInfinity;
        if (scan.BlockerId >= 0)
        {
            ref readonly RaceViewCar blocker = ref view.Car(scan.BlockerId);
            float vj = MathF.Max(blocker.SpeedAlongMps, 0f);
            float gEff = scan.BlockerGap - (s.StandstillGapMeters + HeadwaySeconds * vj);
            float follow = gEff >= 0f
                ? MathF.Sqrt(vj * vj + 2f * s.BrakeShare * self.DecelerationMps2 * gEff)
                : MathF.Max(0f, vj + .5f * gEff);
            float clearance = Clearance(in me, in blocker);
            if (vj < s.SlowRatio * v)
            {
                if (!shifted) shift = FreeSide(view, selfId, in me, in blocker, scan.BlockerId, in self, horizon, rank, count, reach);
                if (MathF.Abs(me.LateralMeters - blocker.LateralMeters) < clearance) cap = follow;
            }
            else cap = follow;
        }
        return new TacticalPlan(shift, cap);
    }

    private float Clearance(in RaceViewCar me, in RaceViewCar o) =>
        me.HalfWidthMeters + o.HalfWidthMeters + Settings.SideMarginMeters + o.SigmaMeters;

    private void Consider(ref Scan scan, in RaceViewCar me, in RaceViewCar o, int id, float ds, float horizon)
    {
        TacticalSettings s = Settings;
        float c = Clearance(in me, in o);
        float dl = o.LateralMeters - me.LateralMeters;
        float alongside = me.HalfLengthMeters + o.HalfLengthMeters + s.AlongsideMeters;
        if (MathF.Abs(dl) >= c + s.AlongsideHysteresisMeters) return;
        if (MathF.Abs(ds) < alongside)
        {
            if (dl >= 0f)
            {
                scan.HasLeft = true;
                scan.LeftTarget = MathF.Min(scan.LeftTarget, o.LateralMeters - c);
            }
            else
            {
                scan.HasRight = true;
                scan.RightTarget = MathF.Max(scan.RightTarget, o.LateralMeters + c);
            }
        }
        else if (ds > 0f && ds <= horizon)
        {
            float g = ds - me.HalfLengthMeters - o.HalfLengthMeters;
            if (g < scan.BlockerGap)
            {
                scan.BlockerGap = g;
                scan.BlockerId = id;
            }
        }
    }

    /// <summary>Point 5 of the algorithm: shift towards the nearer practicable side of a slow car, 0 when none.</summary>
    private float FreeSide(RaceView view, int selfId, in RaceViewCar me, in RaceViewCar blocker, int blockerId, in TacticalSelf self, float horizon, int rank, int count, int reach)
    {
        float c = Clearance(in me, in blocker);
        float dsBlocker = view.GapAhead(selfId, blockerId);
        float leftTarget = blocker.LateralMeters + c;
        float rightTarget = blocker.LateralMeters - c;
        bool leftOk = Practicable(view, selfId, in me, blockerId, leftTarget, in self, dsBlocker, horizon, rank, count, reach);
        bool rightOk = Practicable(view, selfId, in me, blockerId, rightTarget, in self, dsBlocker, horizon, rank, count, reach);
        if (!leftOk && !rightOk) return 0f;
        float chosen;
        if (leftOk && rightOk)
            chosen = MathF.Abs(leftTarget - self.LineLateralMeters) <= MathF.Abs(rightTarget - self.LineLateralMeters) ? leftTarget : rightTarget;
        else chosen = leftOk ? leftTarget : rightTarget;
        return chosen - self.LineLateralMeters;
    }

    private bool Practicable(RaceView view, int selfId, in RaceViewCar me, int blockerId, float target, in TacticalSelf self, float dsBlocker, float horizon, int rank, int count, int reach)
    {
        if (target < self.RightLimitMeters || target > self.LeftLimitMeters) return false;
        if (MathF.Abs(target - self.LineLateralMeters) > Settings.MaxShiftMeters) return false;
        for (int k = 1; k <= reach; k++)
        {
            int index = rank + k;
            if (!view.IsLoop && index >= count) break;
            int id = view.IdAtRank(index % count);
            if (id == selfId) continue;
            ref readonly RaceViewCar m = ref view.Car(id);
            if (!m.Present) continue;
            float ds = view.GapAhead(selfId, id);
            if (ds < 0f || ds > horizon) break;
            if (id == blockerId || ds > dsBlocker + 10f) continue;
            if (MathF.Abs(m.LateralMeters - target) < Clearance(in me, in m)) return false;
        }
        return true;
    }

    private struct Scan
    {
        public bool HasLeft, HasRight;
        public float LeftTarget, RightTarget;
        public int BlockerId;
        public float BlockerGap;
    }
}
