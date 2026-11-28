namespace RacingGame.Physics.Track;

public sealed record RubberSnapshot(int Version, int StationCells, int LateralCells, float HalfWidthMeters, byte[] Rg8)
{
    /// <summary>Quantized debris channel parallel to the existing RG8 rubber/marbles image.</summary>
    public byte[] Debris8 { get; init; } = [];
}

public sealed class TrackRubberState
{
    /// <summary>Optional calibration tap, called with each wheel's unsaturated deposit inputs.</summary>
    public Action<float, float, float, float, float>? DepositObserved { get; set; }
    private RubberSnapshot? _latest;
    private double _lastPublished = double.NegativeInfinity;
    private int _version;
    // Debris stay absent on most stages: skip quantizing that channel (one byte per cell, about
    // 1.3 M cells at Imola) on the physics thread until some has been laid.
    private bool _hasDebris;
    public TrackRubberState(RoadAlignment road, RubberGrid initial, RubberSettings settings)
    { Road = road; Grid = initial.Clone(); Settings = settings; _hasDebris = Grid.Debris.ContainsAnyExcept(0f); }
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
            if (underWheel)
            {
                float debrisSweep = normalLoadN > 500f ? Math.Clamp(Settings.DebrisSweepPerMeter * MathF.Max(0f, distanceRolledM), 0f, 1f) : 0f;
                float debrisRain = wet ? Math.Clamp(.06f * dt, 0f, 1f) : 0f;
                Grid.Debris[index] *= (1f - debrisSweep) * (1f - debrisRain);
            }
        }
    }
    public float GripFactor(SurfaceMaterialId material, float wetness, float station, float offset)
    {
        if (material is not (SurfaceMaterialId.Asphalt or SurfaceMaterialId.Curb)) return 1f;
        Grid.Sample(station, offset, out float rubber, out float marbles, out float debris);
        RubberSurfaceCoefficients c = material == SurfaceMaterialId.Curb ? Settings.Curb : Settings.Asphalt;
        float w = Math.Clamp(wetness, 0f, 1f);
        float grip = 1f + c.DryGain * rubber * (1f - w) - c.WetLoss * rubber * w - c.MarblesLoss * marbles;
        if (debris != 0f) grip -= c.DebrisLoss * debris;
        return Math.Clamp(grip, .5f, 1.2f);
    }

    public void DepositDebris(float station, float offset, float contamination)
    {
        float amount = MathF.Max(0f, contamination) * Settings.DebrisPerContamination;
        if (amount > 0f) _hasDebris = true;
        Grid.Splat(station, offset, 0f, 0f, amount, Settings.DebrisSplatRadiusMeters);
    }

    public void ThrowDebris(float station, float offset, float slidingEnergyJoules)
    {
        if (Settings.DebrisThrowPerJoule <= 0f || MathF.Abs(offset) > Grid.HalfWidthMeters + Settings.DebrisSplatRadiusMeters) return;
        float edge = Math.Clamp(offset, -Grid.HalfWidthMeters, Grid.HalfWidthMeters);
        float amount = MathF.Max(0f, slidingEnergyJoules) * Settings.DebrisThrowPerJoule;
        if (amount > 0f) _hasDebris = true;
        Grid.Splat(station, edge, 0f, 0f, amount, Settings.DebrisSplatRadiusMeters);
    }
    public void PublishIfDue(double simulatedSeconds)
    {
        if (simulatedSeconds - _lastPublished < Settings.PublishIntervalSeconds) return;
        // Spans hoisted out of the loop: about 1.3 M cells at Imola, quantized on the physics thread.
        ReadOnlySpan<float> rubber = Grid.Rubber, marbles = Grid.Marbles, debrisAmounts = Grid.Debris;
        byte[] bytes = new byte[rubber.Length * 2];
        byte[] debris = _hasDebris ? new byte[debrisAmounts.Length] : [];
        for (int i = 0; i < rubber.Length; i++)
        {
            bytes[2 * i] = Quantize(rubber[i]);
            bytes[2 * i + 1] = Quantize(marbles[i]);
        }
        for (int i = 0; i < debris.Length; i++) debris[i] = Quantize(debrisAmounts[i]);
        Volatile.Write(ref _latest, new RubberSnapshot(++_version, Grid.StationCells, Grid.LateralCells, Grid.HalfWidthMeters, bytes) { Debris8 = debris });
        _lastPublished = simulatedSeconds;
    }
    private static byte Quantize(float value) => (byte)MathF.Round(Math.Clamp(value, 0f, 1f) * 255f);
    public void Reset(RubberGrid initial) { Grid = initial.Clone(); _hasDebris = Grid.Debris.ContainsAnyExcept(0f); _lastPublished = double.NegativeInfinity; Volatile.Write(ref _latest, null); }
}
