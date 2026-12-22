using RacingGame.Race.Protocol;

namespace RacingGame.Session.Race;

/// <summary>A car seen by the drivers, in the frame of the road: station along it, lateral offset positive to the left (<c>contrat-vue.md</c>, plan 142).</summary>
public readonly record struct RaceViewCar(
    bool Present, bool IsHuman, float StationMeters, float LateralMeters,
    float SpeedAlongMps, float SpeedLateralMps, float HalfLengthMeters, float HalfWidthMeters,
    float AgeSeconds, float SigmaMeters);

/// <summary>What the race director knows of a car: flags shown to it, distance covered since the start, position (one is the leader; zero: unknown), <c>contrat-course.md</c>, plan 144.</summary>
public readonly record struct RaceViewRace(RaceFlags Flags, double ProgressMeters, int Position, bool Finished);

/// <summary>The cars around, written by the server thread before the step and read by every driver during it.</summary>
public sealed class RaceView
{
    public const int Capacity = ParticipantId.MaxParticipants;
    public RaceView(float lengthMeters, bool isLoop) => (LengthMeters, IsLoop) = (lengthMeters, isLoop);
    public float LengthMeters { get; }
    public bool IsLoop { get; }
    /// <summary>Cars present after <see cref="Seal"/>.</summary>
    public int Count => throw new NotImplementedException();
    /// <summary>Server step of the last build, -1 before the first.</summary>
    public long BuiltAtStep { get; set; } = -1;
    /// <summary>Phase of the race at the last build.</summary>
    public RacePhase Phase { get; set; }
    public ref readonly RaceViewCar Car(int id) => throw new NotImplementedException();
    /// <summary>Race data of a car; the default value when nobody set it.</summary>
    public ref readonly RaceViewRace Race(int id) => throw new NotImplementedException();
    public void Clear() => throw new NotImplementedException();
    public void Set(int id, in RaceViewCar car) => throw new NotImplementedException();
    public void SetRace(int id, in RaceViewRace race) => throw new NotImplementedException();
    public void Seal() => throw new NotImplementedException();
    public int RankOf(int id) => throw new NotImplementedException();
    public int IdAtRank(int rank) => throw new NotImplementedException();
    public float GapAhead(int fromId, int toId) => throw new NotImplementedException();
}
