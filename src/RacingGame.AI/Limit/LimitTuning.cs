namespace RacingGame.AI.Limit;

/// <summary>What a driver learnt of one course with one car, node by node of the corridor: its line, and how far the cornering and braking limits of
/// the envelope hold there (bumps, crests, camber and load transfer make each corner differ from the flat bench).</summary>
public sealed record LimitTuning
{
    /// <summary>Offset from the road axis, in metres, positive to the right.</summary>
    public required float[] OffsetsMeters { get; init; }
    /// <summary>Factor on the cornering speed.</summary>
    public required float[] SpeedScale { get; init; }
    /// <summary>Factor on the share of the braking limit.</summary>
    public required float[] BrakeScale { get; init; }

    /// <summary>A line driven on the envelope alone.</summary>
    public static LimitTuning Of(IReadOnlyList<float> offsets)
    {
        float[] ones = new float[offsets.Count];
        Array.Fill(ones, 1f);
        return new LimitTuning { OffsetsMeters = [.. offsets], SpeedScale = ones, BrakeScale = (float[])ones.Clone() };
    }

    /// <summary>Values of the nodes read at the stations of a path.</summary>
    public static float[] AtStations(LimitPath path, float[] nodes)
    {
        float[] values = new float[path.Count];
        for (int i = 0; i < values.Length; i++)
        {
            int n = (int)path.NodeAt[i];
            values[i] = float.Lerp(nodes[path.Corridor.Index(n)], nodes[path.Corridor.Index(n + 1)], path.NodeAt[i] - n);
        }
        return values;
    }

    public LimitControl CreateControl(in RacingGame.Physics.Contracts.VehicleSpecs specs, DrivableCorridor corridor, LimitEnvelope envelope, LimitUse use, LimitGains? gains = null)
    {
        LimitPath path = new(new RacingLine(corridor, OffsetsMeters));
        return new LimitControl(in specs, path, envelope, use, AtStations(path, SpeedScale), gains, AtStations(path, BrakeScale));
    }
}
