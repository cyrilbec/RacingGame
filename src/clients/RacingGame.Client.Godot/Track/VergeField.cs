using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Distance au bitume et aux vibreurs, publiée aux shaders (uniformes globaux <c>rg_verge</c> et <c>rg_verge_window</c>,
/// Verge.gdshaderinc) pour la bande de terre et l'herbe usée du bord de piste (clé <c>grass.style</c> = 2). La carte est calculée par l'hôte
/// (<see cref="IHostBuffers.VergeMap"/>, fenêtre centrée sur le véhicule) ; la texture est refaite quand sa révision ou son origine change.
/// Purement visuel.
/// </summary>
internal sealed class VergeField
{
    public const string TextureParameter = "rg_verge", WindowParameter = "rg_verge_window";
    private static readonly StringName WindowName = WindowParameter;
    public const int Texels = SceneConstants.VergeTexels;
    public const float MaxMeters = SceneConstants.VergeMaxMeters, WindowMeters = SceneConstants.VergeWindowMeters;

    private readonly byte[] _bytes = new byte[Texels * Texels];
    private readonly Image _image = Image.CreateEmpty(Texels, Texels, false, Image.Format.R8);
    private readonly ImageTexture _texture;
    private uint _revision;
    private System.Numerics.Vector2 _origin;

    internal VergeField()
    {
        _image.Fill(new Color(1f, 1f, 1f));
        _texture = ImageTexture.CreateFromImage(_image);
        RenderingServer.GlobalShaderParameterSet(TextureParameter, _texture);
    }

    /// <summary>Appelé à chaque image : copie la carte quand l'hôte en publie une nouvelle ; sans carte, la précédente reste.</summary>
    internal void Present(IHostBuffers buffers)
    {
        uint revision = buffers.VergeRevision;
        System.Numerics.Vector2 origin = buffers.VergeOriginMeters;
        if (revision == _revision && origin == _origin) return;
        _revision = revision;
        _origin = origin;
        ReadOnlySpan<byte> map = buffers.VergeMap;
        if (map.Length != _bytes.Length) return;
        map.CopyTo(_bytes);
        _image.SetData(Texels, Texels, false, Image.Format.R8, _bytes);
        _texture.Update(_image);
        RenderingServer.GlobalShaderParameterSet(WindowName, new Vector4(origin.X, origin.Y, WindowMeters, MaxMeters));
    }

    /// <summary>Remet la fenêtre à zéro : les autres circuits ne voient aucun bord de piste.</summary>
    internal void Release() => RenderingServer.GlobalShaderParameterSet(WindowName, Vector4.Zero);
}
