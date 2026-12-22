using RacingGame.Physics.Track;
using RacingGame.Session.Race;

namespace RacingGame.AI;

/// <summary>What the driver is doing with the cars around it.</summary>
public enum RacecraftMode : byte { Free, Follow, Attack, Defend, Alongside, Yield, Caution, Rejoin }

/// <summary>State of the car at a decision: position on the line, own speed, speed the line allows there, deceleration available.</summary>
public readonly record struct RacecraftSelf(float FractionalNode, float SpeedMps, float LineSpeedMps, float DecelerationMps2, float OffLineMeters, bool Recovering);

/// <summary>Decision of the race driver: shift of the line (positive to the left), cap on the speed (+∞: none), share of the grip left by the air of the car ahead (one: clean air).</summary>
public readonly record struct RacecraftPlan(float LateralShiftMeters, float SpeedCapMps, float AirGripShare, RacecraftMode Mode, int TargetId)
{
    public static RacecraftPlan Neutral => new(0f, float.PositiveInfinity, 1f, RacecraftMode.Free, -1);
}

/// <summary>Races the cars around: overtakes, defends, stays side by side, obeys the flags and comes back safely (<c>contrat-course.md</c>, plan 144). It holds the state of one driver.</summary>
public sealed class RacecraftPlanner
{
    /// <param name="lineSpeeds">Speed of the line at every node of its corridor, at the level of the driver, in m/s.</param>
    public RacecraftPlanner(RoadAlignment road, RacingLine line, IReadOnlyList<float> lineSpeeds, float aggression, TacticalPlanner tactics) => Tactics = tactics;
    public TacticalPlanner Tactics { get; }
    public RacecraftMode Mode => throw new NotImplementedException();
    public void Reset() => throw new NotImplementedException();
    public RacecraftPlan Decide(RaceView view, int selfId, in RacecraftSelf self, float dt) => throw new NotImplementedException();
}
