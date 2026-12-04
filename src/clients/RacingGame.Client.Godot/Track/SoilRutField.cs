using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Ornières des sols meubles : une carte de hauteur (m, relative au sol) creusée par les roues, conservée par tuiles
/// de 5,12 m tant que dure la tentative, et dont une fenêtre de 41 m centrée sur la voiture est publiée aux shaders
/// (uniformes globaux <c>rg_soil_ruts</c> et <c>rg_soil_ruts_window</c>, lus par SoilGround.gdshader).
/// Purement visuelle : la physique ne la lit pas. Un octet par texel : 191 = sol intact, pas de 0,78 mm.
/// </summary>
internal sealed class SoilRutField
{
    public const string TextureParameter = "rg_soil_ruts", WindowParameter = "rg_soil_ruts_window";
    public const int WindowTexels = 1024;
    public const float TexelMeters = 0.04f;
    public const byte ZeroByte = 191;
    public const float RangeMeters = 0.2f;
    private const int TileTexels = 128, WindowTiles = WindowTexels / TileTexels;
    private const float TileMeters = TileTexels * TexelMeters;
    private const float MinHeight = -0.14f, MaxHeight = 0.045f, BermWidth = 0.14f;

    private static SoilRutField? _instance;

    /// <summary>Champ partagé par les véhicules et le sol, créé au premier usage.</summary>
    public static SoilRutField Instance => _instance ??= new SoilRutField();

    private readonly Dictionary<long, float[]> _tiles = [];
    private readonly byte[] _window = new byte[WindowTexels * WindowTexels];
    private readonly Image _image;
    private readonly ImageTexture _texture;
    private int _originTileX, _originTileZ;
    private bool _placed, _dirty;

    private SoilRutField()
    {
        Array.Fill(_window, ZeroByte);
        _image = Image.CreateFromData(WindowTexels, WindowTexels, false, Image.Format.R8, _window);
        _texture = ImageTexture.CreateFromImage(_image);
        RenderingServer.GlobalShaderParameterSet(TextureParameter, _texture);
    }

    /// <summary>Efface toutes les ornières (nouvelle tentative).</summary>
    public void Clear()
    {
        _tiles.Clear();
        Array.Fill(_window, ZeroByte);
        _dirty = true;
    }

    /// <summary>Hauteur de l'ornière (m, négative dans le creux) au point du monde ; 0 hors des zones creusées.</summary>
    public float HeightAt(Vector3 world)
    {
        int gi = (int)MathF.Floor(world.X / TexelMeters), gj = (int)MathF.Floor(world.Z / TexelMeters);
        return _tiles.TryGetValue(Key(FloorDiv(gi), FloorDiv(gj)), out float[]? tile)
            ? tile[Mod(gj) * TileTexels + Mod(gi)] : 0f;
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
        Array.Fill(_window, ZeroByte);
        for (int j = 0; j < WindowTiles; j++)
        for (int i = 0; i < WindowTiles; i++)
        {
            if (!_tiles.TryGetValue(Key(tx + i, tz + j), out float[]? tile)) continue;
            for (int row = 0; row < TileTexels; row++)
            for (int col = 0; col < TileTexels; col++)
                _window[(j * TileTexels + row) * WindowTexels + i * TileTexels + col] = Encode(tile[row * TileTexels + col]);
        }
        RenderingServer.GlobalShaderParameterSet(WindowParameter,
            new Vector4(tx * TileMeters, tz * TileMeters, WindowTexels * TexelMeters, TexelMeters));
        _dirty = true;
    }

    /// <summary>
    /// Creuse le passage d'un pneu de <paramref name="from"/> à <paramref name="to"/> : creux de demi-largeur
    /// <paramref name="halfWidth"/> et de profondeur <paramref name="depth"/>, bourrelets latéraux, empreinte de bande
    /// (<paramref name="tread"/>, 0 à 1) et approfondissement <paramref name="dig"/> (m) quand la roue patine.
    /// </summary>
    public void Stamp(Vector3 from, Vector3 to, Vector3 forward, float halfWidth, float depth, float dig, float tread)
    {
        float reach = halfWidth + BermWidth;
        Vector2 a = new(from.X, from.Z), b = new(to.X, to.Z), ab = b - a;
        float length2 = ab.LengthSquared();
        Vector2 along = new Vector2(forward.X, forward.Z).Normalized();
        int i0 = (int)MathF.Floor((MathF.Min(a.X, b.X) - reach) / TexelMeters), i1 = (int)MathF.Ceiling((MathF.Max(a.X, b.X) + reach) / TexelMeters);
        int j0 = (int)MathF.Floor((MathF.Min(a.Y, b.Y) - reach) / TexelMeters), j1 = (int)MathF.Ceiling((MathF.Max(a.Y, b.Y) + reach) / TexelMeters);
        for (int gj = j0; gj <= j1; gj++)
        for (int gi = i0; gi <= i1; gi++)
        {
            Vector2 p = new((gi + 0.5f) * TexelMeters, (gj + 0.5f) * TexelMeters);
            float k = length2 > 1e-8f ? Math.Clamp((p - a).Dot(ab) / length2, 0f, 1f) : 0f;
            float u = p.DistanceTo(a + ab * k);
            if (u > reach) continue;
            float[] tile = Tile(FloorDiv(gi), FloorDiv(gj));
            int index = Mod(gj) * TileTexels + Mod(gi);
            float h = tile[index];
            if (u < halfWidth)
            {
                float x = u / halfWidth, x2 = x * x;
                float target = -depth * (1f - x2 * x2) + tread * 0.004f * MathF.Sin(p.Dot(along) * 40f);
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
        _dirty = true;
    }

    /// <summary>Envoie la fenêtre au GPU si elle a changé depuis le dernier envoi.</summary>
    public void Flush()
    {
        if (!_dirty) return;
        _dirty = false;
        _image.SetData(WindowTexels, WindowTexels, false, Image.Format.R8, _window);
        _texture.Update(_image);
    }

    private float[] Tile(int tx, int tz)
    {
        long key = Key(tx, tz);
        if (!_tiles.TryGetValue(key, out float[]? tile)) _tiles[key] = tile = new float[TileTexels * TileTexels];
        return tile;
    }

    private static byte Encode(float height) =>
        (byte)Math.Clamp(MathF.Round(ZeroByte + height / RangeMeters * 255f), 0f, 255f);

    private static long Key(int tx, int tz) => ((long)tx << 32) | (uint)tz;
    private static int FloorDiv(int texel) => texel >= 0 ? texel / TileTexels : (texel + 1) / TileTexels - 1;
    private static int Mod(int texel) => ((texel % TileTexels) + TileTexels) % TileTexels;
}
