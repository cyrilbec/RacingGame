using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Herbe écrasée et ornières : les textures sont calculées par l'hôte (<see cref="IHostBuffers.GrassDamage"/> et
/// <see cref="IHostBuffers.SoilRuts"/>) et relues quand leur révision change. Ce nœud publie les deux fenêtres de 40,96 m aux shaders
/// (uniformes globaux <c>rg_grass_damage</c>, <c>rg_grass_damage_window</c>, <c>rg_soil_ruts</c> et <c>rg_soil_ruts_window</c>, lus par le sol
/// et les brins). Herbe : quatre octets par texel (couchée, arrachée, direction X et Z, 128 = 0). Ornières : un octet, 191 = sol intact.
/// </summary>
internal sealed class GroundFieldTextures
{
    public const string GrassTexture = "rg_grass_damage", GrassWindow = "rg_grass_damage_window";
    public const string RutTexture = "rg_soil_ruts", RutWindow = "rg_soil_ruts_window";
    private static readonly StringName GrassWindowName = GrassWindow, RutWindowName = RutWindow;
    private const float GrassTexelMeters = SceneConstants.GrassTexelMeters, RutTexelMeters = SceneConstants.RutTexelMeters;

    private readonly byte[] _grassBytes = new byte[HostBufferLimits.GroundFieldTexels * HostBufferLimits.GroundFieldTexels * 4];
    private readonly byte[] _rutBytes = new byte[HostBufferLimits.SoilRutTexels * HostBufferLimits.SoilRutTexels];
    private readonly Image _grassImage, _rutImage;
    private readonly ImageTexture _grassTexture, _rutTexture;
    private uint _grassRevision, _rutRevision;

    public GroundFieldTextures()
    {
        _grassImage = Image.CreateFromData(HostBufferLimits.GroundFieldTexels, HostBufferLimits.GroundFieldTexels, false, Image.Format.Rgba8, _grassBytes);
        _rutImage = Image.CreateFromData(HostBufferLimits.SoilRutTexels, HostBufferLimits.SoilRutTexels, false, Image.Format.R8, _rutBytes);
        _grassTexture = ImageTexture.CreateFromImage(_grassImage);
        _rutTexture = ImageTexture.CreateFromImage(_rutImage);
        RenderingServer.GlobalShaderParameterSet(GrassTexture, _grassTexture);
        RenderingServer.GlobalShaderParameterSet(RutTexture, _rutTexture);
    }

    /// <summary>Relit les textures de l'hôte quand une révision change ; à appeler après <see cref="IGameSession.Tick"/>.</summary>
    public void Present(in FrameView view, IHostBuffers buffers)
    {
        ref readonly EffectsView fx = ref view.Effects;
        bool grass = fx.GrassDamageRevision != _grassRevision, ruts = fx.SoilRutRevision != _rutRevision;
        if (!grass && !ruts) return;
        System.Numerics.Vector2 origin = fx.GroundFieldOriginMeters;
        if (grass && buffers.GrassDamage.Length == _grassBytes.Length)
        {
            buffers.GrassDamage.CopyTo(_grassBytes);
            _grassImage.SetData(HostBufferLimits.GroundFieldTexels, HostBufferLimits.GroundFieldTexels, false, Image.Format.Rgba8, _grassBytes);
            _grassTexture.Update(_grassImage);
        }
        if (ruts && buffers.SoilRuts.Length == _rutBytes.Length)
        {
            buffers.SoilRuts.CopyTo(_rutBytes);
            _rutImage.SetData(HostBufferLimits.SoilRutTexels, HostBufferLimits.SoilRutTexels, false, Image.Format.R8, _rutBytes);
            _rutTexture.Update(_rutImage);
        }
        _grassRevision = fx.GrassDamageRevision;
        _rutRevision = fx.SoilRutRevision;
        RenderingServer.GlobalShaderParameterSet(GrassWindowName,
            new Vector4(origin.X, origin.Y, HostBufferLimits.GroundFieldTexels * GrassTexelMeters, GrassTexelMeters));
        RenderingServer.GlobalShaderParameterSet(RutWindowName,
            new Vector4(origin.X, origin.Y, HostBufferLimits.SoilRutTexels * RutTexelMeters, RutTexelMeters));
    }
}
