using Godot;
using System.Runtime.InteropServices;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Vehicle;

/// <summary>
/// Draws the visual deformation of the four tires. Knows only <see cref="TireDeformationSet"/>, <see cref="TireDeformationVisualizer"/>
/// and the visual configuration: it swaps the tire materials for <c>TireDeformation.gdshader</c> and feeds its instance uniforms, in the
/// local space of each tire mesh, from the wheel frame (<c>Steering</c> node: follows steering and camber, not the spin of the wheel).
/// </summary>
internal sealed class VehicleTireDeformation : IVehicleVisualExtension
{
    private const string ShaderPath = "res://Vehicle/TireDeformation.gdshader";
    private const int Wheels = 4;
    private static readonly StringName UniformCenter = "tire_center", UniformAxle = "tire_axle", UniformForward = "tire_forward",
        UniformDown = "tire_down", UniformShape = "tire_shape", UniformGeometry = "tire_geometry", UniformControl = "tire_control";
    private static Shader? s_shader;

    private readonly TireDeformationVisualizer _visualizer;
    private readonly string?[] _paths;
    private readonly Tire?[] _tires = new Tire?[Wheels];
    private readonly TireShapeParameters[] _shapes = new TireShapeParameters[Wheels];
    private readonly Dictionary<Material, ShaderMaterial> _converted = [];
    private bool _enabled = true;

    /// <param name="settings">Gains, bounds and smoothing of <c>visual.tireDeformation</c>.</param>
    /// <param name="tirePaths">Tire node of each wheel (front-left, front-right, rear-left, rear-right), relative to the imported wheel group.</param>
    internal VehicleTireDeformation(TireDeformationVisualSettings settings, IReadOnlyList<string?> tirePaths)
    {
        _visualizer = new TireDeformationVisualizer(settings);
        _paths = [.. tirePaths];
    }

    /// <summary>Number of tire meshes currently drawn with the deformation shader.</summary>
    internal int ShadedMeshCount => _tires.Sum(tire => tire is { Active: true } ? tire.Meshes.Count : 0);

    /// <summary>Tire geometry measured on the mesh (m), or null when the wheel is not deformed.</summary>
    internal TireVisualGeometry? GeometryOf(int wheel) => _tires[wheel] is { Active: true } tire ? tire.Meters : null;

    /// <summary>
    /// Shape the tire of this wheel is drawn with (metres, radians), and its geometry measured on the mesh: what the HUD draws.
    /// False when the wheel is not deformed (deformation off, mesh missing or not measurable).
    /// </summary>
    internal bool TryGetShape(int wheel, out TireShapeParameters shape, out TireVisualGeometry geometry)
    {
        shape = _shapes[wheel];
        geometry = _tires[wheel]?.Meters ?? default;
        return _tires[wheel] is { Active: true };
    }

    /// <summary>
    /// Registers a wheel once its nodes are in place (rest pose, no spin) and prepares its tire meshes when the deformation is on.
    /// </summary>
    /// <param name="group">Imported wheel group: the tire path is relative to it.</param>
    /// <param name="steering">Wheel frame: its origin is the hub, X right, Y up, -Z forward.</param>
    internal void Attach(int wheel, Node3D group, Node3D steering, string wheelName)
    {
        _tires[wheel] = new Tire(group, steering, _paths[wheel] ?? "", wheelName);
        if (_enabled) Build(wheel, _tires[wheel]!);
    }

    /// <summary>Turns the deformation on (shader materials) or off (original materials restored).</summary>
    internal void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        _visualizer.Reset();
        Array.Clear(_shapes);
        _converted.Clear();
        for (int wheel = 0; wheel < Wheels; wheel++)
        {
            if (_tires[wheel] is not { } tire) continue;
            Restore(tire);
            if (enabled) Build(wheel, tire);
        }
    }

    internal void Reset()
    {
        _visualizer.Reset();
        Array.Clear(_shapes);
        foreach (Tire? tire in _tires)
            if (tire is { Active: true })
                foreach (MeshInstance3D mesh in tire.Meshes)
                    mesh.SetInstanceShaderParameter(UniformControl, Vector4.Zero);
    }

    void IVehicleVisualExtension.Present(in VehiclePresentContext context) =>
        Present(context.Frame.Presentation.TireDeformations, context.DeltaSeconds);

    void IVehicleVisualExtension.Reset() => Reset();

    void IVehicleVisualExtension.AttachWheel(int index, Node3D group, Node3D steering, string wheelName) =>
        Attach(index, group, steering, wheelName);

    /// <summary>Updates the uniforms of the four tires; <paramref name="published"/> null gives tires at rest.</summary>
    internal void Present(in TireDeformationSet? published, float dt)
    {
        for (int wheel = 0; wheel < Wheels; wheel++)
        {
            if (_tires[wheel] is not { Active: true } tire) continue;
            TireDeformation? tireState = published is { } set ? set[wheel] : null;
            _shapes[wheel] = _visualizer.Update(wheel, tireState, tire.Meters, dt);
            Apply(tire, _shapes[wheel]);
        }
    }

    /// <summary>Applies a deformation at once (no smoothing) and returns the uniforms of the first tire mesh; empty when the wheel is not deformed.</summary>
    internal Godot.Collections.Dictionary Force(int wheel, float radial, float lateral, float longitudinal, float inclinationRad)
    {
        if ((uint)wheel >= Wheels || _tires[wheel] is not { Active: true } tire) return [];
        TireDeformation? forced = new TireDeformation(true, radial, lateral, longitudinal, inclinationRad);
        _shapes[wheel] = _visualizer.Update(wheel, forced, tire.Meters, 0f);
        Apply(tire, _shapes[wheel]);
        if (!tire.Active) return [];
        MeshInstance3D mesh = tire.Meshes[0];
        return new Godot.Collections.Dictionary
        {
            ["meshes"] = tire.Meshes.Count,
            ["shape"] = mesh.GetInstanceShaderParameter(UniformShape),
            ["control"] = mesh.GetInstanceShaderParameter(UniformControl),
            ["geometry"] = mesh.GetInstanceShaderParameter(UniformGeometry),
            ["axle"] = mesh.GetInstanceShaderParameter(UniformAxle),
            ["down"] = mesh.GetInstanceShaderParameter(UniformDown),
            ["forward"] = mesh.GetInstanceShaderParameter(UniformForward)
        };
    }

    private void Build(int wheel, Tire tire)
    {
        Node3D? node = Resolve(tire);
        if (node is null)
        {
            GD.PushWarning($"Tire node '{tire.Path}' not found under {tire.Name}: this tire is not deformed.");
            return;
        }

        List<MeshInstance3D> meshes = [];
        if (node is MeshInstance3D own) meshes.Add(own);
        foreach (Node child in node.FindChildren("*", nameof(MeshInstance3D), owned: false))
            if (child is MeshInstance3D childMesh) meshes.Add(childMesh);

        foreach (MeshInstance3D mesh in meshes)
        {
            if (mesh.Mesh is null) continue;
            if (mesh.MaterialOverride is not null)
            {
                GD.PushWarning($"Tire mesh '{mesh.Name}' has a material override: left unchanged.");
                continue;
            }
            bool shaded = false;
            for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
            {
                if (mesh.GetActiveMaterial(surface) is not StandardMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Disabled } source)
                {
                    GD.PushWarning($"Tire mesh '{mesh.Name}' surface {surface} is not an opaque StandardMaterial3D: left unchanged.");
                    continue;
                }
                if (!_converted.TryGetValue(source, out ShaderMaterial? material))
                    _converted[source] = material = Convert(source);
                tire.Surfaces.Add((mesh, surface, mesh.GetSurfaceOverrideMaterial(surface)));
                mesh.SetSurfaceOverrideMaterial(surface, material);
                shaded = true;
            }
            if (!shaded) continue;
            mesh.ExtraCullMargin = 0.1f;
            tire.Meshes.Add(mesh);
        }
        if (tire.Meshes.Count == 0)
        {
            GD.PushWarning($"Tire node '{tire.Path}' of {tire.Name} has no opaque mesh to deform.");
            return;
        }

        List<NVector3> points = [];
        foreach (MeshInstance3D mesh in tire.Meshes) CollectPoints(mesh, tire.Steering, points);
        if (!TireVisualGeometry.TryMeasure(CollectionsMarshal.AsSpan(points), out TireVisualGeometry geometry))
        {
            GD.PushWarning($"Tire '{tire.Path}' of {tire.Name}: its geometry cannot be measured, so it is not deformed.");
            Restore(tire);
            return;
        }
        tire.Meters = geometry;
        tire.Active = true;
    }

    private static Node3D? Resolve(Tire tire) =>
        tire.Group.GetNodeOrNull<Node3D>(tire.Path) ?? tire.Group.GetNodeOrNull<Node3D>($"{tire.Name}/{tire.Path}");

    /// <summary>Vertices of the mesh in the wheel frame (a axial toward the left, f forward, d down), in metres, at the rest pose.</summary>
    private static void CollectPoints(MeshInstance3D mesh, Node3D steering, List<NVector3> points)
    {
        Transform3D toWheel = steering.GlobalTransform.AffineInverse() * mesh.GlobalTransform;
        for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
        {
            Vector3[] vertices = mesh.Mesh.SurfaceGetArrays(surface)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            foreach (Vector3 vertex in vertices)
            {
                Vector3 p = toWheel * vertex;
                points.Add(new NVector3(-p.X, -p.Z, -p.Y));
            }
        }
    }

    private static ShaderMaterial Convert(StandardMaterial3D source)
    {
        s_shader ??= GD.Load<Shader>(ShaderPath);
        ShaderMaterial material = new() { Shader = s_shader, ResourceName = $"{source.ResourceName}_Deformable" };
        material.SetShaderParameter("albedo_color", source.AlbedoColor);
        material.SetShaderParameter("albedo_texture", source.AlbedoTexture);
        material.SetShaderParameter("roughness", source.Roughness);
        material.SetShaderParameter("roughness_texture", source.RoughnessTexture);
        material.SetShaderParameter("roughness_texture_channel", source.RoughnessTextureChannel switch
        {
            BaseMaterial3D.TextureChannel.Green => new Vector4(0f, 1f, 0f, 0f),
            BaseMaterial3D.TextureChannel.Blue => new Vector4(0f, 0f, 1f, 0f),
            BaseMaterial3D.TextureChannel.Alpha => new Vector4(0f, 0f, 0f, 1f),
            BaseMaterial3D.TextureChannel.Grayscale => new Vector4(1f / 3f, 1f / 3f, 1f / 3f, 0f),
            _ => new Vector4(1f, 0f, 0f, 0f)
        });
        material.SetShaderParameter("metallic", source.Metallic);
        var normalTexture = source.NormalEnabled ? source.NormalTexture : null;
        material.SetShaderParameter("use_normal", normalTexture is not null);
        if (normalTexture is not null)
        {
            material.SetShaderParameter("normal_texture", normalTexture);
            material.SetShaderParameter("normal_scale", source.NormalScale);
        }
        material.SetShaderParameter("uv1_scale", source.Uv1Scale);
        material.SetShaderParameter("uv1_offset", source.Uv1Offset);
        return material;
    }

    /// <summary>Gives the tire its original materials back.</summary>
    private void Restore(Tire tire)
    {
        foreach (var (mesh, surface, original) in tire.Surfaces)
            if (GodotObject.IsInstanceValid(mesh)) mesh.SetSurfaceOverrideMaterial(surface, original);
        foreach (MeshInstance3D mesh in tire.Meshes)
            if (GodotObject.IsInstanceValid(mesh)) mesh.SetInstanceShaderParameter(UniformControl, Vector4.Zero);
        tire.Surfaces.Clear();
        tire.Meshes.Clear();
        tire.Active = false;
    }

    /// <summary>Converts the shape (metres) into the local space of each mesh and writes the instance uniforms. No allocation.</summary>
    private static void Apply(Tire tire, in TireShapeParameters shape)
    {
        if (!shape.Enabled)
        {
            foreach (MeshInstance3D mesh in tire.Meshes)
            {
                mesh.SetInstanceShaderParameter(UniformControl, Vector4.Zero);
                mesh.SetInstanceShaderParameter(UniformShape, Vector4.Zero);
            }
            return;
        }

        // Wheel frame in the world (Godot: +X right, +Y up, -Z forward): the spin is not part of it.
        Transform3D wheel = tire.Steering.GlobalTransform;
        Vector3 left = -wheel.Basis.X, forward = -wheel.Basis.Z, down = -wheel.Basis.Y;
        TireVisualGeometry meters = tire.Meters;
        foreach (MeshInstance3D mesh in tire.Meshes)
        {
            Transform3D inverse = mesh.GlobalTransform.AffineInverse();
            Vector3 axle = inverse.Basis * left, ahead = inverse.Basis * forward, below = inverse.Basis * down;
            float scale = axle.Length(), scaleForward = ahead.Length(), scaleDown = below.Length();
            float smallest = MathF.Min(scale, MathF.Min(scaleForward, scaleDown));
            if (!(smallest > 1e-9f) || MathF.Max(scale, MathF.Max(scaleForward, scaleDown)) > 1.01f * smallest)
            {
                if (!tire.ScaleWarned)
                    GD.PushWarning($"Tire of {tire.Name}: the mesh scale is not uniform, so it is not deformed.");
                tire.ScaleWarned = true;
                tire.Active = false;
                mesh.SetInstanceShaderParameter(UniformControl, Vector4.Zero);
                continue;
            }

            mesh.SetInstanceShaderParameter(UniformCenter, inverse * wheel.Origin);
            mesh.SetInstanceShaderParameter(UniformAxle, axle / scale);
            mesh.SetInstanceShaderParameter(UniformForward, ahead / scaleForward);
            mesh.SetInstanceShaderParameter(UniformDown, below / scaleDown);
            mesh.SetInstanceShaderParameter(UniformShape, new Vector4(
                shape.Radial * scale, shape.Lateral * scale, shape.Longitudinal * scale, shape.GroundInclinationRad));
            mesh.SetInstanceShaderParameter(UniformGeometry, new Vector4(
                meters.OuterRadius * scale, meters.RimRadius * scale, meters.HalfWidth * scale, shape.BulgeFactor));
            mesh.SetInstanceShaderParameter(UniformControl, new Vector4(1f, shape.CosInfluence, 0f, 0f));
        }
    }

    private sealed class Tire(Node3D group, Node3D steering, string path, string name)
    {
        public Node3D Group { get; } = group;
        public Node3D Steering { get; } = steering;
        public string Path { get; } = path;
        public string Name { get; } = name;
        public List<MeshInstance3D> Meshes { get; } = [];
        public List<(MeshInstance3D Mesh, int Surface, Material? Original)> Surfaces { get; } = [];
        public TireVisualGeometry Meters { get; set; }
        public bool Active { get; set; }
        public bool ScaleWarned { get; set; }
    }
}
