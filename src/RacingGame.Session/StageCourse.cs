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
}
