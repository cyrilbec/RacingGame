using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace RacingGame.Session;

[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, Pack = 4)]
public struct TracksideMotion
{
    public uint BindingIndex;
    public Vector3 PositionMeters;
    public Quaternion Orientation;
    public float CompressionMeters;
    public byte Family;
    public byte Flags;
}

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
    /// <summary>Statut de la course (classement reçu, marques des événements du joueur) ; inactif en partie libre.</summary>
    public RacingGame.Session.Race.RaceStatus Race { get; init; }
    public float Throttle01 { get; init; }
    /// <summary>Brake and clutch pedals applied at this step, from 0 to 1 (telemetry output; the solver reads its own inputs).</summary>
    public float Brake01 { get; init; }
    public float Clutch01 { get; init; }
    /// <summary>Steering-wheel angle applied to the solver at this step, in radians (positive to the left).</summary>
    public float SteeringWheelAngleRad { get; init; }
    /// <summary>Trackside states captured on the simulation thread and published atomically with this step, ordered by binding index.
    /// Aucune borne fixe : le tampon est dimensionné une fois au nombre réel de corps (barrières, mobiles et morceaux). Le tampon est partagé :
    /// celui d'une session reste valable jusqu'au pas suivant, celui d'une lecture de <c>RealtimePhysicsLoop</c> jusqu'à la lecture suivante.</summary>
    public ReadOnlySpan<TracksideMotion> TracksideObjects => TracksideBuffer is null ? default : TracksideBuffer.AsSpan(0, TracksideObjectCount);
    internal TracksideMotion[]? TracksideBuffer { get; init; }
    public int TracksideObjectCount { get; init; }

    /// <summary>Same value in every field. The built-in equality is invalid on the inline arrays of the vehicle frame and of the
    /// opponents, so the generated equality delegates here.</summary>
    public readonly bool SameAs(in PublishedStep other) =>
        Attempt == other.Attempt && Tick == other.Tick && SimulationTimeSeconds == other.SimulationTimeSeconds &&
        Vehicle.SameAs(other.Vehicle) && Stage == other.Stage && Equals(Telemetry, other.Telemetry) &&
        Opponents.SameAs(other.Opponents) && OpponentCount == other.OpponentCount &&
        Race.SameAs(other.Race) && Throttle01 == other.Throttle01 && Brake01 == other.Brake01 && Clutch01 == other.Clutch01 && SteeringWheelAngleRad == other.SteeringWheelAngleRad && Scrape == other.Scrape &&
        TracksideObjectCount == other.TracksideObjectCount && SameTrackside(in other);

    private readonly bool SameTrackside(in PublishedStep other)
    {
        ReadOnlySpan<TracksideMotion> mine = TracksideObjects, theirs = other.TracksideObjects;
        for (int i = 0; i < mine.Length; i++)
        {
            TracksideMotion a = mine[i], b = theirs[i];
            if (a.BindingIndex != b.BindingIndex || a.PositionMeters != b.PositionMeters || a.Orientation != b.Orientation ||
                a.CompressionMeters != b.CompressionMeters || a.Family != b.Family || a.Flags != b.Flags) return false;
        }
        return true;
    }

    public readonly bool Equals(PublishedStep other) => SameAs(in other);
    public override readonly int GetHashCode() => HashCode.Combine(Attempt, Tick, SimulationTimeSeconds, Stage);
}
