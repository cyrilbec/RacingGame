using RacingGame.Host;
using Godot;
using NVector2 = System.Numerics.Vector2;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Water on the windscreen: simulated by the host from the glass this class measures on the model (<see cref="Frame"/>, sent once by
/// <c>IHostCommands.SetWindscreen</c>); the published drops and film (<see cref="IWindscreenBuffer"/>) feed
/// <c>WindscreenGlass.gdshader</c>, the material overlay of the glass mesh (<c>visual.nodes.windshield</c>). The overlay is removed while
/// the glass is dry, so a dry session pays nothing. The exterior view has no drops on the lens.
/// </summary>
internal sealed class WindscreenRain : IVehicleVisualExtension
{
    private const string ShaderPath = "res://Vehicle/WindscreenGlass.gdshader";
    private const int MaxBlades = 4, MaxDrops = 4096, TexW = 2048;
    private static readonly StringName UniformModelFromMesh = "model_from_mesh", UniformDropTex = "drop_tex", UniformFilmTex = "film_tex",
        UniformGlassOrigin = "glass_origin", UniformGlassX = "glass_x", UniformGlassY = "glass_y", UniformGlassSize = "glass_size",
        UniformDropTexel = "drop_texel", UniformDropTexelMm = "drop_texel_mm";
    private static Shader? s_shader;

    private readonly List<(MeshInstance3D Glass, ShaderMaterial Material)> _panes;
    private readonly Func<IWindscreenBuffer?> _water;
    private readonly Node3D _model;
    private WindscreenDropRaster? _raster;
    private bool _overlayDisabled, _overlayOn, _wet;
    private Vector3 _glassOrigin, _glassY;

    /// <summary>The glass and the wiped zones measured on the model, for the host.</summary>
    internal WindscreenFrame Frame { get; }

    private WindscreenRain(List<(MeshInstance3D, ShaderMaterial)> panes, WindscreenFrame frame, Func<IWindscreenBuffer?> water, Node3D model)
    {
        _panes = panes;
        Frame = frame;
        _water = water;
        _model = model;
    }

    /// <summary>Null when the vehicle declares no <c>visual.nodes.windshield</c> or the node holds no mesh (the path may name a node with mesh children).</summary>
    internal static WindscreenRain? Create(Node3D model, string? windshieldPath, VehicleWiper? wiper, Func<IWindscreenBuffer?> water)
    {
        if (windshieldPath is null || model.GetNodeOrNull<Node3D>(windshieldPath) is not { } root) return null;
        List<MeshInstance3D> meshes = [.. root.FindChildren("*", nameof(MeshInstance3D), owned: false).Prepend(root).OfType<MeshInstance3D>().Where(mesh => mesh.Mesh is not null)];
        if (meshes.Count == 0) return null;
        s_shader ??= GD.Load<Shader>(ShaderPath);
        Transform3D worldToModel = model.GlobalTransform.AffineInverse();
        Aabb bounds = default;
        for (int i = 0; i < meshes.Count; i++)
        {
            Aabb box = (worldToModel * meshes[i].GlobalTransform) * meshes[i].GetAabb();
            bounds = i == 0 ? box : bounds.Merge(box);
        }
        // Glass frame: origin O, x along +X of the model, y up the slope from the low front edge (-Z) to the high rear edge (+Z).
        Vector3 slope = new(0f, bounds.Size.Y, bounds.Size.Z);
        float width = bounds.Size.X, height = slope.Length();
        if (width < 1e-4f || height < 1e-4f) return null;
        Vector3 origin = bounds.Position, ex = Vector3.Right, ey = slope / height;
        float inclination = MathF.Atan2(bounds.Size.Y, bounds.Size.Z);
        int blades = Math.Clamp(wiper?.BladeCount ?? 0, 0, MaxBlades);
        WindscreenBladeFrame[] zones = new WindscreenBladeFrame[blades];
        for (int i = 0; i < blades; i++)
        {
            // Angle 0 of the zone is the modelled pose of the arm, not the marker's +Z: the two differ when a blade is modelled parked across the glass.
            Vector3 pivot = wiper!.PivotInModel(i).Origin;
            NVector2 p = ToGlass(pivot), q0 = ToGlass(pivot + wiper.ArmDirection(i, 0f)), q1 = ToGlass(pivot + wiper.ArmDirection(i, 0.1f));
            NVector2 zero = NVector2.Normalize(q0 - p), toQ1 = q1 - p;
            zones[i] = new WindscreenBladeFrame(p, zero, zero.X * toQ1.Y - zero.Y * toQ1.X >= 0f ? 1f : -1f);
        }
        List<(MeshInstance3D, ShaderMaterial)> panes = [];
        foreach (MeshInstance3D mesh in meshes)
        {
            ShaderMaterial material = new() { Shader = s_shader };
            material.SetShaderParameter(UniformModelFromMesh, new Projection(worldToModel * mesh.GlobalTransform));
            material.SetShaderParameter(UniformGlassOrigin, origin);
            material.SetShaderParameter(UniformGlassX, ex);
            material.SetShaderParameter(UniformGlassY, ey);
            material.SetShaderParameter(UniformGlassSize, new Vector2(width, height));
            panes.Add((mesh, material));
        }
        return new WindscreenRain(panes, new WindscreenFrame(width, height, inclination, zones), water, model) { _glassOrigin = origin, _glassY = ey };

        NVector2 ToGlass(Vector3 point)
        {
            Vector3 d = point - origin;
            return new NVector2(d.Dot(ex), d.Dot(ey));
        }
    }

    internal bool OverlayActive => _overlayOn;
    internal Rid HeightMapViewport => _raster?.ViewportRid ?? default;
    internal int RenderedDrops => _raster?.InstanceCount ?? 0;

    /// <summary>
    /// Verification API: angle (rad) in the glass frame between the zero direction of the zone wiped by <paramref name="blade"/> and the direction
    /// from its pivot to <paramref name="modelPoint"/> (model frame).
    /// </summary>
    internal float ZoneErrorRad(int blade, Vector3 modelPoint)
    {
        WindscreenBladeFrame zone = Frame.Blades[blade];
        Vector3 d = modelPoint - _glassOrigin;
        NVector2 toPoint = new NVector2(d.X, d.Dot(_glassY)) - zone.PivotGlassMeters, zero = zone.ZeroDirectionGlass;
        return MathF.Abs(MathF.Atan2(zero.X * toPoint.Y - zero.Y * toPoint.X, NVector2.Dot(zero, toPoint)));
    }

    /// <summary>Verification API: removes the glass overlay and stops the height map (false), or restores them as the wetness dictates (true).</summary>
    internal void SetOverlayForVerification(bool enabled)
    {
        _overlayDisabled = !enabled;
        Apply(_wet);
    }

    public void Reset()
    {
        _wet = false;
        Apply(false);
    }

    void IVehicleVisualExtension.Present(in VehiclePresentContext context) => Show(_water());

    /// <summary>Shows the water the host published: overlay while the glass is wet, drops and film into the textures.</summary>
    internal void Show(IWindscreenBuffer? water)
    {
        if (water is null) return;
        if (_raster is null) Attach(water);
        _wet = water.Wet;
        Apply(_wet);
        if (_wet && !_overlayDisabled) _raster!.Upload(water);
    }

    /// <summary>The textures take the size of the film the host publishes: built at the first buffer.</summary>
    private void Attach(IWindscreenBuffer water)
    {
        _raster = new WindscreenDropRaster(_model, Frame.WidthMeters, Frame.HeightMeters, MaxDrops, TexW, water.FilmCellsX, water.FilmCellsY);
        foreach ((_, ShaderMaterial material) in _panes)
        {
            material.SetShaderParameter(UniformDropTex, _raster.DropTexture);
            material.SetShaderParameter(UniformFilmTex, _raster.FilmTexture);
            material.SetShaderParameter(UniformDropTexel, _raster.TexelSize);
            material.SetShaderParameter(UniformDropTexelMm, _raster.TexelMillimeters);
        }
    }

    /// <summary>The overlay is on and the height map renders only while the glass is wet (and not disabled for verification).</summary>
    private void Apply(bool wet)
    {
        bool on = wet && !_overlayDisabled;
        _raster?.SetActive(on);
        if (on == _overlayOn) return;
        _overlayOn = on;
        foreach ((MeshInstance3D glass, ShaderMaterial material) in _panes) glass.MaterialOverlay = on ? material : null;
    }
}
