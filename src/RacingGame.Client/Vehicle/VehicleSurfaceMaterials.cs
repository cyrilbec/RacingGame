using Godot;

namespace RacingGame.Client.Vehicle;

/// <summary>Role (<c>paint</c>, <c>carbon</c>, <c>metal</c>, <c>trim</c>...) to exact material names, read from <c>visual.materials</c> of the manifest.</summary>
internal sealed record VehicleMaterialRoles(IReadOnlyDictionary<string, string[]> Names);

/// <summary>Paint settings of the <c>paint</c> role (<c>visual.paint</c>), defaults of the contract.</summary>
internal sealed record VehiclePaintSettings(float FlakeAmount, Vector3 FlipColor, float FlipAmount, float Clearcoat)
{
    public static readonly VehiclePaintSettings Default = new(0.6f, Vector3.One, 0f, 1f);
}

/// <summary>
/// Swaps the opaque <see cref="StandardMaterial3D"/> of the roles <c>paint</c>, <c>carbon</c>, <c>metal</c> and <c>trim</c> for
/// <c>CarSurface</c> shader materials (one per car and per source material) and feeds them the world-to-car transform each frame.
/// </summary>
internal sealed class VehicleSurfaceMaterials : IVehicleVisualExtension
{
    private const string ShaderPath = "res://Vehicle/CarSurface.gdshader";
    private const float AoStrength = 0.85f, ContactOpacity = 0.75f;
    private const string DoubleShaderPath = "res://Vehicle/CarSurfaceDouble.gdshader";
    private static readonly string[] ConvertedRoles = ["paint", "carbon", "metal", "trim"];
    private static readonly StringName UniformWorldToLocal = "car_world_to_local";
    private static readonly List<ShaderMaterial> NoMaterials = [];
    private static Shader? s_shader, s_doubleShader;

    private readonly Node3D _model;
    private readonly List<ShaderMaterial> _materials = [];
    private readonly Dictionary<string, List<ShaderMaterial>> _byRole = [];

    private VehicleSurfaceMaterials(Node3D model) => _model = model;

    public IReadOnlyList<ShaderMaterial> Materials => _materials;
    public Aabb ModelBounds { get; private set; }
    public IReadOnlyList<ShaderMaterial> Get(string role) => _byRole.TryGetValue(role, out List<ShaderMaterial>? list) ? list : NoMaterials;

    /// <summary>Null when no material of the model matches a role.</summary>
    public static VehicleSurfaceMaterials? Create(Node3D model, VehicleMaterialRoles roles, VehiclePaintSettings paint, VehicleAoBake? ao = null)
    {
        Dictionary<string, string> roleOf = [];
        foreach (string role in ConvertedRoles)
            if (roles.Names.TryGetValue(role, out string[]? names))
                foreach (string name in names) roleOf.TryAdd(name, role);
        if (roleOf.Count == 0) return null;

        VehicleSurfaceMaterials result = new(model);
        Dictionary<string, ShaderMaterial> converted = [];
        bool hasBounds = false;
        foreach (Node node in model.FindChildren("*", nameof(MeshInstance3D), owned: false))
        {
            if (node is not MeshInstance3D { Mesh: { } mesh } instance || instance.MaterialOverride is not null) continue;
            bool touched = false;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                if (instance.GetSurfaceOverrideMaterial(surface) is not null) continue;
                if (instance.GetActiveMaterial(surface) is not StandardMaterial3D source
                    || source.Transparency is not (BaseMaterial3D.TransparencyEnum.Disabled or BaseMaterial3D.TransparencyEnum.AlphaScissor)
                    || source.ResourceName == "BrakeLamps"
                    || !roleOf.TryGetValue(source.ResourceName, out string? role)) continue;
                if (!converted.TryGetValue(source.ResourceName, out ShaderMaterial? material))
                {
                    converted[source.ResourceName] = material = Convert(source, role, paint, ao);
                    result._materials.Add(material);
                    if (!result._byRole.TryGetValue(role, out List<ShaderMaterial>? list)) result._byRole[role] = list = [];
                    list.Add(material);
                }
                instance.SetSurfaceOverrideMaterial(surface, material);
                touched = true;
            }
            if (!touched) continue;
            Aabb bounds = RelativeTransform(model, instance) * mesh.GetAabb();
            result.ModelBounds = hasBounds ? result.ModelBounds.Merge(bounds) : bounds;
            hasBounds = true;
        }
        if (result._materials.Count == 0) return null;
        if (ao?.DecalTexture(ContactOpacity) is { } contact)
        {
            // Contact shadow: a soft dark decal on the ground under the car; the car layers are culled so it never paints the body.
            model.AddChild(new Decal
            {
                Name = "ContactShadow",
                Position = ao.GroundCenter + Vector3.Up * 0.1f,
                Size = new Vector3(ao.GroundSize.X, 0.8f, ao.GroundSize.Y),
                TextureAlbedo = contact,
                UpperFade = 0.3f,
                LowerFade = 0.3f,
                CullMask = 0xFFFFFu & ~(VehicleView.PlayerRenderLayer | VehicleView.OpponentRenderLayer)
            });
        }
        return result;
    }

    /// <summary>Transform of <paramref name="node"/> in the frame of <paramref name="model"/> (works outside the tree).</summary>
    private static Transform3D RelativeTransform(Node3D model, Node3D node)
    {
        Transform3D transform = Transform3D.Identity;
        for (Node3D? current = node; current is not null && current != model; current = current.GetParentOrNull<Node3D>())
            transform = current.Transform * transform;
        return transform;
    }

    private static ShaderMaterial Convert(StandardMaterial3D source, string role, VehiclePaintSettings paint, VehicleAoBake? ao)
    {
        s_shader ??= GD.Load<Shader>(ShaderPath);
        s_doubleShader ??= GD.Load<Shader>(DoubleShaderPath);
        ShaderMaterial material = new()
        {
            Shader = source.CullMode == BaseMaterial3D.CullModeEnum.Disabled ? s_doubleShader : s_shader,
            ResourceName = $"{source.ResourceName}_CarSurface"
        };
        material.SetShaderParameter("albedo_color", source.AlbedoColor);
        if (source.AlbedoTexture is { } albedo) material.SetShaderParameter("albedo_tex", albedo);
        material.SetShaderParameter("uv1_scale", source.Uv1Scale);
        material.SetShaderParameter("uv1_offset", source.Uv1Offset);
        if (source.NormalEnabled && source.NormalTexture is { } normal)
        {
            material.SetShaderParameter("use_normal", true);
            material.SetShaderParameter("normal_tex", normal);
            material.SetShaderParameter("normal_scale", source.NormalScale);
        }
        material.SetShaderParameter("metallic", source.Metallic);
        if (source.MetallicTexture is { } metallic) material.SetShaderParameter("metallic_tex", metallic);
        material.SetShaderParameter("metallic_ch", Mask(source.MetallicTextureChannel));
        material.SetShaderParameter("roughness", source.Roughness);
        if (source.RoughnessTexture is { } rough) material.SetShaderParameter("roughness_tex", rough);
        material.SetShaderParameter("roughness_ch", Mask(source.RoughnessTextureChannel));
        if (source.EmissionEnabled)
        {
            material.SetShaderParameter("emission", new Vector3(source.Emission.R, source.Emission.G, source.Emission.B));
            if (source.EmissionTexture is { } emission) material.SetShaderParameter("emission_tex", emission);
            material.SetShaderParameter("emission_energy", source.EmissionEnergyMultiplier);
        }
        if (source.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor)
            material.SetShaderParameter("alpha_scissor", source.AlphaScissorThreshold);

        bool isPaint = role == "paint";
        material.SetShaderParameter("role_paint", isPaint ? 1f : 0f);
        material.SetShaderParameter("clearcoat_amount", isPaint ? paint.Clearcoat : role == "carbon" ? 1f : 0f);
        material.SetShaderParameter("flake_amount", isPaint ? paint.FlakeAmount : 0f);
        material.SetShaderParameter("flip_color", paint.FlipColor);
        material.SetShaderParameter("flip_amount", isPaint ? paint.FlipAmount : 0f);
        material.SetShaderParameter("orange_peel", isPaint || role == "carbon" ? 0.012f : 0f);
        if (ao?.Volume is { } volume)
        {
            material.SetShaderParameter("ao_volume", volume);
            material.SetShaderParameter("ao_min", ao.BoundsMin);
            material.SetShaderParameter("ao_size", ao.BoundsSize);
            material.SetShaderParameter("ao_strength", AoStrength);
        }
        return material;
    }

    private static Vector4 Mask(BaseMaterial3D.TextureChannel channel) => channel switch
    {
        BaseMaterial3D.TextureChannel.Green => new Vector4(0f, 1f, 0f, 0f),
        BaseMaterial3D.TextureChannel.Blue => new Vector4(0f, 0f, 1f, 0f),
        BaseMaterial3D.TextureChannel.Alpha => new Vector4(0f, 0f, 0f, 1f),
        BaseMaterial3D.TextureChannel.Grayscale => new Vector4(1f / 3f, 1f / 3f, 1f / 3f, 0f),
        _ => new Vector4(1f, 0f, 0f, 0f)
    };

    void IVehicleVisualExtension.Present(in VehiclePresentContext context) => Update();

    void IVehicleVisualExtension.Reset() { }

    /// <summary>Feeds the world-to-car transform to every material (no allocation).</summary>
    internal void Update()
    {
        if (!_model.IsInsideTree()) return;
        Projection worldToLocal = new(_model.GlobalTransform.AffineInverse());
        for (int i = 0; i < _materials.Count; i++) _materials[i].SetShaderParameter(UniformWorldToLocal, worldToLocal);
    }
}
