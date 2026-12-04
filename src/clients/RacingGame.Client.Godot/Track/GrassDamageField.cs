using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Herbe abîmée par les roues : couchée dans le sens du passage, ou arrachée (terre à nu) par une roue qui patine.
/// Conservée par tuiles de 5,12 m tant que dure la tentative ; une fenêtre de 41 m centrée sur la voiture est publiée aux
/// shaders (uniformes globaux <c>rg_grass_damage</c> et <c>rg_grass_damage_window</c>, lus par le sol et les brins).
/// Purement visuel : la physique ne la lit pas. Quatre octets par texel : couchée, arrachée, direction X et Z (128 = 0).
/// </summary>
internal sealed class GrassDamageField
{
    public const string TextureParameter = "rg_grass_damage", WindowParameter = "rg_grass_damage_window";
    public const int WindowTexels = 512;
    public const float TexelMeters = 0.08f;
    private const int TileTexels = 64, WindowTiles = WindowTexels / TileTexels, Stride = 4;
    private const float TileMeters = TileTexels * TexelMeters;
    private const float EdgeInner = 0.04f, EdgeOuter = 0.05f;
    private const byte Centre = 128;

    private static GrassDamageField? _instance;

    /// <summary>Champ partagé par les véhicules, le sol et les brins, créé au premier usage.</summary>
    public static GrassDamageField Instance => _instance ??= new GrassDamageField();

    private readonly Dictionary<long, byte[]> _tiles = [];
    private readonly byte[] _window = new byte[WindowTexels * WindowTexels * Stride];
    private readonly Image _image;
    private readonly ImageTexture _texture;
    private int _originTileX, _originTileZ;
    private bool _placed, _dirty;

    private GrassDamageField()
    {
        Intact(_window);
        _image = Image.CreateFromData(WindowTexels, WindowTexels, false, Image.Format.Rgba8, _window);
        _texture = ImageTexture.CreateFromImage(_image);
        RenderingServer.GlobalShaderParameterSet(TextureParameter, _texture);
    }

    /// <summary>Remet toute l'herbe intacte (nouvelle tentative).</summary>
    public void Clear()
    {
        _tiles.Clear();
        Intact(_window);
        _dirty = true;
    }

    /// <summary>Recentre la fenêtre publiée quand le point suivi s'approche de son bord (reconstruite depuis les tuiles).</summary>
    public void Recentre(Vector3 focus)
    {
        int tx = (int)MathF.Floor(focus.X / TileMeters) - WindowTiles / 2;
        int tz = (int)MathF.Floor(focus.Z / TileMeters) - WindowTiles / 2;
        if (_placed && Math.Abs(tx - _originTileX) < 2 && Math.Abs(tz - _originTileZ) < 2) return;
        _placed = true;
        _originTileX = tx;
        _originTileZ = tz;
        Intact(_window);
        const int tileRow = TileTexels * Stride;
        for (int j = 0; j < WindowTiles; j++)
        for (int i = 0; i < WindowTiles; i++)
        {
            if (!_tiles.TryGetValue(Key(tx + i, tz + j), out byte[]? tile)) continue;
            for (int row = 0; row < TileTexels; row++)
                Array.Copy(tile, row * tileRow, _window, ((j * TileTexels + row) * WindowTexels + i * TileTexels) * Stride, tileRow);
        }
        RenderingServer.GlobalShaderParameterSet(WindowParameter,
            new Vector4(tx * TileMeters, tz * TileMeters, WindowTexels * TexelMeters, TexelMeters));
        _dirty = true;
    }

    /// <summary>
    /// Passage d'un pneu de <paramref name="from"/> à <paramref name="to"/> sur une demi-largeur
    /// <paramref name="halfWidth"/> : l'herbe se couche dans le sens <paramref name="travel"/> (<paramref name="crush"/>,
    /// 0 à 1) ; une roue qui patine l'arrache d'au moins <paramref name="tear"/> (0 à 1) et creuse davantage de
    /// <paramref name="dig"/> à chaque appel tant qu'elle reste au même endroit.
    /// </summary>
    public void Stamp(Vector3 from, Vector3 to, Vector3 travel, float halfWidth, float crush, float tear, float dig)
    {
        float reach = halfWidth + EdgeOuter;
        Vector2 a = new(from.X, from.Z), b = new(to.X, to.Z), ab = b - a;
        float length2 = ab.LengthSquared();
        Vector2 along = new Vector2(travel.X, travel.Z).Normalized();
        byte dirX = EncodeAxis(along.X), dirZ = EncodeAxis(along.Y);
        int i0 = (int)MathF.Floor((MathF.Min(a.X, b.X) - reach) / TexelMeters), i1 = (int)MathF.Ceiling((MathF.Max(a.X, b.X) + reach) / TexelMeters);
        int j0 = (int)MathF.Floor((MathF.Min(a.Y, b.Y) - reach) / TexelMeters), j1 = (int)MathF.Ceiling((MathF.Max(a.Y, b.Y) + reach) / TexelMeters);
        for (int gj = j0; gj <= j1; gj++)
        for (int gi = i0; gi <= i1; gi++)
        {
            Vector2 p = new((gi + 0.5f) * TexelMeters, (gj + 0.5f) * TexelMeters);
            float k = length2 > 1e-8f ? Math.Clamp((p - a).Dot(ab) / length2, 0f, 1f) : 0f;
            float u = p.DistanceTo(a + ab * k);
            if (u > reach) continue;
            float weight = 1f - Mathf.SmoothStep(halfWidth - EdgeInner, reach, u);
            byte[] tile = Tile(FloorDiv(gi), FloorDiv(gj));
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
        _dirty = true;
    }

    /// <summary>Envoie la fenêtre au GPU si elle a changé depuis le dernier envoi.</summary>
    public void Flush()
    {
        if (!_dirty) return;
        _dirty = false;
        _image.SetData(WindowTexels, WindowTexels, false, Image.Format.Rgba8, _window);
        _texture.Update(_image);
    }

    private byte[] Tile(int tx, int tz)
    {
        long key = Key(tx, tz);
        if (!_tiles.TryGetValue(key, out byte[]? tile))
        {
            _tiles[key] = tile = new byte[TileTexels * TileTexels * Stride];
            Intact(tile);
        }
        return tile;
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

    private static long Key(int tx, int tz) => ((long)tx << 32) | (uint)tz;
    private static int FloorDiv(int texel) => texel >= 0 ? texel / TileTexels : (texel + 1) / TileTexels - 1;
    private static int Mod(int texel) => ((texel % TileTexels) + TileTexels) % TileTexels;
}
