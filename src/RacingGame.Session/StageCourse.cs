using RacingGame.Physics.Track;

namespace RacingGame.Session;

public sealed class StageCourse
{
    private readonly float[] _checkpoints;
    public RoadAlignment Road { get; }
    public float SpawnStation { get; }
    public float StartStation { get; }
    public float FinishStation { get; }
    public float GateHalfWidth { get; }
    public float GateHalfHeight { get; }
    public ReadOnlySpan<float> CheckpointStations => _checkpoints;

    internal StageCourse(RoadAlignment road, float spawnStation, float startStation, float finishStation,
        float[] checkpoints, float gateHalfWidth, float gateHalfHeight)
    {
        Road = road;
        SpawnStation = spawnStation;
        StartStation = startStation;
        FinishStation = finishStation;
        GateHalfWidth = gateHalfWidth;
        GateHalfHeight = gateHalfHeight;
        _checkpoints = checkpoints;
    }

    /// <summary>
    /// Length of a lap: the gap between the start and the finish stations when their frames coincide (a road that runs on past its own start, as every imported
    /// circuit does: the same place then has two stations, one lap apart), else the length of the road if it closes; false when the course is not a circuit.
    /// Any gap between two stations of a circuit is taken modulo this length, never modulo the length of the road.
    /// </summary>
    public bool TryGetLapLength(out double length)
    {
        length = FinishStation - StartStation;
        if (length > 0)
        {
            RoadFrame a = Road.At(StartStation), b = Road.At(FinishStation);
            if (System.Numerics.Vector3.Distance(a.Center, b.Center) < 1f && System.Numerics.Vector2.Dot(a.Forward, b.Forward) > .999f) return true;
        }
        length = Road.Length;
        return Road.IsLoop;
    }
}
