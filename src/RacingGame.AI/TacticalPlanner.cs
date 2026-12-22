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
    public TacticalPlanner(float aggression, TacticalSettings? settings = null) => Settings = settings ?? new TacticalSettings();
    public TacticalPlanner(RoadAlignment road, RacingLine line, float aggression, TacticalSettings? settings = null) : this(aggression, settings) { }
    public TacticalSettings Settings { get; }
    public float HeadwaySeconds => throw new NotImplementedException();
    /// <summary>Reads the tables of the line from the node of the car to the preview distance.</summary>
    public TacticalSelf SelfAt(RaceView view, int selfId, float fractionalNode, float previewMeters, float decelerationMps2) => throw new NotImplementedException();
    public TacticalPlan Decide(RaceView view, int selfId, in TacticalSelf self) => throw new NotImplementedException();
    public TacticalPlan Decide(RaceView view, int selfId, float fractionalNode, float previewMeters, float decelerationMps2) => throw new NotImplementedException();
}
