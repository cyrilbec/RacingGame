using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Herbe écrasée et ornières : les textures sont calculées par l'hôte (<see cref="HostBuffers.GrassDamage"/> et
/// <see cref="HostBuffers.SoilRuts"/>) et relues quand leur révision change. Ce nœud publie les deux fenêtres de 40,96 m aux shaders
/// (uniformes globaux <c>rg_grass_damage</c>, <c>rg_grass_damage_window</c>, <c>rg_soil_ruts</c> et <c>rg_soil_ruts_window</c>, lus par le sol
/// et les brins). Herbe : quatre octets par texel (couchée, arrachée, direction X et Z, 128 = 0). Ornières : un octet, 191 = sol intact.
/// </summary>
internal sealed class GroundFieldTextures
{
    public const string GrassTexture = "rg_grass_damage", GrassWindow = "rg_grass_damage_window";
    public const string RutTexture = "rg_soil_ruts", RutWindow = "rg_soil_ruts_window";
    private const float GrassTexelMeters = 0.08f, RutTexelMeters = 0.04f;

    private readonly byte[] _grassBytes = new byte[HostBuffers.GroundFieldTexels * HostBuffers.GroundFieldTexels * 4];
    private readonly byte[] _rutBytes = new byte[HostBuffers.SoilRutTexels * HostBuffers.SoilRutTexels];
    private readonly Image _grassImage, _rutImage;
    private readonly ImageTexture _grassTexture, _rutTexture;
    private uint _grassRevision, _rutRevision;

    public GroundFieldTextures()
    {
        _grassImage = Image.CreateFromData(HostBuffers.GroundFieldTexels, HostBuffers.GroundFieldTexels, false, Image.Format.Rgba8, _grassBytes);
        _rutImage = Image.CreateFromData(HostBuffers.SoilRutTexels, HostBuffers.SoilRutTexels, false, Image.Format.R8, _rutBytes);
        _grassTexture = ImageTexture.CreateFromImage(_grassImage);
        _rutTexture = ImageTexture.CreateFromImage(_rutImage);
        RenderingServer.GlobalShaderParameterSet(GrassTexture, _grassTexture);
        RenderingServer.GlobalShaderParameterSet(RutTexture, _rutTexture);
    }

    /// <summary>Relit les textures de l'hôte quand une révision change ; à appeler après <see cref="GameHost.Tick"/>.</summary>
    public void Present(in FrameView view, HostBuffers buffers)
    {
        ref readonly EffectsView fx = ref view.Effects;
        bool grass = fx.GrassDamageRevision != _grassRevision, ruts = fx.SoilRutRevision != _rutRevision;
        if (!grass && !ruts) return;
        System.Numerics.Vector2 origin = fx.GroundFieldOriginMeters;
        if (grass && buffers.GrassDamage.Length == _grassBytes.Length)
        {
            buffers.GrassDamage.CopyTo(_grassBytes);
            _grassImage.SetData(HostBuffers.GroundFieldTexels, HostBuffers.GroundFieldTexels, false, Image.Format.Rgba8, _grassBytes);
            _grassTexture.Update(_grassImage);
        }
        if (ruts && buffers.SoilRuts.Length == _rutBytes.Length)
        {
            buffers.SoilRuts.CopyTo(_rutBytes);
            _rutImage.SetData(HostBuffers.SoilRutTexels, HostBuffers.SoilRutTexels, false, Image.Format.R8, _rutBytes);
            _rutTexture.Update(_rutImage);
        }
        _grassRevision = fx.GrassDamageRevision;
        _rutRevision = fx.SoilRutRevision;
        RenderingServer.GlobalShaderParameterSet(GrassWindow,
            new Vector4(origin.X, origin.Y, HostBuffers.GroundFieldTexels * GrassTexelMeters, GrassTexelMeters));
        RenderingServer.GlobalShaderParameterSet(RutWindow,
            new Vector4(origin.X, origin.Y, HostBuffers.SoilRutTexels * RutTexelMeters, RutTexelMeters));
    }
}
