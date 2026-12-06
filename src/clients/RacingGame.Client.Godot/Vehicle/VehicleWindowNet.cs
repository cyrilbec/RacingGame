using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;
using Godot;
using RacingGame.Host.Presentation;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Makes the window net sway. Its edges are bolted to the frame; a vertex shader moves the rest of the mesh with a
/// bump weight (zero on the border of the mesh in height and length, one in the middle): the whole net billows and swings
/// by the displacement of <c>IWindowNetDynamics</c>, and a ripple runs along it. `visual.nodes.windowNet` of
/// vehicle.json is the path, from the model root, of the node holding the net meshes.
/// </summary>
internal sealed class VehicleWindowNet : IVehicleVisualExtension
{
    private static readonly Shader NetShader = new()
    {
        Code = """
            shader_type spatial;
            render_mode cull_disabled;
            uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_enable, hint_default_white;
            uniform vec4 albedo : source_color = vec4(1.0);
            uniform float roughness = 0.9;
            uniform float metallic = 0.0;
            uniform vec3 center_offset = vec3(0.0);
            uniform vec3 ripple_axis = vec3(1.0, 0.0, 0.0);
            uniform float ripple = 0.0;
            uniform vec2 box_min = vec2(0.0);
            uniform vec2 box_size = vec2(1.0);
            uniform float ripple_waves = 2.5;
            void vertex() {
                // u along the net (mesh Z), v across it (mesh Y): both 0..1 inside the mesh bounds.
                vec2 uv = clamp((vec2(VERTEX.z, VERTEX.y) - box_min) / box_size, 0.0, 1.0);
                float bump = sin(3.14159265 * uv.x) * sin(3.14159265 * uv.y);
                bump *= bump * (3.0 - 2.0 * bump) ;
                float wave = sin(6.2831853 * ripple_waves * uv.x + 1.7 * uv.y) ;
                VERTEX += (center_offset + ripple_axis * ripple * wave) * bump;
            }
            void fragment() {
                vec4 base = albedo * texture(albedo_texture, UV);
                ALBEDO = base.rgb;
                ROUGHNESS = roughness;
                METALLIC = metallic;
            }
            """
    };

    private readonly List<(ShaderMaterial Material, Basis ModelToMesh)> _meshes = [];
    private readonly IWindowNetDynamics _dynamics = ClientHost.Presentation.CreateWindowNet();

    private VehicleWindowNet() { }

    /// <summary>Null when <paramref name="netPath"/> is not declared or its meshes are not found.</summary>
    public static VehicleWindowNet? Create(Node3D model, string? netPath)
    {
        if (netPath is null || model.GetNodeOrNull<Node3D>(netPath) is not { } root)
            return null;
        VehicleWindowNet net = new();
        Transform3D worldToModel = model.GlobalTransform.AffineInverse();
        foreach (Node node in root.FindChildren("*", nameof(MeshInstance3D), owned: false).Prepend(root))
        {
            if (node is not MeshInstance3D { Mesh: { } mesh } instance) continue;
            Material? source = instance.GetActiveMaterial(0);
            ShaderMaterial material = new() { Shader = NetShader };
            if (source is BaseMaterial3D standard)
            {
                material.SetShaderParameter("albedo", standard.AlbedoColor);
                if (standard.AlbedoTexture is { } texture) material.SetShaderParameter("albedo_texture", texture);
                material.SetShaderParameter("roughness", standard.Roughness);
                material.SetShaderParameter("metallic", standard.Metallic);
            }
            Aabb bounds = mesh.GetAabb();
            material.SetShaderParameter("box_min", new Vector2(bounds.Position.Z, bounds.Position.Y));
            material.SetShaderParameter("box_size", new Vector2(MathF.Max(bounds.Size.Z, 0.01f), MathF.Max(bounds.Size.Y, 0.01f)));
            instance.MaterialOverride = material;
            instance.ExtraCullMargin = 0.2f;
            net._meshes.Add((material, (worldToModel * instance.GlobalTransform).Basis.Inverse()));
        }
        return net._meshes.Count > 0 ? net : null;
    }

    /// <param name="centerOffset">Displacement of the middle of the net in the model axes (m).</param>
    /// <param name="ripple">Ripple amplitude (m), applied across the net (model X).</param>
    public void Present(Vector3 centerOffset, float ripple)
    {
        foreach (var (material, modelToMesh) in _meshes)
        {
            material.SetShaderParameter("center_offset", modelToMesh * centerOffset);
            material.SetShaderParameter("ripple_axis", modelToMesh * Vector3.Right);
            material.SetShaderParameter("ripple", ripple);
        }
    }

    void IVehicleVisualExtension.Present(in VehiclePresentContext context)
    {
        if (context.Motion.IsValid) _dynamics.Step(context.DeltaSeconds, context.Motion.SpecificForceInModel);
        System.Numerics.Vector3 center = _dynamics.CenterOffsetMeters;
        Present(new Vector3(center.X, center.Y, center.Z), _dynamics.Ripple);
    }

    public void Reset()
    {
        _dynamics.Reset();
        Present(Vector3.Zero, 0f);
    }
}
