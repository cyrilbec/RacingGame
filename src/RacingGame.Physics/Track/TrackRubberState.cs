namespace RacingGame.Physics.Track;

public sealed record RubberSnapshot(int Version, int StationCells, int LateralCells, float HalfWidthMeters, byte[] Rg8);

public sealed class TrackRubberState
{
    /// <summary>Optional calibration tap, called with each wheel's unsaturated deposit inputs.</summary>
    public Action<float, float, float, float, float>? DepositObserved { get; set; }
    private RubberSnapshot? _latest;
    private double _lastPublished = double.NegativeInfinity;
    private int _version;
    public TrackRubberState(RoadAlignment road, RubberGrid initial, RubberSettings settings)
    { Road = road; Grid = initial.Clone(); Settings = settings; }
    public RubberGrid Grid { get; private set; }
    public RubberSettings Settings { get; }
    public RoadAlignment Road { get; }
    public RubberSnapshot? Latest => Volatile.Read(ref _latest);
    public void DepositFromWheel(float station, float offset, float lateralSlipSign, float slidingPowerW,
        float normalLoadN, float distanceRolledM, float dt, float contactWidthMeters = .3f, bool wet = false)
    {
        if (!Grid.Layout.TryLocate(station, offset, out int row, out _, out _, out _) || dt <= 0f) return;
        DepositObserved?.Invoke(station, offset, slidingPowerW, lateralSlipSign, dt);
        float rubber = MathF.Max(0f, slidingPowerW) * Settings.DepositPerJoule * dt;
        float marbles = MathF.Max(0f, slidingPowerW - Settings.MarblesThresholdWatts) * Settings.MarblesPerJoule * dt;
        float sweep = normalLoadN > 500f ? Math.Clamp(Settings.MarblesSweepPerMeter * MathF.Max(0f, distanceRolledM), 0f, 1f) : 0f;
        float rain = wet ? Math.Clamp(.02f * dt, 0f, 1f) : 0f;
        float thrown = offset + MathF.Sign(lateralSlipSign) * Settings.MarblesThrowMeters;
        float spacing = 2f * Grid.HalfWidthMeters / Math.Max(1, Grid.LateralCells - 1);
        for (int lateral = 0; lateral < Grid.LateralCells; lateral++)
        {
            float position = -Grid.HalfWidthMeters + lateral * spacing;
            bool underWheel = MathF.Abs(position - offset) <= MathF.Max(contactWidthMeters * .5f, spacing * .5f);
            bool underThrow = thrown >= -Grid.HalfWidthMeters && thrown <= Grid.HalfWidthMeters && MathF.Abs(position - thrown) <= .4f;
            if (!underWheel && !underThrow) continue;
            int index = row * Grid.LateralCells + lateral;
            if (underWheel && rubber != 0f) Grid.Rubber[index] = Math.Clamp(Grid.Rubber[index] + rubber, 0f, 1f);
            float value = Grid.Marbles[index];
            if (underWheel && sweep != 0f) value *= 1f - sweep;
            if (underThrow && marbles != 0f) value += marbles;
            if (rain != 0f) value *= 1f - rain;
            Grid.Marbles[index] = Math.Clamp(value, 0f, 1f);
        }
    }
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
