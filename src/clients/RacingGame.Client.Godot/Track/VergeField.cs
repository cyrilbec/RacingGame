using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Distance au bitume et aux vibreurs, publiée aux shaders (uniformes globaux <c>rg_verge</c> et <c>rg_verge_window</c>,
/// Verge.gdshaderinc) pour la bande de terre et l'herbe usée du bord de piste (clé <c>grass.style</c> = 2). Fenêtre de
/// 128 m centrée sur la caméra, texel de 25 cm, distance codée sur un octet jusqu'à 5 m ; reconstruite hors du fil principal quand la
/// caméra s'éloigne du centre. Purement visuel.
/// </summary>
internal sealed class VergeField
{
    public const string TextureParameter = "rg_verge", WindowParameter = "rg_verge_window";
    public const int Texels = 512;
    public const float TexelMeters = 0.25f, MaxMeters = 5f, WindowMeters = Texels * TexelMeters, RecentreMeters = 28f;

    private readonly List<float> _triangles = [];
    private readonly ImageTexture _texture;
    private Task<byte[]>? _building;
    private Vector2 _buildOrigin, _centre;
    private bool _placed;

    internal VergeField()
    {
        Image image = Image.CreateEmpty(Texels, Texels, false, Image.Format.R8);
        image.Fill(new Color(1f, 1f, 1f));
        _texture = ImageTexture.CreateFromImage(image);
        RenderingServer.GlobalShaderParameterSet(TextureParameter, _texture);
    }

    internal int TriangleCount => _triangles.Count / 6;

    /// <summary>Ajoute un triangle de bitume ou de vibreur (X, Z monde).</summary>
    internal void Add(Vector2 a, Vector2 b, Vector2 c) => _triangles.AddRange([a.X, a.Y, b.X, b.Y, c.X, c.Y]);

    /// <summary>Appelé à chaque image : publie la fenêtre finie, en lance une autre si la caméra a quitté le centre (X, Z monde).</summary>
    internal void Update(Vector2 camera)
    {
        if (_building is { IsCompleted: true } done)
        {
            Publish(done.Result);
            _building = null;
        }
        if (_building is not null || _triangles.Count == 0) return;
        if (_placed && (camera - _centre).LengthSquared() < RecentreMeters * RecentreMeters) return;
        _buildOrigin = new Vector2(MathF.Floor((camera.X - WindowMeters * 0.5f) / TexelMeters), MathF.Floor((camera.Y - WindowMeters * 0.5f) / TexelMeters)) * TexelMeters;
        Vector2 origin = _buildOrigin;
        float[] triangles = [.. _triangles];
        _building = Task.Run(() => Build(triangles, origin));
    }

    /// <summary>Remet la fenêtre à zéro : les autres circuits ne voient aucun bord de piste.</summary>
    internal void Release() => RenderingServer.GlobalShaderParameterSet(WindowParameter, Vector4.Zero);

    private void Publish(byte[] data)
    {
        _texture.Update(Image.CreateFromData(Texels, Texels, false, Image.Format.R8, data));
        _centre = _buildOrigin + Vector2.One * (WindowMeters * 0.5f);
        _placed = true;
        RenderingServer.GlobalShaderParameterSet(WindowParameter, new Vector4(_buildOrigin.X, _buildOrigin.Y, WindowMeters, MaxMeters));
    }

    /// <summary>Distance (m) de chaque texel au triangle le plus proche : trames des triangles puis transformée en distance à deux passes.</summary>
    internal static byte[] Build(float[] triangles, Vector2 origin)
    {
        const float far = 1e6f, diagonal = 1.4142135f;
        float[] distance = new float[Texels * Texels];
        Array.Fill(distance, far);
        for (int t = 0; t + 5 < triangles.Length; t += 6)
        {
            float ax = (triangles[t] - origin.X) / TexelMeters, az = (triangles[t + 1] - origin.Y) / TexelMeters;
            float bx = (triangles[t + 2] - origin.X) / TexelMeters, bz = (triangles[t + 3] - origin.Y) / TexelMeters;
            float cx = (triangles[t + 4] - origin.X) / TexelMeters, cz = (triangles[t + 5] - origin.Y) / TexelMeters;
            int i0 = Math.Max(0, (int)MathF.Floor(MathF.Min(ax, MathF.Min(bx, cx)))), i1 = Math.Min(Texels - 1, (int)MathF.Floor(MathF.Max(ax, MathF.Max(bx, cx))));
            int j0 = Math.Max(0, (int)MathF.Floor(MathF.Min(az, MathF.Min(bz, cz)))), j1 = Math.Min(Texels - 1, (int)MathF.Floor(MathF.Max(az, MathF.Max(bz, cz))));
            if (i0 > i1 || j0 > j1) continue;
            float area = (bx - ax) * (cz - az) - (bz - az) * (cx - ax);
            if (MathF.Abs(area) < 1e-9f) continue;
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                float px = i + 0.5f, pz = j + 0.5f;
                float w0 = ((bx - px) * (cz - pz) - (bz - pz) * (cx - px)) / area;
                float w1 = ((cx - px) * (az - pz) - (cz - pz) * (ax - px)) / area;
                if (w0 >= 0f && w1 >= 0f && w0 + w1 <= 1f) distance[j * Texels + i] = 0f;
            }
        }
        for (int j = 0; j < Texels; j++)
        for (int i = 0; i < Texels; i++)
        {
            int k = j * Texels + i;
            float d = distance[k];
            if (i > 0) d = MathF.Min(d, distance[k - 1] + 1f);
            if (j > 0)
            {
                d = MathF.Min(d, distance[k - Texels] + 1f);
                if (i > 0) d = MathF.Min(d, distance[k - Texels - 1] + diagonal);
                if (i < Texels - 1) d = MathF.Min(d, distance[k - Texels + 1] + diagonal);
            }
            distance[k] = d;
        }
        byte[] bytes = new byte[Texels * Texels];
        for (int j = Texels - 1; j >= 0; j--)
        for (int i = Texels - 1; i >= 0; i--)
        {
            int k = j * Texels + i;
            float d = distance[k];
            if (i < Texels - 1) d = MathF.Min(d, distance[k + 1] + 1f);
            if (j < Texels - 1)
            {
                d = MathF.Min(d, distance[k + Texels] + 1f);
                if (i < Texels - 1) d = MathF.Min(d, distance[k + Texels + 1] + diagonal);
                if (i > 0) d = MathF.Min(d, distance[k + Texels - 1] + diagonal);
            }
            distance[k] = d;
            // Un texel recouvert est au centre du bitume : le bord est à un demi-texel.
            float meters = d <= 0f ? 0f : MathF.Max(0f, d - 0.5f) * TexelMeters;
            bytes[k] = (byte)Math.Clamp((int)MathF.Round(meters / MaxMeters * 255f), 0, 255);
        }
        return bytes;
    }
}
