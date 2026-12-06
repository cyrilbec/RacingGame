using RacingGame.Client.Godot.Assembly;
using Godot;
using RacingGame.Host;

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
    public const int Texels = SceneConstants.VergeTexels;
    public const float TexelMeters = SceneConstants.VergeTexelMeters, MaxMeters = SceneConstants.VergeMaxMeters, WindowMeters = SceneConstants.VergeWindowMeters,
        RecentreMeters = 28f;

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
        _building = Task.Run(() => ClientHost.Presentation.BuildVergeMap(triangles, new System.Numerics.Vector2(origin.X, origin.Y)));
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
}
