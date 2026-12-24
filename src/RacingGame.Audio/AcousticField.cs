using System.IO.Compression;
using System.Numerics;
using System.Text.Json;

namespace RacingGame.Audio;

/// <summary>Acoustic surroundings at a point: openness, nearby obstacles, overhead cover.</summary>
public readonly record struct AcousticSample(float Open01, float MeanDistMeters, float MeanHeightMeters, float Cover01, float CoverHeightMeters)
{
    public static AcousticSample Open { get; } = new(1f, 40f, 0f, 0f, 0f);
}

/// <summary>
/// Precomputed acoustic field of a stage (<c>acoustics.json</c> + <c>acoustics.bin</c>, see the plan 88 contract). Loaded once
/// (one allocation); <see cref="Sample"/> and <see cref="MaterialAt"/> never allocate.
/// </summary>
public sealed class AcousticField : IImpactMaterialLookup
{
    public const string HeaderName = "acoustics.json", DataName = "acoustics.bin";
    private const int Layers = 6, LOpen = 0, LDist = 1, LHeight = 2, LCover = 3, LCoverH = 4, LMat = 5;
    private const float OpenDistMeters = 40f;

    private readonly byte[] _data;
    private readonly float _cell, _originX, _originY;
    private readonly int _width, _height, _layerSize;

    private AcousticField(byte[] data, float cell, float originX, float originY, int width, int height)
    {
        _data = data; _cell = cell; _originX = originX; _originY = originY; _width = width; _height = height; _layerSize = width * height;
    }

    public int Width => _width;
    public int Height => _height;

    /// <summary>Absent: null. Version other than 1, wrong size or unreadable: null and a message.</summary>
    public static AcousticField? Load(string stageDirectory, Action<string>? log)
    {
        string header = Path.Combine(stageDirectory, HeaderName), data = Path.Combine(stageDirectory, DataName);
        if (!File.Exists(header) || !File.Exists(data)) return null;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(header));
            JsonElement r = doc.RootElement;
            int version = r.GetProperty("version").GetInt32();
            if (version != 1) { log?.Invoke($"Acoustic field: version {version} unsupported, ignored."); return null; }
            float cell = r.GetProperty("cellSizeMeters").GetSingle();
            float ox = r.GetProperty("originX").GetSingle(), oy = r.GetProperty("originY").GetSingle();
            int w = r.GetProperty("width").GetInt32(), h = r.GetProperty("height").GetInt32();
            if (!(cell > 0f) || w <= 0 || h <= 0 || (long)w * h * Layers > int.MaxValue)
            { log?.Invoke("Acoustic field: invalid header, ignored."); return null; }
            byte[] bytes = new byte[w * h * Layers];
            using FileStream file = File.OpenRead(data);
            using ZLibStream zlib = new(file, CompressionMode.Decompress);
            zlib.ReadExactly(bytes);
            if (zlib.ReadByte() >= 0) { log?.Invoke("Acoustic field: data larger than the header says, ignored."); return null; }
            return new AcousticField(bytes, cell, ox, oy, w, h);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or JsonException or KeyNotFoundException or InvalidOperationException
            or FormatException or UnauthorizedAccessException or EndOfStreamException)
        {
            log?.Invoke($"Acoustic field: unreadable or wrong size ({e.Message}), ignored.");
            return null;
        }
    }

    /// <summary>Bilinear on the four nearest cell centres; cells outside the grid count as open.</summary>
    public AcousticSample Sample(Vector3 isoPosition)
    {
        float gx = (isoPosition.X - _originX) / _cell, gy = (isoPosition.Y - _originY) / _cell;
        if (!(gx >= 0f && gy >= 0f && gx < _width && gy < _height)) return AcousticSample.Open;
        float fx = gx - 0.5f, fy = gy - 0.5f;
        int x0 = (int)MathF.Floor(fx), y0 = (int)MathF.Floor(fy);
        float tx = fx - x0, ty = fy - y0;
        float open = 0, dist = 0, height = 0, cover = 0, coverHSum = 0, coverW = 0;
        for (int j = 0; j < 2; j++)
            for (int i = 0; i < 2; i++)
            {
                float w = (i == 0 ? 1f - tx : tx) * (j == 0 ? 1f - ty : ty);
                if (w <= 0f) continue;
                int x = x0 + i, y = y0 + j;
                if (x < 0 || y < 0 || x >= _width || y >= _height)
                {
                    open += w; dist += w * OpenDistMeters;
                    continue;
                }
                int c = y * _width + x;
                open += w * _data[LOpen * _layerSize + c] / 255f;
                dist += w * MathF.Min(OpenDistMeters, _data[LDist * _layerSize + c] == 255 ? OpenDistMeters : _data[LDist * _layerSize + c] * 0.25f);
                height += w * _data[LHeight * _layerSize + c] * 0.25f;
                float cv = _data[LCover * _layerSize + c] / 255f;
                cover += w * cv;
                byte ch = _data[LCoverH * _layerSize + c];
                if (ch != 255) { coverHSum += w * ch * 0.25f; coverW += w; }
            }
        return new AcousticSample(open, dist, height, cover, coverW > 0f ? coverHSum / coverW : 0f);
    }

    /// <summary>Material of the cell, else the nearest non-None one within 3x3 then 5x5; None outside the grid or without any.</summary>
    public ImpactMaterial MaterialAt(Vector3 isoPosition)
    {
        float gx = (isoPosition.X - _originX) / _cell, gy = (isoPosition.Y - _originY) / _cell;
        if (!(gx >= 0f && gy >= 0f && gx < _width && gy < _height)) return ImpactMaterial.None;
        int cx = (int)gx, cy = (int)gy;
        ImpactMaterial own = ReadMaterial(cx, cy);
        if (own != ImpactMaterial.None) return own;
        for (int radius = 1; radius <= 2; radius++)
        {
            ImpactMaterial best = ImpactMaterial.None;
            float bestD = float.MaxValue;
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    ImpactMaterial m = ReadMaterial(cx + dx, cy + dy);
                    if (m == ImpactMaterial.None) continue;
                    float ex = cx + dx + 0.5f - gx, ey = cy + dy + 0.5f - gy, d = ex * ex + ey * ey;
                    if (d < bestD) { bestD = d; best = m; }
                }
            if (best != ImpactMaterial.None) return best;
        }
        return ImpactMaterial.None;
    }

    /// <summary>Material of the obstacle standing in the cell of the point itself; None when the cell is free or outside the grid.</summary>
    public ImpactMaterial SolidAt(Vector3 isoPosition)
    {
        float gx = (isoPosition.X - _originX) / _cell, gy = (isoPosition.Y - _originY) / _cell;
        return gx >= 0f && gy >= 0f && gx < _width && gy < _height ? ReadMaterial((int)gx, (int)gy) : ImpactMaterial.None;
    }

    private ImpactMaterial ReadMaterial(int x, int y)
    {
        if (x < 0 || y < 0 || x >= _width || y >= _height) return ImpactMaterial.None;
        byte b = _data[LMat * _layerSize + y * _width + x];
        return b <= (byte)ImpactMaterial.Ground ? (ImpactMaterial)b : ImpactMaterial.None;
    }
}
