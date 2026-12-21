using System.IO.Compression;
using System.Security.Cryptography;

namespace RacingGame.Physics.Track;

public readonly record struct RoadGridLayout
{
    public float LengthMeters { get; }
    public float HalfWidthMeters { get; }
    public float StationCellMeters { get; }
    public float LateralCellMeters { get; }
    public int StationCells { get; }
    public int LateralCells { get; }

    public RoadGridLayout(float lengthMeters, float halfWidthMeters, float stationCellMeters, float lateralCellMeters)
    {
        if (!float.IsFinite(lengthMeters) || lengthMeters <= 0 || !float.IsFinite(halfWidthMeters) || halfWidthMeters <= 0 ||
            !float.IsFinite(stationCellMeters) || stationCellMeters <= 0 || !float.IsFinite(lateralCellMeters) || lateralCellMeters <= 0 ||
            Math.Ceiling(lengthMeters / (double)stationCellMeters) > int.MaxValue || Math.Ceiling(2d * halfWidthMeters / lateralCellMeters) > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(lengthMeters), "Dimensions de grille invalides.");
        LengthMeters = lengthMeters; HalfWidthMeters = halfWidthMeters;
        StationCellMeters = stationCellMeters; LateralCellMeters = lateralCellMeters;
        StationCells = (int)Math.Ceiling(lengthMeters / (double)stationCellMeters);
        LateralCells = (int)Math.Ceiling(2d * halfWidthMeters / lateralCellMeters);
    }

    public bool TryLocate(float station, float offset, out int stationCell, out int lateralCell, out float stationFraction, out float lateralFraction)
    {
        stationCell = lateralCell = 0; stationFraction = lateralFraction = 0;
        if (!float.IsFinite(station) || !float.IsFinite(offset) || offset < -HalfWidthMeters || offset > HalfWidthMeters) return false;
        float s = (station % LengthMeters + LengthMeters) % LengthMeters / LengthMeters * StationCells;
        float l = (offset + HalfWidthMeters) / (2 * HalfWidthMeters) * (LateralCells - 1);
        stationCell = Math.Min((int)s, StationCells - 1); lateralCell = Math.Min((int)l, LateralCells - 1);
        stationFraction = s - stationCell; lateralFraction = l - lateralCell;
        return true;
    }
}

public sealed class RubberGrid
{
    public const float StationCellMeters = .5f, LateralCellMeters = .125f;
    private readonly float[] _rubber, _marbles, _debris;
    public RoadGridLayout Layout { get; }
    public float LengthMeters => Layout.LengthMeters;
    public float HalfWidthMeters => Layout.HalfWidthMeters;
    public int StationCells => Layout.StationCells;
    public int LateralCells => Layout.LateralCells;
    public Span<float> Rubber => _rubber;
    public Span<float> Marbles => _marbles;
    public Span<float> Debris => _debris;

    public RubberGrid(float lengthMeters, float halfWidthMeters)
    {
        Layout = new(lengthMeters, halfWidthMeters, StationCellMeters, LateralCellMeters);
        int count = checked(StationCells * LateralCells);
        _rubber = new float[count]; _marbles = new float[count]; _debris = new float[count];
    }

    public void Sample(float station, float offset, out float rubber, out float marbles)
        => Sample(station, offset, out rubber, out marbles, out _);

    public void Sample(float station, float offset, out float rubber, out float marbles, out float debris)
    {
        rubber = marbles = debris = 0;
        if (!Layout.TryLocate(station, offset, out int s, out int l, out float sf, out float lf)) return;
        int a = s * LateralCells + l, b = s * LateralCells + Math.Min(l + 1, LateralCells - 1);
        int c = ((s + 1) % StationCells) * LateralCells + l, d = ((s + 1) % StationCells) * LateralCells + Math.Min(l + 1, LateralCells - 1);
        rubber = float.Lerp(float.Lerp(_rubber[a], _rubber[b], lf), float.Lerp(_rubber[c], _rubber[d], lf), sf);
        marbles = float.Lerp(float.Lerp(_marbles[a], _marbles[b], lf), float.Lerp(_marbles[c], _marbles[d], lf), sf);
        debris = float.Lerp(float.Lerp(_debris[a], _debris[b], lf), float.Lerp(_debris[c], _debris[d], lf), sf);
    }

    public void Splat(float station, float offset, float rubber, float marbles, float radiusMeters)
        => Splat(station, offset, rubber, marbles, 0f, radiusMeters);

    public void Splat(float station, float offset, float rubber, float marbles, float debris, float radiusMeters)
    {
        if (!Layout.TryLocate(station, offset, out int s, out int l, out float sf, out float lf)) return;
        int sr = Math.Max(1, (int)MathF.Ceiling(radiusMeters / (LengthMeters / StationCells)));
        int lr = Math.Max(1, (int)MathF.Ceiling(radiusMeters / (2 * HalfWidthMeters / Math.Max(1, LateralCells - 1))));
        float debrisWeights = 0f;
        if (debris != 0f)
            for (int ds = -sr; ds <= sr; ds++) for (int dl = -lr; dl <= lr; dl++)
            {
                int lateral = l + dl; if (lateral < 0 || lateral >= LateralCells) continue;
                float dx = (ds - sf) * LengthMeters / StationCells, dy = (dl - lf) * 2 * HalfWidthMeters / Math.Max(1, LateralCells - 1);
                debrisWeights += radiusMeters > 0 ? Math.Clamp(1 - MathF.Sqrt(dx * dx + dy * dy) / radiusMeters, 0, 1) : (ds == 0 && dl == 0 ? 1 : 0);
            }
        for (int ds = -sr; ds <= sr; ds++) for (int dl = -lr; dl <= lr; dl++)
        {
            int lateral = l + dl; if (lateral < 0 || lateral >= LateralCells) continue;
            float dx = (ds - sf) * LengthMeters / StationCells, dy = (dl - lf) * 2 * HalfWidthMeters / Math.Max(1, LateralCells - 1);
            float weight = radiusMeters > 0 ? Math.Clamp(1 - MathF.Sqrt(dx * dx + dy * dy) / radiusMeters, 0, 1) : (ds == 0 && dl == 0 ? 1 : 0);
            int index = ((s + ds) % StationCells + StationCells) % StationCells * LateralCells + lateral;
            _rubber[index] = Math.Clamp(_rubber[index] + rubber * weight, 0, 1);
            _marbles[index] = Math.Clamp(_marbles[index] + marbles * weight, 0, 1);
            if (debrisWeights > 0f) _debris[index] = Math.Clamp(_debris[index] + debris * weight / debrisWeights, 0, 1);
        }
    }
    /// <summary>Marks the cells <see cref="Splat(float, float, float, float, float, float)"/> writes at the same arguments.</summary>
    public void MarkSplat(float station, float offset, float radiusMeters, TouchedCells touched)
    {
        if (!Layout.TryLocate(station, offset, out int s, out int l, out _, out _)) return;
        int sr = Math.Max(1, (int)MathF.Ceiling(radiusMeters / (LengthMeters / StationCells)));
        int lr = Math.Max(1, (int)MathF.Ceiling(radiusMeters / (2 * HalfWidthMeters / Math.Max(1, LateralCells - 1))));
        for (int ds = -sr; ds <= sr; ds++)
        {
            int row = ((s + ds) % StationCells + StationCells) % StationCells * LateralCells;
            touched.MarkRange(row + Math.Max(0, l - lr), row + Math.Min(LateralCells - 1, l + lr));
        }
    }
    internal void Save(ref RacingGame.Physics.Threading.StateWriter w) { w.Write(_rubber); w.Write(_marbles); w.Write(_debris); }
    internal void Load(ref RacingGame.Physics.Threading.StateReader r) { r.Read(_rubber); r.Read(_marbles); r.Read(_debris); }
    public RubberGrid Clone() { RubberGrid copy = new(LengthMeters, HalfWidthMeters); _rubber.CopyTo(copy._rubber, 0); _marbles.CopyTo(copy._marbles, 0); _debris.CopyTo(copy._debris, 0); return copy; }
    public void Scale(float factor) { for (int i = 0; i < _rubber.Length; i++) { _rubber[i] = Math.Clamp(_rubber[i] * factor, 0, 1); _marbles[i] = Math.Clamp(_marbles[i] * factor, 0, 1); _debris[i] = Math.Clamp(_debris[i] * factor, 0, 1); } }

    /// <summary>Copies the values at the precision used by RRB1 replay sidecars.</summary>
    public RubberGrid QuantizedCopy()
    {
        RubberGrid copy = new(LengthMeters, HalfWidthMeters);
        for (int i = 0; i < _rubber.Length; i++)
        {
            copy._rubber[i] = Decode(Encode(_rubber[i]));
            copy._marbles[i] = Decode(Encode(_marbles[i]));
            copy._debris[i] = Decode(Encode(_debris[i]));
        }
        return copy;
    }

    private static ushort Encode(float value) => (ushort)MathF.Round(Math.Clamp(value, 0, 1) * ushort.MaxValue);
    private static float Decode(ushort value) => value / (float)ushort.MaxValue;

    public void Write(Stream stream)
    {
        using BinaryWriter writer = new(stream, System.Text.Encoding.UTF8, true);
        writer.Write("RRB1"u8); writer.Write((ushort)2); writer.Write(LengthMeters); writer.Write(HalfWidthMeters); writer.Write(StationCells); writer.Write(LateralCells);
        using BrotliStream compressed = new(stream, CompressionLevel.Optimal, true);
        using BinaryWriter data = new(compressed);
        foreach (float value in _rubber) data.Write(Encode(value));
        foreach (float value in _marbles) data.Write(Encode(value));
        foreach (float value in _debris) data.Write(Encode(value));
    }
    public static RubberGrid Read(Stream stream)
    {
        try
        {
            using BinaryReader reader = new(stream, System.Text.Encoding.UTF8, true);
            if (!reader.ReadBytes(4).AsSpan().SequenceEqual("RRB1"u8)) throw new InvalidDataException("Signature de carte de gomme invalide.");
            ushort version = reader.ReadUInt16();
            if (version is not (1 or 2)) throw new InvalidDataException("Version de carte de gomme invalide.");
            float length = reader.ReadSingle(), width = reader.ReadSingle(); int stations = reader.ReadInt32(), laterals = reader.ReadInt32();
            RoadGridLayout layout = new(length, width, StationCellMeters, LateralCellMeters);
            if (stations != layout.StationCells || laterals != layout.LateralCells || (long)stations * laterals > 50_000_000) throw new InvalidDataException("Dimensions de carte de gomme invalides.");
            RubberGrid grid = new(length, width);
            using BrotliStream compressed = new(stream, CompressionMode.Decompress, true);
            using BinaryReader data = new(compressed);
            for (int i = 0; i < grid._rubber.Length; i++) grid._rubber[i] = Decode(data.ReadUInt16());
            for (int i = 0; i < grid._marbles.Length; i++) grid._marbles[i] = Decode(data.ReadUInt16());
            if (version >= 2) for (int i = 0; i < grid._debris.Length; i++) grid._debris[i] = Decode(data.ReadUInt16());
            if (data.Read() != -1) throw new InvalidDataException("Données supplémentaires dans la carte de gomme.");
            return grid;
        }
        catch (Exception ex) when (ex is EndOfStreamException or ArgumentException or OverflowException or IOException)
        { throw new InvalidDataException("Carte de gomme invalide ou tronquée.", ex); }
    }
    public byte[] ContentHash() { using MemoryStream stream = new(); Write(stream); return SHA256.HashData(stream.GetBuffer().AsSpan(0, (int)stream.Length)); }
}
