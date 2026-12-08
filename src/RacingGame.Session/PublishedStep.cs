using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

/// <summary>One authoritative state and stage result from a single attempt and tick.</summary>
public readonly record struct PublishedStep(
    long Attempt, long Tick, double SimulationTimeSeconds, VehicleFrame Vehicle, StageStatus Stage)
{
    public PhysicsTelemetry? Telemetry { get; init; }
    /// <summary>Opponent cars at this step, indices below <see cref="OpponentCount"/>; the others are zero.</summary>
    public OpponentStates Opponents { get; init; }
    public byte OpponentCount { get; init; }
    /// <summary>Continuous chassis scrape at the last step (inactive without a wall or ground drag).</summary>
    public ChassisScrapeState Scrape { get; init; }
    public float Throttle01 { get; init; }
    /// <summary>Steering-wheel angle applied to the solver at this step, in radians (positive to the left).</summary>
    public float SteeringWheelAngleRad { get; init; }

    /// <summary>Same value in every field. The built-in equality is invalid on the inline arrays of the vehicle frame and of the
    /// opponents, so the generated equality delegates here.</summary>
    public readonly bool SameAs(in PublishedStep other) =>
        Attempt == other.Attempt && Tick == other.Tick && SimulationTimeSeconds == other.SimulationTimeSeconds &&
        Vehicle.SameAs(other.Vehicle) && Stage == other.Stage && Equals(Telemetry, other.Telemetry) &&
        Opponents.SameAs(other.Opponents) && OpponentCount == other.OpponentCount &&
        Throttle01 == other.Throttle01 && SteeringWheelAngleRad == other.SteeringWheelAngleRad && Scrape == other.Scrape;

    public readonly bool Equals(PublishedStep other) => SameAs(in other);
    public override readonly int GetHashCode() => HashCode.Combine(Attempt, Tick, SimulationTimeSeconds, Stage);
}
