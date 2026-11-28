using Godot;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Vehicle;

/// <summary>
/// Water on the windscreen: advances a <see cref="WindscreenWater"/> at the presentation time (the wipers' angles come from
/// <see cref="VehicleWiper"/>) and feeds <c>WindscreenRain.gdshader</c>, the material overlay of the glass mesh
/// (<c>visual.nodes.windshield</c>). The overlay is removed while the glass is dry, so a dry session pays nothing.
/// The exterior view has no drops on the lens.
/// </summary>
internal sealed class WindscreenRain : IVehicleVisualExtension
{
    private const string ShaderPath = "res://Vehicle/WindscreenRain.gdshader";
    private const int MaxBlades = 4;
    private const float DryEpsilon = 1e-4f;
    private static readonly StringName UniformModelFromMesh = "model_from_mesh", UniformRows = "blade_rows", UniformRadius = "blade_radius",
        UniformBlades = "blade_count", UniformSectors = "sectors", UniformCoverage = "coverage", UniformMin = "sweep_min", UniformMax = "sweep_max",
        UniformUnswept = "unswept", UniformFlow = "flow", UniformTime = "time_s", UniformSlope = "slope_dir";
    private static Shader? s_shader;

    private readonly List<(MeshInstance3D Glass, ShaderMaterial Material)> _panes;
    private readonly VehicleWiper? _wiper;
    private readonly WindscreenWater _water;
    private readonly int _blades, _sectors;
    private readonly float[] _coverage, _noAngles = [0f];
    private readonly Vector4[] _rows = new Vector4[2 * MaxBlades];
    private readonly float[] _radius = new float[MaxBlades];
    private float _time;
    private bool _wasDry = true;

    /// <summary>Rain rate received by the glass (mm/h), set by the owner of the weather before each presentation.</summary>
    internal float RainRateMmPerH { get; set; }

    private WindscreenRain(List<(MeshInstance3D, ShaderMaterial)> panes, VehicleWiper? wiper, WindscreenWaterSpecs specs)
    {
        _panes = panes;
        _wiper = wiper;
        _blades = Math.Clamp(wiper?.BladeCount ?? 0, 0, MaxBlades);
        _sectors = specs.SectorsPerBlade;
        _water = new WindscreenWater(specs, Math.Max(_blades, 1));
        _coverage = new float[MaxBlades * _sectors];
    }

    /// <summary>Null when the vehicle declares no <c>visual.nodes.windshield</c> or the node holds no mesh (the path may name a node with mesh children).</summary>
    internal static WindscreenRain? Create(Node3D model, string? windshieldPath, VehicleWiper? wiper)
    {
        if (windshieldPath is null || model.GetNodeOrNull<Node3D>(windshieldPath) is not { } root) return null;
        WindscreenWaterSpecs specs = new();
        if (specs.SectorsPerBlade * MaxBlades > 128) return null;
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
        // The glass climbs from its low front edge (-Z) to its high rear edge (+Z): the drops run along that slope.
        Vector3 slope = new(0f, bounds.Size.Y, bounds.Size.Z);
        Vector3 slopeDirection = slope.LengthSquared() > 1e-8f ? slope.Normalized() : Vector3.Up;
        List<(MeshInstance3D, ShaderMaterial)> panes = [];
        foreach (MeshInstance3D mesh in meshes)
        {
            ShaderMaterial material = new() { Shader = s_shader };
            material.SetShaderParameter(UniformModelFromMesh, new Projection(worldToModel * mesh.GlobalTransform));
            material.SetShaderParameter(UniformSlope, slopeDirection);
            material.SetShaderParameter(UniformSectors, specs.SectorsPerBlade);
            panes.Add((mesh, material));
        }
        WindscreenRain rain = new(panes, wiper, specs);
        rain.ConfigureBlades();
        return rain;
    }

    private void ConfigureBlades()
    {
        for (int i = 0; i < _blades; i++)
        {
            // theta = atan2(x, z) in the blade frame: the arm yaws about the glass normal (+Y), so a parked arm along +Z is theta 0.
            Transform3D toBlade = _wiper!.PivotInModel(i).AffineInverse();
            _rows[2 * i] = new Vector4(toBlade.Basis.Row0.X, toBlade.Basis.Row0.Y, toBlade.Basis.Row0.Z, toBlade.Origin.X);
            _rows[2 * i + 1] = new Vector4(toBlade.Basis.Row2.X, toBlade.Basis.Row2.Y, toBlade.Basis.Row2.Z, toBlade.Origin.Z);
            _radius[i] = _wiper.RadiusMeters(i);
        }
        foreach ((_, ShaderMaterial material) in _panes)
        {
            material.SetShaderParameter(UniformRows, _rows);
            material.SetShaderParameter(UniformRadius, _radius);
            material.SetShaderParameter(UniformBlades, _blades);
        }
    }

    /// <summary>Coverage (0..1) of a sector as the shader reads it; for tools/verify_rain_render.gd.</summary>
    internal float ShaderCoverage(int blade, int sector) =>
        _panes[0].Material.GetShaderParameter(UniformCoverage).As<float[]>() is { } values ? values[blade * _sectors + sector] : 0f;

    internal float ShaderUnswept => (float)_panes[0].Material.GetShaderParameter(UniformUnswept);
    internal float ModelCoverage(int blade, int sector) => _water.Coverage(blade)[sector];
    internal float ModelUnswept => _water.UnsweptCoverage;
    internal int Sectors => _sectors;
    internal int BladeCount => _blades;
    internal bool OverlayActive => _panes.All(pane => pane.Glass.MaterialOverlay == pane.Material);

    public void Reset()
    {
        _water.Reset();
        _time = 0f;
        Push();
    }

    void IVehicleVisualExtension.Present(in VehiclePresentContext context)
    {
        VehicleState state = context.Frame.State;
        // Air velocity relative to the vehicle, body frame (X forward): the opposite of the body velocity in its own frame.
        NVector3 air = -NVector3.Transform(state.LinearVelocityMps, NQuaternion.Inverse(state.Orientation));
        Step(context.DeltaSeconds, in air);
    }

    /// <summary>Advances the water by <paramref name="dt"/> with the current blade angles, then feeds the shader.</summary>
    internal void Step(float dt, in NVector3 air)
    {
        (float lo, float hi) = _wiper?.SweepRangeRad() ?? (0f, 1f);
        ReadOnlySpan<float> angles = _wiper is null ? new ReadOnlySpan<float>(_noAngles) : _wiper.DisplayAnglesRad;
        _water.Step(dt, RainRateMmPerH, in air, angles, lo, hi, 0f);
        _time += dt;
        Push();
    }

    private void Push()
    {
        float unswept = _water.UnsweptCoverage;
        float peak = unswept;
        for (int b = 0; b < _blades; b++)
        {
            ReadOnlySpan<float> sectors = _water.Coverage(b);
            for (int s = 0; s < _sectors; s++)
            {
                _coverage[b * _sectors + s] = sectors[s];
                peak = MathF.Max(peak, sectors[s]);
            }
        }
        bool dry = peak < DryEpsilon;
        if (dry)
        {
            // One last push when the glass has just dried, so the shader never keeps a stale value.
            if (_wasDry) return;
            Array.Clear(_coverage);
            foreach ((MeshInstance3D glass, _) in _panes) glass.MaterialOverlay = null;
        }
        else if (!OverlayActive)
        {
            foreach ((MeshInstance3D glass, ShaderMaterial material) in _panes) glass.MaterialOverlay = material;
        }
        _wasDry = dry;
        (float lo, float hi) = _wiper?.SweepRangeRad() ?? (0f, 1f);
        float flow = _water.FlowDirectionGlass.Y;
        foreach ((_, ShaderMaterial material) in _panes)
        {
            material.SetShaderParameter(UniformCoverage, _coverage);
            material.SetShaderParameter(UniformUnswept, unswept);
            material.SetShaderParameter(UniformMin, lo);
            material.SetShaderParameter(UniformMax, hi);
            material.SetShaderParameter(UniformFlow, flow);
            material.SetShaderParameter(UniformTime, _time);
        }
    }
}
