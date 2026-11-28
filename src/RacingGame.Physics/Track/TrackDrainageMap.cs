using System.IO.Compression;
using System.Numerics;
using System.Security.Cryptography;

namespace RacingGame.Physics.Track;

/// <summary>
/// Static drainage of a stage in road coordinates: depth of each puddle basin (filled surface minus terrain),
/// slope of the filled surface along and across the road, and the surface material under each cell.
/// Cells sit on the nodes of a <see cref="RoadGridLayout"/> (station along the axis, offset positive to the left).
/// </summary>
public sealed class TrackDrainageMap
{
    public const float StationCellMeters = .5f, LateralCellMeters = .25f;
    public const float MaxCapacityMeters = .05f;
    /// <summary>Slopes are stored in [-1, 1] at 1/32767.</summary>
    public const float MaxSlope = 1f;
    /// <summary>Rise per cell given to flooded flats so that they drain towards their outlet.</summary>
    public const float FloodEpsilonMeters = 1e-5f;

    private readonly float[] _capacity, _slopeStation, _slopeLateral;
    private readonly byte[] _material;

    public RoadGridLayout Layout { get; }
    public ReadOnlySpan<float> CapacityMeters => _capacity;
    public ReadOnlySpan<float> SlopeStation => _slopeStation;
    public ReadOnlySpan<float> SlopeLateral => _slopeLateral;
    public ReadOnlySpan<byte> Material => _material;

    private TrackDrainageMap(RoadGridLayout layout, float[] capacity, float[] slopeStation, float[] slopeLateral, byte[] material)
    {
        Layout = layout; _capacity = capacity; _slopeStation = slopeStation; _slopeLateral = slopeLateral; _material = material;
        // Quantized once so that a map equals its own file contents.
        for (int i = 0; i < capacity.Length; i++)
        {
            _capacity[i] = DecodeCapacity(EncodeCapacity(capacity[i]));
            _slopeStation[i] = DecodeSlope(EncodeSlope(slopeStation[i]));
            _slopeLateral[i] = DecodeSlope(EncodeSlope(slopeLateral[i]));
        }
    }

    public static RoadGridLayout CreateLayout(float lengthMeters, float halfWidthMeters)
        => new(lengthMeters, halfWidthMeters, StationCellMeters, LateralCellMeters);

    /// <summary>Fallback without puddles: the surface falls away from the axis at <paramref name="crossSlope"/>.</summary>
    public static TrackDrainageMap Uniform(RoadGridLayout layout, float crossSlope = .02f)
    {
        if (!float.IsFinite(crossSlope) || MathF.Abs(crossSlope) > MaxSlope) throw new ArgumentOutOfRangeException(nameof(crossSlope));
        int count = checked(layout.StationCells * layout.LateralCells);
        float[] lateral = new float[count];
        float step = LateralStep(layout);
        for (int l = 0; l < layout.LateralCells; l++)
        {
            float slope = -MathF.Sign(-layout.HalfWidthMeters + l * step) * crossSlope;
            for (int s = 0; s < layout.StationCells; s++) lateral[s * layout.LateralCells + l] = slope;
        }
        return new(layout, new float[count], new float[count], lateral, new byte[count]);
    }

    /// <summary>
    /// Samples <paramref name="track"/> at every cell, fills the basins (priority flood, outlets at the lateral edges,
    /// at unsampled cells and, off a loop, at both ends) and derives the slopes of the filled surface.
    /// </summary>
    public static TrackDrainageMap Build(RoadAlignment road, ITrackQuery track, float halfWidthMeters)
    {
        RoadGridLayout layout = CreateLayout(road.Length, halfWidthMeters);
        int stations = layout.StationCells, laterals = layout.LateralCells, count = checked(stations * laterals);
        float stationStep = layout.LengthMeters / stations, lateralStep = LateralStep(layout);
        float[] height = new float[count];
        byte[] material = new byte[count];
        for (int s = 0; s < stations; s++)
        {
            RoadFrame frame = road.At(s * stationStep);
            for (int l = 0; l < laterals; l++)
            {
                Vector3 point = frame.AtOffset(-halfWidthMeters + l * lateralStep);
                int i = s * laterals + l;
                if (track.TryQuery(in point, out TrackSurfaceSample sample) && float.IsFinite(sample.HeightMeters))
                { height[i] = sample.HeightMeters; material[i] = (byte)sample.MaterialId; }
                else height[i] = float.NaN;
            }
        }

        bool loop = Vector2.Distance(road.Frames[0].XY, road.Frames[^1].XY) < 10f;
        float[] filled = Flood(height, stations, laterals, loop);
        float[] capacity = new float[count], slopeStation = new float[count], slopeLateral = new float[count];
        bool Valid(int index) => index >= 0 && !float.IsNaN(height[index]);
        float Slope(int before, int after, int self, float step)
        {
            bool hasBefore = Valid(before), hasAfter = Valid(after);
            float value = hasBefore && hasAfter ? (filled[after] - filled[before]) / (2 * step)
                : hasAfter ? (filled[after] - filled[self]) / step
                : hasBefore ? (filled[self] - filled[before]) / step : 0f;
            return Math.Clamp(value, -MaxSlope, MaxSlope);
        }
        for (int s = 0; s < stations; s++)
            for (int l = 0; l < laterals; l++)
            {
                int i = s * laterals + l;
                if (!Valid(i)) continue;
                capacity[i] = Math.Clamp(filled[i] - height[i], 0f, MaxCapacityMeters);
                int previous = StationNeighbor(s - 1, stations, loop), next = StationNeighbor(s + 1, stations, loop);
                slopeStation[i] = Slope(previous < 0 ? -1 : previous * laterals + l, next < 0 ? -1 : next * laterals + l, i, stationStep);
                slopeLateral[i] = Slope(l > 0 ? i - 1 : -1, l < laterals - 1 ? i + 1 : -1, i, lateralStep);
            }

        // Unsampled cells: no water capacity, slope and material of the nearest sampled neighbour.
        Span<int> neighbours = stackalloc int[4];
        for (int i = 0; i < count; i++)
        {
            if (Valid(i)) continue;
            int n = Neighbours(i, stations, laterals, loop, neighbours);
            for (int k = 0; k < n; k++)
            {
                int j = neighbours[k];
                if (!Valid(j)) continue;
                slopeStation[i] = slopeStation[j]; slopeLateral[i] = slopeLateral[j]; material[i] = material[j];
                break;
            }
        }
        return new(layout, capacity, slopeStation, slopeLateral, material);
    }

    private static float LateralStep(RoadGridLayout layout) => 2 * layout.HalfWidthMeters / Math.Max(1, layout.LateralCells - 1);

    private static int StationNeighbor(int s, int stations, bool loop)
        => loop ? (s + stations) % stations : s >= 0 && s < stations ? s : -1;

    private static int Neighbours(int index, int stations, int laterals, bool loop, Span<int> buffer)
    {
        int s = index / laterals, l = index % laterals, n = 0;
        if (l > 0) buffer[n++] = index - 1;
        if (l < laterals - 1) buffer[n++] = index + 1;
        int before = StationNeighbor(s - 1, stations, loop), after = StationNeighbor(s + 1, stations, loop);
        if (before >= 0) buffer[n++] = before * laterals + l;
        if (after >= 0) buffer[n++] = after * laterals + l;
        return n;
    }

    /// <summary>Priority flood (Barnes): raises every basin to its lowest spill height plus an epsilon per cell towards the outlet.</summary>
    private static float[] Flood(float[] height, int stations, int laterals, bool loop)
    {
        float[] filled = (float[])height.Clone();
        bool[] closed = new bool[height.Length];
        PriorityQueue<int, float> queue = new();
        Span<int> neighbours = stackalloc int[4];
        for (int i = 0; i < height.Length; i++) closed[i] = float.IsNaN(height[i]);
        for (int i = 0; i < height.Length; i++)
        {
            if (closed[i]) continue;
            int s = i / laterals, l = i % laterals;
            bool outlet = l == 0 || l == laterals - 1 || (!loop && (s == 0 || s == stations - 1));
            int n = Neighbours(i, stations, laterals, loop, neighbours);
            for (int k = 0; k < n && !outlet; k++) outlet = float.IsNaN(height[neighbours[k]]);
            if (!outlet) continue;
            queue.Enqueue(i, filled[i]);
        }
        // Outlets are marked closed only once queued, so that the scan above sees the unsampled neighbours as such.
        foreach ((int index, float _) in queue.UnorderedItems) closed[index] = true;
        while (queue.TryDequeue(out int cell, out float level))
        {
            int n = Neighbours(cell, stations, laterals, loop, neighbours);
            for (int k = 0; k < n; k++)
            {
                int next = neighbours[k];
                if (closed[next]) continue;
                closed[next] = true;
                filled[next] = MathF.Max(height[next], level + FloodEpsilonMeters);
                queue.Enqueue(next, filled[next]);
            }
        }
        return filled;
    }

    private static ushort EncodeCapacity(float value) => (ushort)MathF.Round(Math.Clamp(float.IsFinite(value) ? value : 0f, 0f, MaxCapacityMeters) / MaxCapacityMeters * ushort.MaxValue);
    private static float DecodeCapacity(ushort value) => value / (float)ushort.MaxValue * MaxCapacityMeters;
    private static short EncodeSlope(float value) => (short)MathF.Round(Math.Clamp(float.IsFinite(value) ? value : 0f, -MaxSlope, MaxSlope) * short.MaxValue);
    private static float DecodeSlope(short value) => value / (float)short.MaxValue;

    public void Write(Stream stream)
    {
        using BinaryWriter writer = new(stream, System.Text.Encoding.UTF8, true);
        writer.Write("RWB1"u8); writer.Write((ushort)1);
        writer.Write(Layout.LengthMeters); writer.Write(Layout.HalfWidthMeters); writer.Write(Layout.StationCells); writer.Write(Layout.LateralCells);
        writer.Flush();
        using BrotliStream compressed = new(stream, CompressionLevel.Optimal, true);
        using BinaryWriter data = new(compressed);
        foreach (float value in _capacity) data.Write(EncodeCapacity(value));
        foreach (float value in _slopeStation) data.Write(EncodeSlope(value));
        foreach (float value in _slopeLateral) data.Write(EncodeSlope(value));
        data.Write(_material);
    }

    public static TrackDrainageMap Read(Stream stream)
    {
        try
        {
            using BinaryReader reader = new(stream, System.Text.Encoding.UTF8, true);
            if (!reader.ReadBytes(4).AsSpan().SequenceEqual("RWB1"u8)) throw new InvalidDataException("Signature de carte de drainage invalide.");
            ushort version = reader.ReadUInt16();
            if (version != 1) throw new InvalidDataException($"Version de carte de drainage inconnue ({version}).");
            float length = reader.ReadSingle(), width = reader.ReadSingle(); int stations = reader.ReadInt32(), laterals = reader.ReadInt32();
            RoadGridLayout layout = CreateLayout(length, width);
            if (stations != layout.StationCells || laterals != layout.LateralCells || (long)stations * laterals > 50_000_000)
                throw new InvalidDataException("Dimensions de carte de drainage invalides.");
            int count = stations * laterals;
            float[] capacity = new float[count], slopeStation = new float[count], slopeLateral = new float[count];
            using BrotliStream compressed = new(stream, CompressionMode.Decompress, true);
            using BinaryReader data = new(compressed);
            for (int i = 0; i < count; i++) capacity[i] = DecodeCapacity(data.ReadUInt16());
            for (int i = 0; i < count; i++) slopeStation[i] = DecodeSlope(data.ReadInt16());
            for (int i = 0; i < count; i++) slopeLateral[i] = DecodeSlope(data.ReadInt16());
            byte[] material = data.ReadBytes(count);
            if (material.Length != count) throw new EndOfStreamException();
            if (material.Any(id => id > (byte)SurfaceMaterialId.Dirt)) throw new InvalidDataException("Matériau inconnu dans la carte de drainage.");
            if (data.Read() != -1) throw new InvalidDataException("Données supplémentaires dans la carte de drainage.");
            return new(layout, capacity, slopeStation, slopeLateral, material);
        }
        catch (Exception ex) when (ex is EndOfStreamException or ArgumentException or OverflowException or IOException)
        { throw new InvalidDataException("Carte de drainage invalide ou tronquée.", ex); }
    }

    public byte[] ContentHash() { using MemoryStream stream = new(); Write(stream); return SHA256.HashData(stream.GetBuffer().AsSpan(0, (int)stream.Length)); }
}
