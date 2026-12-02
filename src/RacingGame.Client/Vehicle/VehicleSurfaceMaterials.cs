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
    private const string RimShaderPath = "res://Vehicle/CarSurfaceRim.gdshader", RimDoubleShaderPath = "res://Vehicle/CarSurfaceRimDouble.gdshader";
    private const string GlassShaderPath = "res://Vehicle/CarGlass.gdshader", BlurShaderPath = "res://Vehicle/RimBlur.gdshader";
    private const float BlurFrom = 25f, BlurTo = 45f;   // |omega| (rad/s) where the rotation blur starts and is complete
    private static readonly string[] ConvertedRoles = ["paint", "carbon", "metal", "trim", "rim", "brakeDisc", "glass", "lampLens"];
    private static readonly StringName UniformWorldToLocal = "car_world_to_local";
    private static readonly List<ShaderMaterial> NoMaterials = [];
    private static Shader? s_shader, s_doubleShader, s_rimShader, s_rimDoubleShader, s_glassShader, s_blurShader;
    private static readonly StringName UniformRimBlur = "rim_blur", UniformBlur = "blur";

    private readonly Node3D _model;
    private readonly List<ShaderMaterial> _materials = [];
    private readonly Dictionary<string, List<ShaderMaterial>> _byRole = [];
    private readonly List<ShaderMaterial> _bodyMaterials = [], _scratchable = [], _rims = [];
    private readonly List<ShaderMaterial>[] _discs = [[], [], [], []], _rimByWheel = [[], [], [], []];
    private readonly ShaderMaterial?[] _blurMaterials = new ShaderMaterial?[4];
    private readonly MeshInstance3D?[] _blurDiscs = new MeshInstance3D?[4];
    private readonly float[] _blur = new float[4];
    private float? _forcedSpin;

    private VehicleSurfaceMaterials(Node3D model) => _model = model;

    public IReadOnlyList<ShaderMaterial> Materials => _materials;
    public Aabb ModelBounds { get; private set; }
    public IReadOnlyList<ShaderMaterial> Get(string role) => _byRole.TryGetValue(role, out List<ShaderMaterial>? list) ? list : NoMaterials;

    /// <summary>Null when no material of the model matches a role.</summary>
    public static VehicleSurfaceMaterials? Create(Node3D model, VehicleMaterialRoles roles, VehiclePaintSettings paint, VehicleAoBake? ao = null,
        IReadOnlyList<Node3D>? wheelHubs = null, float wheelRadius = 0f, string? windshieldPath = null)
    {
        Dictionary<string, string> roleOf = [];
        foreach (string role in ConvertedRoles)
            if (roles.Names.TryGetValue(role, out string[]? names))
                foreach (string name in names) roleOf.TryAdd(name, role);
        if (roleOf.Count == 0) return null;

        VehicleSurfaceMaterials result = new(model);
        Dictionary<string, ShaderMaterial> converted = [];
        bool hasBounds = false;
        // Rest centres of the wheels in the model frame (the hubs are siblings of the model once the wheels are built).
        Vector3[] centers = new Vector3[4];
        bool hasWheels = wheelHubs is { Count: 4 };
        if (hasWheels)
        {
            Transform3D toModel = model.Transform.AffineInverse();
            for (int i = 0; i < 4; i++) centers[i] = toModel * wheelHubs![i].Position;
        }
        // Wheel group of each hub (Hub/Steering/Spin/<imported group>): the frame of the rim bounds and of the blur disc.
        Node3D?[] groups = new Node3D?[4];
        Aabb?[] rimBounds = new Aabb?[4];
        Color[] rimTint = [new(0.5f, 0.5f, 0.5f), new(0.5f, 0.5f, 0.5f), new(0.5f, 0.5f, 0.5f), new(0.5f, 0.5f, 0.5f)];
        if (hasWheels)
            for (int i = 0; i < 4; i++) groups[i] = wheelHubs![i].GetNodeOrNull<Node3D>("Steering/Spin")?.GetChildOrNull<Node3D>(0);
        Node3D? windshield = windshieldPath is null ? null : model.GetNodeOrNull<Node3D>(windshieldPath);
        List<(Node Node, int Wheel)> sources = [];
        foreach (Node node in model.FindChildren("*", nameof(MeshInstance3D), owned: false)) sources.Add((node, -1));
        if (hasWheels)
            for (int w = 0; w < 4; w++)
                foreach (Node node in wheelHubs![w].FindChildren("*", nameof(MeshInstance3D), owned: false)) sources.Add((node, w));
        foreach ((Node node, int hubWheel) in sources)
        {
            if (node is not MeshInstance3D { Mesh: { } mesh } instance || instance.MaterialOverride is not null) continue;
            if (windshield is not null && (instance == windshield || windshield.IsAncestorOf(instance))) continue;
            bool touched = false;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                if (instance.GetSurfaceOverrideMaterial(surface) is not null) continue;
                if (instance.GetActiveMaterial(surface) is not StandardMaterial3D source
                    || source.ResourceName == "BrakeLamps"
                    || !roleOf.TryGetValue(source.ResourceName, out string? role)
                    || (role is not ("glass" or "lampLens")
                        && source.Transparency is not (BaseMaterial3D.TransparencyEnum.Disabled or BaseMaterial3D.TransparencyEnum.AlphaScissor))) continue;
                if (hubWheel >= 0 && role is not ("rim" or "brakeDisc")) continue;
                ShaderMaterial? material;
                if (role == "brakeDisc")
                {
                    // One material per disc so that each one glows with its own temperature; the wheel is the one whose centre is nearest.
                    int wheel = hubWheel;
                    if (wheel < 0 && hasWheels)
                    {
                        Vector3 centre = (RelativeTransform(model, instance) * mesh.GetAabb()).GetCenter();
                        wheel = 0;
                        for (int i = 1; i < 4; i++) if (centre.DistanceSquaredTo(centers[i]) < centre.DistanceSquaredTo(centers[wheel])) wheel = i;
                    }
                    material = Convert(source, role, paint, ao);
                    result.Track(material, role);
                    if (wheel >= 0) result._discs[wheel].Add(material);
                }
                else if (role == "rim")
                {
                    // One material per wheel (the blur of each wheel is its own); the wheel is the one the mesh sits under, else the nearest.
                    int wheel = hubWheel;
                    if (wheel < 0 && hasWheels)
                    {
                        Vector3 centre = (RelativeTransform(model, instance) * mesh.GetAabb()).GetCenter();
                        wheel = 0;
                        for (int i = 1; i < 4; i++) if (centre.DistanceSquaredTo(centers[i]) < centre.DistanceSquaredTo(centers[wheel])) wheel = i;
                    }
                    string key = wheel >= 0 ? $"{source.ResourceName}#{wheel}" : source.ResourceName;
                    if (!converted.TryGetValue(key, out material))
                    {
                        converted[key] = material = Convert(source, role, paint, ao);
                        material.SetShaderParameter("rim_aniso", HasTangents(mesh, surface) ? 0.6f : 0f);
                        result.Track(material, role);
                        if (wheel >= 0)
                        {
                            result._rimByWheel[wheel].Add(material);
                            rimTint[wheel] = AverageAlbedo(source);
                        }
                    }
                    if (hubWheel >= 0 && groups[hubWheel] is { } group)
                    {
                        Aabb part = RelativeTransform(group, instance) * mesh.GetAabb();
                        rimBounds[hubWheel] = rimBounds[hubWheel] is { } known ? known.Merge(part) : part;
                    }
                }
                else if (!converted.TryGetValue(source.ResourceName, out material))
                {
                    converted[source.ResourceName] = material = Convert(source, role, paint, ao);
                    result.Track(material, role);
                }
                instance.SetSurfaceOverrideMaterial(surface, material);
                touched = true;
            }
            if (!touched || hubWheel >= 0) continue;
            Aabb bounds = RelativeTransform(model, instance) * mesh.GetAabb();
            result.ModelBounds = hasBounds ? result.ModelBounds.Merge(bounds) : bounds;
            hasBounds = true;
        }
        if (result._materials.Count == 0) return null;
        for (int i = 0; i < 4; i++)
            if (groups[i] is { } wheelGroup && rimBounds[i] is { } rimBox)
                result.BuildBlurDisc(i, wheelGroup, rimBox, (i & 1) == 0 ? -1f : 1f, rimTint[i]);
        if (hasBounds && ao?.Volume is null)
        {
            // Normalisation box of the scratches when no baked occlusion provides one.
            Aabb box = result.ModelBounds;
            foreach (ShaderMaterial material in result._materials)
            {
                material.SetShaderParameter("ao_min", box.Position);
                material.SetShaderParameter("ao_size", box.Size);
            }
        }
        if (hasWheels)
        {
            float ground = ao?.GroundCenter.Y ?? Math.Min(Math.Min(centers[0].Y, centers[1].Y), Math.Min(centers[2].Y, centers[3].Y)) - wheelRadius;
            foreach (ShaderMaterial material in result._bodyMaterials)
            {
                material.SetShaderParameter("ground_y", ground);
                material.SetShaderParameter("wheel_center", centers);
                material.SetShaderParameter("wheel_radius", wheelRadius);
            }
        }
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

    private void Track(ShaderMaterial material, string role)
    {
        _materials.Add(material);
        if (!_byRole.TryGetValue(role, out List<ShaderMaterial>? list)) _byRole[role] = list = [];
        list.Add(material);
        if (role == "rim") _rims.Add(material);
        else if (role is not ("brakeDisc" or "lampLens")) _bodyMaterials.Add(material);
        if (role is "paint" or "carbon") _scratchable.Add(material);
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
        s_rimShader ??= GD.Load<Shader>(RimShaderPath);
        s_rimDoubleShader ??= GD.Load<Shader>(RimDoubleShaderPath);
        s_glassShader ??= GD.Load<Shader>(GlassShaderPath);
        bool doubleSided = source.CullMode == BaseMaterial3D.CullModeEnum.Disabled;
        bool glass = role is "glass" or "lampLens";
        ShaderMaterial material = new()
        {
            Shader = glass ? s_glassShader : role == "rim" ? (doubleSided ? s_rimDoubleShader : s_rimShader) : doubleSided ? s_doubleShader : s_shader,
            ResourceName = $"{source.ResourceName}_CarSurface"
        };
        material.SetShaderParameter("albedo_color", source.AlbedoColor);
        if (source.AlbedoTexture is { } albedo) material.SetShaderParameter("albedo_tex", albedo);
        material.SetShaderParameter("uv1_scale", source.Uv1Scale);
        material.SetShaderParameter("uv1_offset", source.Uv1Offset);
        if (glass)
        {
            material.SetShaderParameter("lens", role == "lampLens" ? 1f : 0f);
            return material;
        }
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
        material.SetShaderParameter("role_carbon", role == "carbon" ? 1f : 0f);
        material.SetShaderParameter("role_rim", role == "rim" ? 1f : 0f);
        material.SetShaderParameter("role_disc", role == "brakeDisc" ? 1f : 0f);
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

    private static bool HasTangents(Mesh mesh, int surface)
    {
        Variant tangents = mesh.SurfaceGetArrays(surface)[(int)Mesh.ArrayType.Tangent];
        return tangents.VariantType != Variant.Type.Nil && tangents.AsFloat32Array().Length > 0;
    }

    /// <summary>Average colour of the source albedo (colour x texture); mid grey when the texture cannot be read.</summary>
    private static Color AverageAlbedo(StandardMaterial3D source)
    {
        Color average = new(1f, 1f, 1f);
        try
        {
            if (source.AlbedoTexture?.GetImage() is { } image)
            {
                if (image.IsCompressed()) image.Decompress();
                image.Resize(1, 1, Image.Interpolation.Bilinear);
                average = image.GetPixel(0, 0);
            }
        }
        catch (Exception exception)
        {
            GD.PushWarning($"Average albedo of '{source.ResourceName}' unavailable: {exception.Message}");
        }
        return new Color(average.R * source.AlbedoColor.R, average.G * source.AlbedoColor.G, average.B * source.AlbedoColor.B);
    }

    /// <summary>Rotation blur disc on the outer face of the rim of one wheel, child of the imported wheel group (it spins with it).</summary>
    private void BuildBlurDisc(int wheel, Node3D group, Aabb rim, float side, Color tint)
    {
        s_blurShader ??= GD.Load<Shader>(BlurShaderPath);
        // Outer side along the wheel axis (X of the group frame, whatever the import orientation).
        float outward = (group.Transform.Basis.Inverse() * new Vector3(side, 0f, 0f)).X >= 0f ? 1f : -1f;
        float radius = MathF.Max(rim.Size.Y, rim.Size.Z) * 0.5f * 0.98f;
        if (!(radius > 0.01f)) return;
        ShaderMaterial material = new() { Shader = s_blurShader, ResourceName = "RimBlur" };
        material.SetShaderParameter("tint", tint);
        MeshInstance3D disc = new()
        {
            Name = "RimBlur",
            Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = 0.005f, RadialSegments = 48, Rings = 1 },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Rotation = new Vector3(0f, 0f, Mathf.Pi * 0.5f),
            Position = new Vector3((outward > 0f ? rim.End.X : rim.Position.X) + outward * 0.004f, rim.GetCenter().Y, rim.GetCenter().Z),
            Visible = false
        };
        group.AddChild(disc);
        _blurMaterials[wheel] = material;
        _blurDiscs[wheel] = disc;
    }

    /// <summary>Verification: forces the angular speed (rad/s) of the four wheels for the blur; null gives the published speeds back.</summary>
    internal void ForceWheelSpin(float? omega)
    {
        _forcedSpin = omega;
        if (omega is { } forced) for (int wheel = 0; wheel < 4; wheel++) SetWheelSpin(wheel, forced);
    }

    /// <summary>Rotation blur of one wheel from its angular speed (rad/s): <c>smoothstep(25, 45, |omega|)</c>. No allocation.</summary>
    internal void SetWheelSpin(int wheel, float omega)
    {
        float blur = float.IsFinite(omega) ? Mathf.SmoothStep(BlurFrom, BlurTo, MathF.Abs(omega)) : 0f;
        if (MathF.Abs(blur - _blur[wheel]) < 1e-3f) return;
        _blur[wheel] = blur;
        List<ShaderMaterial> rims = _rimByWheel[wheel];
        for (int i = 0; i < rims.Count; i++) rims[i].SetShaderParameter(UniformRimBlur, blur);
        _blurMaterials[wheel]?.SetShaderParameter(UniformBlur, blur);
        if (_blurDiscs[wheel] is { } disc) disc.Visible = blur > 0.01f;
    }

    private static Vector4 Mask(BaseMaterial3D.TextureChannel channel) => channel switch
    {
        BaseMaterial3D.TextureChannel.Green => new Vector4(0f, 1f, 0f, 0f),
        BaseMaterial3D.TextureChannel.Blue => new Vector4(0f, 0f, 1f, 0f),
        BaseMaterial3D.TextureChannel.Alpha => new Vector4(0f, 0f, 0f, 1f),
        BaseMaterial3D.TextureChannel.Grayscale => new Vector4(1f / 3f, 1f / 3f, 1f / 3f, 0f),
        _ => new Vector4(1f, 0f, 0f, 0f)
    };

    void IVehicleVisualExtension.Present(in VehiclePresentContext context)
    {
        if (_forcedSpin is null)
            for (int wheel = 0; wheel < 4; wheel++) SetWheelSpin(wheel, context.View.Wheels[wheel].AngularSpeedRadPerSec);
        Update();
    }

    void IVehicleVisualExtension.Reset() { }

    private static readonly StringName UniformSpray = "dirt_spray", UniformFront = "dirt_front", UniformTop = "dirt_top", UniformWet = "wet",
        UniformDust = "brake_dust", UniformScratch = "scratch", UniformSpeed = "speed_mps", UniformGlow = "disc_glow";

    /// <summary>Feeds the dirt, wetness, dust and scratches (no allocation).</summary>
    internal void ApplySurfaceState(float spray, float front, float top, float wetness, float dust, Vector4 scratch, float speedMps)
    {
        for (int i = 0; i < _bodyMaterials.Count; i++)
        {
            ShaderMaterial material = _bodyMaterials[i];
            material.SetShaderParameter(UniformSpray, spray);
            material.SetShaderParameter(UniformFront, front);
            material.SetShaderParameter(UniformTop, top);
            material.SetShaderParameter(UniformWet, wetness);
            material.SetShaderParameter(UniformSpeed, speedMps);
        }
        for (int i = 0; i < _scratchable.Count; i++) _scratchable[i].SetShaderParameter(UniformScratch, scratch);
        for (int i = 0; i < _rims.Count; i++)
        {
            _rims[i].SetShaderParameter(UniformDust, dust);
            _rims[i].SetShaderParameter(UniformWet, wetness);
        }
    }

    /// <summary>Glow (rgb + energy) of the disc material(s) of one wheel.</summary>
    internal void SetDiscGlow(int wheel, Vector4 glow)
    {
        List<ShaderMaterial> list = _discs[wheel];
        for (int i = 0; i < list.Count; i++) list[i].SetShaderParameter(UniformGlow, glow);
    }

    /// <summary>Feeds the world-to-car transform to every material (no allocation).</summary>
    internal void Update()
    {
        if (!_model.IsInsideTree()) return;
        Projection worldToLocal = new(_model.GlobalTransform.AffineInverse());
        for (int i = 0; i < _materials.Count; i++) _materials[i].SetShaderParameter(UniformWorldToLocal, worldToLocal);
    }
}
