namespace RacingGame.Physics.Track;

public sealed record RubberSnapshot(int Version, int StationCells, int LateralCells, float HalfWidthMeters, byte[] Rg8);

public sealed class TrackRubberState
{
    private RubberSnapshot? _latest;
    private double _lastPublished = double.NegativeInfinity;
    private int _version;
    public TrackRubberState(RoadAlignment road, RubberGrid initial, RubberSettings settings)
    { Road = road; Grid = initial.Clone(); Settings = settings; }
    public RubberGrid Grid { get; private set; }
    public RubberSettings Settings { get; }
    public RoadAlignment Road { get; }
    public RubberSnapshot? Latest => Volatile.Read(ref _latest);
    public float GripFactor(SurfaceMaterialId material, float wetness, float station, float offset)
    {
        if (material is not (SurfaceMaterialId.Asphalt or SurfaceMaterialId.Curb)) return 1f;
        Grid.Sample(station, offset, out float rubber, out float marbles);
        RubberSurfaceCoefficients c = material == SurfaceMaterialId.Curb ? Settings.Curb : Settings.Asphalt;
        float w = Math.Clamp(wetness, 0f, 1f);
        return Math.Clamp(1f + c.DryGain * rubber * (1f - w) - c.WetLoss * rubber * w - c.MarblesLoss * marbles, .5f, 1.2f);
    }
    public void PublishIfDue(double simulatedSeconds)
    {
        if (simulatedSeconds - _lastPublished < Settings.PublishIntervalSeconds) return;
        byte[] bytes = new byte[Grid.Rubber.Length * 2];
        for (int i = 0; i < Grid.Rubber.Length; i++)
        { bytes[2 * i] = (byte)MathF.Round(Math.Clamp(Grid.Rubber[i], 0, 1) * 255); bytes[2 * i + 1] = (byte)MathF.Round(Math.Clamp(Grid.Marbles[i], 0, 1) * 255); }
        Volatile.Write(ref _latest, new RubberSnapshot(++_version, Grid.StationCells, Grid.LateralCells, Grid.HalfWidthMeters, bytes));
        _lastPublished = simulatedSeconds;
    }
    public void Reset(RubberGrid initial) { Grid = initial.Clone(); _lastPublished = double.NegativeInfinity; Volatile.Write(ref _latest, null); }
}
