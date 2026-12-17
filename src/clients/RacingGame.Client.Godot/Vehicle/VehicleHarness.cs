using Godot;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Moves the racing harness with the driver's torso. The model's belts are one mesh: its lower part (lap belt, buckle,
/// anchors) stays bolted to the car and its upper part (shoulder straps) follows the torso, through a vertex shader that
/// weights the displacement by height. `visual.nodes.harness` of vehicle.json is the path, from the
/// model root, of the node holding the belt meshes (the window net must not be under it).
/// </summary>
internal sealed class VehicleHarness
{
    private static readonly Shader HarnessShader = new()
    {
        Code = """
            shader_type spatial;
            render_mode cull_disabled;
            uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_enable, hint_default_white;
            uniform vec4 albedo : source_color = vec4(1.0);
            uniform float roughness = 0.8;
            uniform float metallic = 0.0;
            uniform vec3 torso_offset = vec3(0.0);
            uniform float height_min = 0.0;
            uniform float height_range = 1.0;
            void vertex() {
                float follow = smoothstep(height_min + height_range * 0.3, height_min + height_range * 0.95, VERTEX.y);
                VERTEX += torso_offset * follow;
            }
            void fragment() {
                vec4 base = albedo * texture(albedo_texture, UV);
                ALBEDO = base.rgb;
                ROUGHNESS = roughness;
                METALLIC = metallic;
            }
            """
    };

    private static readonly StringName TorsoOffsetName = "torso_offset";

    private readonly List<(ShaderMaterial Material, Basis ModelToMesh)> _meshes = [];

    private VehicleHarness() { }

    /// <summary>Null when <paramref name="harnessPath"/> is not declared or its meshes are not found.</summary>
    public static VehicleHarness? Create(Node3D model, string? harnessPath)
    {
        if (harnessPath is null || model.GetNodeOrNull<Node3D>(harnessPath) is not { } root)
            return null;
        VehicleHarness harness = new();
        Transform3D worldToModel = model.GlobalTransform.AffineInverse();
        foreach (Node node in root.FindChildren("*", nameof(MeshInstance3D), owned: false).Prepend(root))
        {
            if (node is not MeshInstance3D { Mesh: { } mesh } instance) continue;
            Material? source = instance.GetActiveMaterial(0);
            ShaderMaterial material = new() { Shader = HarnessShader };
            if (source is BaseMaterial3D standard)
            {
                material.SetShaderParameter("albedo", standard.AlbedoColor);
                if (standard.AlbedoTexture is { } texture) material.SetShaderParameter("albedo_texture", texture);
                material.SetShaderParameter("roughness", standard.Roughness);
                material.SetShaderParameter("metallic", standard.Metallic);
            }
            Aabb bounds = mesh.GetAabb();
            material.SetShaderParameter("height_min", bounds.Position.Y);
            material.SetShaderParameter("height_range", MathF.Max(bounds.Size.Y, 0.01f));
            instance.MaterialOverride = material;
            instance.ExtraCullMargin = 0.3f;
            harness._meshes.Add((material, (worldToModel * instance.GlobalTransform).Basis.Inverse()));
        }
        return harness._meshes.Count > 0 ? harness : null;
    }

    /// <summary>Torso displacement in the model axes (m).</summary>
    public void Present(Vector3 torsoOffset)
    {
        foreach (var (material, modelToMesh) in _meshes)
            material.SetShaderParameter(TorsoOffsetName, modelToMesh * torsoOffset);
    }

    public void Reset() => Present(Vector3.Zero);
}
