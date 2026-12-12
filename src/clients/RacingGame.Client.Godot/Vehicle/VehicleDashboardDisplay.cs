using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// The dashboard screen of a model: a <see cref="DashboardScreen"/> drawn in a <see cref="SubViewport"/> and shown on
/// the meshes below the configured node, through an unshaded material that maps the mesh UV rectangle to the picture.
/// Nothing here is specific to a model; the node, the UV rectangle, the pages and their elements come from vehicle.json.
/// </summary>
internal sealed partial class VehicleDashboardDisplay : Node
{
    private static readonly Shader ScreenShader = new()
    {
        Code = """
            shader_type spatial;
            render_mode unshaded, cull_disabled, shadows_disabled;
            uniform sampler2D screen_texture : source_color, filter_linear;
            uniform vec2 uv_origin;
            uniform vec2 uv_size;
            uniform bool uv_transposed = false;
            uniform float emissive_scale = 1.0;
            void fragment() {
                vec2 uv = uv_transposed ? UV.yx : UV;
                vec2 p = (uv - uv_origin) / uv_size;
                if (p.x < 0.0 || p.x > 1.0 || p.y < 0.0 || p.y > 1.0) { ALBEDO = vec3(0.0); }
                else { ALBEDO = texture(screen_texture, p).rgb * emissive_scale; }
            }
            """
    };

    private readonly SubViewport _viewport;
    private readonly DashboardScreen _screen;
    private bool _active = true;
    private readonly List<ShaderMaterial> _materials;
    private float _emissiveScale = 1f;

    private VehicleDashboardDisplay(SubViewport viewport, DashboardScreen screen, int surfaces, IReadOnlyList<string> pages, List<ShaderMaterial> materials)
    {
        _materials = materials;
        _viewport = viewport;
        _screen = screen;
        SurfaceCount = surfaces;
        Pages = pages;
        AddChild(viewport);
    }

    /// <summary>Surfaces of the model that now show the screen; 0 means the configured node was not found.</summary>
    public int SurfaceCount { get; }
    public IReadOnlyList<string> Pages { get; }
    public string CurrentPage => _screen.CurrentPage;
    public ViewportTexture Texture => _viewport.GetTexture();

    /// <param name="lapTimer">Second écran (<c>LapTimerDisplay</c>) : page publiée dans <c>LapTimerPage</c>.</param>
    public static VehicleDashboardDisplay? Create(Node3D model, DashboardDisplayInfo? configuration, bool lapTimer, string? packageDirectory)
    {
        if (configuration is null) return null;
        Node3D? node = model.GetNodeOrNull<Node3D>(configuration.Node);
        if (node is null) return null;
        SubViewport viewport = new()
        {
            Size = new Vector2I(configuration.WidthPixels, configuration.HeightPixels),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            Disable3D = true,
            TransparentBg = false
        };
        DashboardScreen screen = new(configuration, lapTimer, packageDirectory);
        screen.Position = Vector2.Zero;
        screen.Size = new Vector2(configuration.WidthPixels, configuration.HeightPixels);
        viewport.AddChild(screen);

        int surfaces = 0;
        List<ShaderMaterial> materials = [];
        IEnumerable<Node> candidates = node.FindChildren("*", nameof(MeshInstance3D), owned: false).Prepend(node);
        foreach (Node candidate in candidates)
        {
            if (candidate is not MeshInstance3D { Mesh: { } mesh } instance) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                ShaderMaterial material = new() { Shader = ScreenShader };
                material.SetShaderParameter("screen_texture", viewport.GetTexture());
                material.SetShaderParameter("uv_origin", new Vector2(configuration.UvOrigin[0], configuration.UvOrigin[1]));
                material.SetShaderParameter("uv_size", new Vector2(configuration.UvSize[0], configuration.UvSize[1]));
                material.SetShaderParameter("uv_transposed", configuration.UvTransposed);
                instance.SetSurfaceOverrideMaterial(surface, material);
                materials.Add(material);
                surfaces++;
            }
        }
        return new VehicleDashboardDisplay(viewport, screen, surfaces, configuration.Pages, materials);
    }

    /// <summary>The screen is only drawn while it can be seen (interior view); a hidden screen costs nothing.</summary>
    public void Present(in DashboardScreenView screen, double clock, bool visible)
    {
        if (visible != _active)
        {
            _active = visible;
            _viewport.RenderTargetUpdateMode = visible ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        }
        if (visible) _screen.Present(in screen, clock);
    }

    /// <summary>Night gain of the unshaded screen (EmissiveScale x nightDim); 1 in daytime.</summary>
    public void SetEmissiveScale(float scale)
    {
        if (scale == _emissiveScale) return;
        _emissiveScale = scale;
        foreach (ShaderMaterial material in _materials) material.SetShaderParameter("emissive_scale", scale);
    }

    public void SetPage(int index) => _screen.SetPage(index);
    public bool ShowPage(string page) => _screen.ShowPage(page);
    public void Notify(string text, double clock) => _screen.Notify(text, clock);
}
