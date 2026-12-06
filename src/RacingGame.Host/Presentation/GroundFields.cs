using System.Numerics;

namespace RacingGame.Host;

/// <summary>
/// Tuiles de 5,12 m d'un champ au sol (herbe écrasée, ornières), conservées tant que dure la tentative dans un nombre fixe de
/// tuiles créées au constructeur : au-delà, la tuile la moins récemment touchée est recyclée. Aucune allocation après le constructeur.
/// </summary>
internal sealed class GroundTilePool<T>(int capacity, int tileLength)
{
    private readonly T[][] _tiles = CreateTiles(capacity, tileLength);
    private readonly long[] _keys = new long[capacity];
    private readonly long[] _used = new long[capacity];
    private readonly Dictionary<long, int> _slots = new(capacity);
    private int _count;
    private long _clock;

    private static T[][] CreateTiles(int capacity, int length)
    {
        T[][] tiles = new T[capacity][];
        for (int i = 0; i < capacity; i++) tiles[i] = new T[length];
        return tiles;
    }

    public static long Key(int tx, int tz) => ((long)tx << 32) | (uint)tz;

    public void Clear()
    {
        _slots.Clear();
        _count = 0;
    }

    /// <summary>Tuile existante, sans la marquer utilisée ; null si absente.</summary>
    public T[]? Find(long key) => _slots.TryGetValue(key, out int slot) ? _tiles[slot] : null;

    /// <summary>Tuile de la clé, créée (par <paramref name="reset"/>) ou recyclée si absente.</summary>
    public T[] Acquire(long key, Action<T[]> reset)
    {
        if (_slots.TryGetValue(key, out int slot))
        {
            _used[slot] = ++_clock;
            return _tiles[slot];
        }
        if (_count < _tiles.Length) slot = _count++;
        else
        {
            slot = 0;
            for (int i = 1; i < _count; i++) if (_used[i] < _used[slot]) slot = i;
            _slots.Remove(_keys[slot]);
        }
        _keys[slot] = key;
        _used[slot] = ++_clock;
        _slots[key] = slot;
        reset(_tiles[slot]);
        return _tiles[slot];
    }
}

/// <summary>
/// Herbe abîmée par les roues (transcription de <c>GrassDamageField</c> du client Godot) : couchée dans le sens du passage, ou arrachée
/// par une roue qui patine. Fenêtre de 512 texels de 0,08 m, quatre octets par texel : couchée, arrachée, direction X et Z (128 = 0).
/// Le plan du sol est celui de <see cref="EffectsPublisher"/> (mètres).
/// </summary>
internal sealed class GrassDamageGrid
{
    public const int WindowTexels = HostBuffers.GroundFieldTexels, TileTexels = 64, Stride = 4, WindowTiles = WindowTexels / TileTexels, Capacity = 192;
    public const float TexelMeters = 0.08f, TileMeters = TileTexels * TexelMeters;
    private const float EdgeInner = 0.04f, EdgeOuter = 0.05f;
    private const byte Centre = 128;

    private readonly GroundTilePool<byte> _tiles = new(Capacity, TileTexels * TileTexels * Stride);
    private readonly byte[] _window = new byte[WindowTexels * WindowTexels * Stride];
    private readonly Action<byte[]> _intactTile = Intact;
    private int _originTileX, _originTileZ;
    private bool _placed;

    public GrassDamageGrid() => Intact(_window);

    public ReadOnlySpan<byte> Window => _window;

    public void Clear()
    {
        _tiles.Clear();
        Intact(_window);
    }

    /// <summary>Reconstruit la fenêtre depuis les tuiles, à l'origine donnée (indices de tuile).</summary>
    public void Place(int tx, int tz)
    {
        _placed = true;
        _originTileX = tx;
        _originTileZ = tz;
        Intact(_window);
        const int tileRow = TileTexels * Stride;
        for (int j = 0; j < WindowTiles; j++)
        for (int i = 0; i < WindowTiles; i++)
        {
            byte[]? tile = _tiles.Find(GroundTilePool<byte>.Key(tx + i, tz + j));
            if (tile is null) continue;
            for (int row = 0; row < TileTexels; row++)
                Array.Copy(tile, row * tileRow, _window, ((j * TileTexels + row) * WindowTexels + i * TileTexels) * Stride, tileRow);
        }
    }

    public void Stamp(Vector2 from, Vector2 to, Vector2 travel, float halfWidth, float crush, float tear, float dig)
    {
        float reach = halfWidth + EdgeOuter;
        Vector2 a = from, ab = to - from;
        float length2 = ab.LengthSquared();
        float travelLength = travel.Length();
        Vector2 along = travelLength > 1e-9f ? travel / travelLength : Vector2.Zero;
        byte dirX = EncodeAxis(along.X), dirZ = EncodeAxis(along.Y);
        int i0 = (int)MathF.Floor((MathF.Min(from.X, to.X) - reach) / TexelMeters), i1 = (int)MathF.Ceiling((MathF.Max(from.X, to.X) + reach) / TexelMeters);
        int j0 = (int)MathF.Floor((MathF.Min(from.Y, to.Y) - reach) / TexelMeters), j1 = (int)MathF.Ceiling((MathF.Max(from.Y, to.Y) + reach) / TexelMeters);
        for (int gj = j0; gj <= j1; gj++)
        for (int gi = i0; gi <= i1; gi++)
        {
            Vector2 p = new((gi + 0.5f) * TexelMeters, (gj + 0.5f) * TexelMeters);
            float k = length2 > 1e-8f ? Math.Clamp(Vector2.Dot(p - a, ab) / length2, 0f, 1f) : 0f;
            float u = Vector2.Distance(p, a + ab * k);
            if (u > reach) continue;
            float t = Math.Clamp((u - (halfWidth - EdgeInner)) / (reach - (halfWidth - EdgeInner)), 0f, 1f);
            float weight = 1f - t * t * (3f - 2f * t);
            byte[] tile = _tiles.Acquire(GroundTilePool<byte>.Key(FloorDiv(gi), FloorDiv(gj)), _intactTile);
            int index = (Mod(gj) * TileTexels + Mod(gi)) * Stride;
            float flat = crush * weight * 255f;
            if (flat >= tile[index] * 0.5f)
            {
                tile[index + 2] = dirX;
                tile[index + 3] = dirZ;
            }
            tile[index] = (byte)Math.Clamp(MathF.Max(tile[index], flat), 0f, 255f);
            float bare = MathF.Max(tile[index + 1], tear * weight * 255f) + dig * weight * 255f;
            tile[index + 1] = (byte)Math.Clamp(MathF.Round(bare), 0f, 255f);
            int wi = gi - _originTileX * TileTexels, wj = gj - _originTileZ * TileTexels;
            if (_placed && (uint)wi < WindowTexels && (uint)wj < WindowTexels)
                Array.Copy(tile, index, _window, (wj * WindowTexels + wi) * Stride, Stride);
        }
    }

    private static void Intact(byte[] texels)
    {
        for (int i = 0; i < texels.Length; i += Stride)
        {
            texels[i] = 0;
            texels[i + 1] = 0;
            texels[i + 2] = Centre;
            texels[i + 3] = Centre;
        }
    }

    private static byte EncodeAxis(float value) => (byte)Math.Clamp(MathF.Round(Centre + value * 127f), 1f, 255f);

    internal static int FloorDiv(int texel) => texel >= 0 ? texel / TileTexels : (texel + 1) / TileTexels - 1;
    internal static int Mod(int texel) => ((texel % TileTexels) + TileTexels) % TileTexels;
}

/// <summary>
/// Ornières des sols meubles (transcription de <c>SoilRutField</c> du client Godot) : hauteur (m, relative au sol) creusée par les
/// roues, fenêtre R8 de 1 024 texels de 0,04 m (191 = sol intact, pas de 0,78 mm), de même étendue (40,96 m) que <see cref="GrassDamageGrid"/>.
/// </summary>
internal sealed class SoilRutGrid
{
    public const int WindowTexels = 1024, TileTexels = 128, WindowTiles = WindowTexels / TileTexels, Capacity = 192;
    public const float TexelMeters = 0.04f, TileMeters = TileTexels * TexelMeters, RangeMeters = 0.2f;
    public const byte ZeroByte = 191;
    private const float MinHeight = -0.14f, MaxHeight = 0.045f, BermWidth = 0.14f;

    private readonly GroundTilePool<float> _tiles = new(Capacity, TileTexels * TileTexels);
    private readonly byte[] _window = new byte[WindowTexels * WindowTexels];
    private readonly Action<float[]> _flatTile = tile => Array.Clear(tile);
    private int _originTileX, _originTileZ;
    private bool _placed;

    public SoilRutGrid() => Array.Fill(_window, ZeroByte);

    public ReadOnlySpan<byte> Window => _window;

    public void Clear()
    {
        _tiles.Clear();
        Array.Fill(_window, ZeroByte);
    }

    public void Place(int tx, int tz)
    {
        _placed = true;
        _originTileX = tx;
        _originTileZ = tz;
        Array.Fill(_window, ZeroByte);
        for (int j = 0; j < WindowTiles; j++)
        for (int i = 0; i < WindowTiles; i++)
        {
            float[]? tile = _tiles.Find(GroundTilePool<float>.Key(tx + i, tz + j));
            if (tile is null) continue;
            for (int row = 0; row < TileTexels; row++)
            for (int col = 0; col < TileTexels; col++)
                _window[(j * TileTexels + row) * WindowTexels + i * TileTexels + col] = Encode(tile[row * TileTexels + col]);
        }
    }

    public void Stamp(Vector2 from, Vector2 to, Vector2 forward, float halfWidth, float depth, float dig, float tread)
    {
        float reach = halfWidth + BermWidth;
        Vector2 a = from, ab = to - from;
        float length2 = ab.LengthSquared();
        float forwardLength = forward.Length();
        Vector2 along = forwardLength > 1e-9f ? forward / forwardLength : Vector2.Zero;
        int i0 = (int)MathF.Floor((MathF.Min(from.X, to.X) - reach) / TexelMeters), i1 = (int)MathF.Ceiling((MathF.Max(from.X, to.X) + reach) / TexelMeters);
        int j0 = (int)MathF.Floor((MathF.Min(from.Y, to.Y) - reach) / TexelMeters), j1 = (int)MathF.Ceiling((MathF.Max(from.Y, to.Y) + reach) / TexelMeters);
        for (int gj = j0; gj <= j1; gj++)
        for (int gi = i0; gi <= i1; gi++)
        {
            Vector2 p = new((gi + 0.5f) * TexelMeters, (gj + 0.5f) * TexelMeters);
            float k = length2 > 1e-8f ? Math.Clamp(Vector2.Dot(p - a, ab) / length2, 0f, 1f) : 0f;
            float u = Vector2.Distance(p, a + ab * k);
            if (u > reach) continue;
            float[] tile = _tiles.Acquire(GroundTilePool<float>.Key(FloorDiv(gi), FloorDiv(gj)), _flatTile);
            int index = Mod(gj) * TileTexels + Mod(gi);
            float h = tile[index];
            if (u < halfWidth)
            {
                float x = u / halfWidth, x2 = x * x;
                float target = -depth * (1f - x2 * x2) + tread * 0.004f * MathF.Sin(Vector2.Dot(p, along) * 40f);
                h = MathF.Max(MathF.Min(h, target) - dig * (1f - x2), MinHeight);
            }
            else
            {
                float berm = depth * 0.45f * MathF.Sin(MathF.PI * (u - halfWidth) / BermWidth);
                if (h > -0.004f && berm > h) h = MathF.Min(berm, MaxHeight);
            }
            tile[index] = h;
            int wi = gi - _originTileX * TileTexels, wj = gj - _originTileZ * TileTexels;
            if (_placed && (uint)wi < WindowTexels && (uint)wj < WindowTexels) _window[wj * WindowTexels + wi] = Encode(h);
        }
    }

    private static byte Encode(float height) => (byte)Math.Clamp(MathF.Round(ZeroByte + height / RangeMeters * 255f), 0f, 255f);

    internal static int FloorDiv(int texel) => texel >= 0 ? texel / TileTexels : (texel + 1) / TileTexels - 1;
    internal static int Mod(int texel) => ((texel % TileTexels) + TileTexels) % TileTexels;
}
