using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;
using Godot;
using RacingGame.Host.Presentation;
using NQuaternion = System.Numerics.Quaternion;
using NVector2 = System.Numerics.Vector2;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Water on the windscreen: advances a <see cref="IWindscreenWater"/> at the presentation time (the wipers' angles come from
/// <see cref="VehicleWiper"/>) and feeds <c>WindscreenGlass.gdshader</c>, the material overlay of the glass mesh
/// (<c>visual.nodes.windshield</c>). The overlay is removed while the glass is dry, so a dry session pays nothing.
/// The exterior view has no drops on the lens.
/// </summary>
internal sealed class WindscreenRain : IVehicleVisualExtension
{
    private const string ShaderPath = "res://Vehicle/WindscreenGlass.gdshader";
    private const int MaxBlades = 4, TexW = 2048;
    private const double DryVolumeM3 = 1e-9;
    private static readonly StringName UniformModelFromMesh = "model_from_mesh", UniformDropTex = "drop_tex", UniformFilmTex = "film_tex",
        UniformGlassOrigin = "glass_origin", UniformGlassX = "glass_x", UniformGlassY = "glass_y", UniformGlassSize = "glass_size",
        UniformDropTexel = "drop_texel", UniformDropTexelMm = "drop_texel_mm";
    private static Shader? s_shader;

    private readonly List<(MeshInstance3D Glass, ShaderMaterial Material)> _panes;
    private readonly VehicleWiper? _wiper;
    private readonly IWindscreenWater _water;
    private readonly WindscreenDropRaster _raster;
    private readonly int _blades, _sectors;
    private readonly float[] _bladeAngle = new float[MaxBlades], _noAngles = [0f];
    private bool _overlayDisabled, _overlayOn;
    private readonly WindscreenGlass _glass;
    private Vector3 _glassOrigin, _glassY;

    /// <summary>Rain rate received by the glass (mm/h), set by the owner of the weather before each presentation.</summary>
    internal float RainRateMmPerH { get; set; }

    /// <summary>Spray received by the glass (kg/m²/s, 1 kg/m² = 1 mm), set by the owner of the spray before each presentation.</summary>
    internal float SprayKgPerM2PerS { get; set; }

    private WindscreenRain(List<(MeshInstance3D, ShaderMaterial)> panes, VehicleWiper? wiper, WindscreenWaterSpecs specs, WindscreenGlass glass,
        WindscreenDropSpecs dropSpecs, Node3D model)
    {
        _panes = panes;
        _wiper = wiper;
        _glass = glass;
        _blades = Math.Clamp(wiper?.BladeCount ?? 0, 0, MaxBlades);
        _sectors = specs.SectorsPerBlade;
        _water = ClientHost.Presentation.CreateWindscreenWater(specs, Math.Max(_blades, 1), glass, dropSpecs);
        _raster = new WindscreenDropRaster(model, glass.WidthMeters, glass.HeightMeters, dropSpecs.Capacity, TexW, dropSpecs.FilmCellsX, dropSpecs.FilmCellsY);
    }

    /// <summary>Wind in the world frame (ISO, m/s); zero until the weather provides one.</summary>
    internal NVector3 WindWorldMps { get; set; }

    /// <summary>Null when the vehicle declares no <c>visual.nodes.windshield</c> or the node holds no mesh (the path may name a node with mesh children).</summary>
    internal static WindscreenRain? Create(Node3D model, string? windshieldPath, VehicleWiper? wiper)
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
        WindscreenWaterSpecs specs = new() { InclinationRad = MathF.Atan2(bounds.Size.Y, bounds.Size.Z) };
        if (specs.SectorsPerBlade * MaxBlades > 128) return null;
        int blades = Math.Clamp(wiper?.BladeCount ?? 0, 0, MaxBlades);
        WindscreenBladeGeometry[] geometry = new WindscreenBladeGeometry[blades];
        for (int i = 0; i < blades; i++)
        {
            // Angle 0 of the zone is the modelled pose of the arm, not the marker's +Z: the two differ when a blade is modelled parked across the glass.
            Vector3 pivot = wiper!.PivotInModel(i).Origin;
            NVector2 p = ToGlass(pivot), q0 = ToGlass(pivot + wiper.ArmDirection(i, 0f)), q1 = ToGlass(pivot + wiper.ArmDirection(i, 0.1f));
            NVector2 zero = NVector2.Normalize(q0 - p), toQ1 = q1 - p;
            float outer = wiper.RadiusMeters(i);
            geometry[i] = new WindscreenBladeGeometry(p, zero, zero.X * toQ1.Y - zero.Y * toQ1.X >= 0f ? 1f : -1f, 0.25f * outer, outer);
        }
        WindscreenGlass glass = new() { WidthMeters = width, HeightMeters = height, InclinationRad = specs.InclinationRad, Blades = geometry };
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
        WindscreenRain rain = new(panes, wiper, specs, glass, new WindscreenDropSpecs(), model) { _glassOrigin = origin, _glassY = ey };
        foreach ((_, ShaderMaterial material) in panes)
        {
            material.SetShaderParameter(UniformDropTex, rain._raster.DropTexture);
            material.SetShaderParameter(UniformFilmTex, rain._raster.FilmTexture);
            material.SetShaderParameter(UniformDropTexel, rain._raster.TexelSize);
            material.SetShaderParameter(UniformDropTexelMm, rain._raster.TexelMillimeters);
        }
        return rain;

        NVector2 ToGlass(Vector3 point)
        {
            Vector3 d = point - origin;
            return new NVector2(d.Dot(ex), d.Dot(ey));
        }
    }

    /// <summary>Coverage (0..1) of a sector as the analytic model computes it; for tools/godot/verify_rain_render.gd.</summary>
    internal float ModelCoverage(int blade, int sector) => _water.Coverage(blade)[sector];
    internal float ModelUnswept => _water.UnsweptCoverage;
    internal int Sectors => _sectors;
    internal int BladeCount => _blades;
    internal bool OverlayActive => _overlayOn;
    internal Rid HeightMapViewport => _raster.ViewportRid;
    internal int DropCount => _water.Drops.Count;
    internal int RenderedDrops => _raster.InstanceCount;
    internal double FilmVolume => _water.Drops.FilmVolume();

    /// <summary>
    /// Verification API: angle (rad) in the glass frame between the zero direction of the zone wiped by <paramref name="blade"/> and the direction
    /// from its pivot to <paramref name="modelPoint"/> (model frame).
    /// </summary>
    internal float ZoneErrorRad(int blade, Vector3 modelPoint)
    {
        WindscreenBladeGeometry geometry = _glass.Blades[blade];
        Vector3 d = modelPoint - _glassOrigin;
        NVector2 toPoint = new NVector2(d.X, d.Dot(_glassY)) - geometry.PivotGlassMeters, zero = geometry.ZeroDirectionGlass;
        return MathF.Abs(MathF.Atan2(zero.X * toPoint.Y - zero.Y * toPoint.X, NVector2.Dot(zero, toPoint)));
    }

    /// <summary>Verification API: removes the glass overlay and stops the height map (false), or restores them as the wetness dictates (true).</summary>
    internal void SetOverlayForVerification(bool enabled)
    {
        _overlayDisabled = !enabled;
        Apply(IsWet());
    }

    public void Reset()
    {
        _water.Reset();
        Apply(false);
    }

    void IVehicleVisualExtension.Present(in VehiclePresentContext context)
    {
        NQuaternion inverse = NQuaternion.Inverse(context.View.Dynamics.Hub.OrientationIso);
        // Air velocity relative to the vehicle, body frame (X forward): the opposite of the motion plus the wind, in the body frame.
        NVector3 air = -context.Motion.Velocity + NVector3.Transform(WindWorldMps, inverse);
        NVector3 specificForce = context.Motion.IsValid ? context.Motion.SpecificForce : new NVector3(0f, 0f, 9.80665f);
        Step(context.DeltaSeconds, in air, in specificForce);
    }

    /// <summary>Advances the water by <paramref name="dt"/> with the current blade angles and specific force, then feeds the height map and the film.</summary>
    internal void Step(float dt, in NVector3 air, in NVector3 specificForce)
    {
        (float lo, float hi) = _wiper?.SweepRangeRad() ?? (0f, 1f);
        ReadOnlySpan<float> angles = _wiper is null ? new ReadOnlySpan<float>(_noAngles) : _wiper.DisplayAnglesRad;
        for (int i = 0; i < MaxBlades; i++) _bladeAngle[i] = i < _blades && i < angles.Length ? angles[i] : 0f;
        _water.Step(dt, RainRateMmPerH, in air, in specificForce, angles, lo, hi, SprayKgPerM2PerS);
        bool wet = IsWet();
        Apply(wet);
        if (wet && !_overlayDisabled) _raster.Upload(_water.Drops);
    }

    private bool IsWet() => _water.Drops.Count > 0 || _water.Drops.FilmVolume() >= DryVolumeM3;

    /// <summary>The overlay is on and the height map renders only while the glass is wet (and not disabled for verification).</summary>
    private void Apply(bool wet)
    {
        bool on = wet && !_overlayDisabled;
        _raster.SetActive(on);
        if (on == _overlayOn) return;
        _overlayOn = on;
        foreach ((MeshInstance3D glass, ShaderMaterial material) in _panes) glass.MaterialOverlay = on ? material : null;
    }
}
