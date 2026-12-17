using Godot;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>Role (<c>paint</c>, <c>carbon</c>, <c>metal</c>, <c>trim</c>...) to exact material names, read from <c>visual.materials</c> of the manifest.</summary>
internal sealed record VehicleMaterialRoles(IReadOnlyDictionary<string, string[]> Names);

/// <summary>Paint settings of the <c>paint</c> role (<c>visual.paint</c>).</summary>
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
    private const string ContactShadowShaderPath = "res://Vehicle/ContactShadow.gdshader";
    private const string ShaderPath = "res://Vehicle/CarSurface.gdshader";
    private const float AoStrength = 0.85f, ContactOpacity = 0.75f;
    private const string DoubleShaderPath = "res://Vehicle/CarSurfaceDouble.gdshader";
    private const string RimShaderPath = "res://Vehicle/CarSurfaceRim.gdshader", RimDoubleShaderPath = "res://Vehicle/CarSurfaceRimDouble.gdshader";
    private const string GlassShaderPath = "res://Vehicle/CarGlass.gdshader";
    private static readonly string[] ConvertedRoles = ["paint", "carbon", "metal", "trim", "rim", "brakeDisc", "glass", "lampLens"];
    private static readonly StringName UniformWorldToLocalRow0 = "car_world_to_local_row0", UniformWorldToLocalRow1 = "car_world_to_local_row1",
        UniformWorldToLocalRow2 = "car_world_to_local_row2";
    private static readonly List<ShaderMaterial> NoMaterials = [];
    private static Shader? s_shader, s_doubleShader, s_rimShader, s_rimDoubleShader, s_glassShader;

    private readonly Node3D _model;
    private readonly List<ShaderMaterial> _materials = [];
    private readonly Dictionary<string, List<ShaderMaterial>> _byRole = [];
    private readonly List<ShaderMaterial> _bodyMaterials = [], _scratchable = [], _rims = [];
    private readonly List<ShaderMaterial>[] _discs = [[], [], [], []];

    private VehicleSurfaceMaterials(Node3D model) => _model = model;

    public IReadOnlyList<ShaderMaterial> Materials => _materials;
    public Aabb ModelBounds { get; private set; }
    public IReadOnlyList<ShaderMaterial> Get(string role) => _byRole.TryGetValue(role, out List<ShaderMaterial>? list) ? list : NoMaterials;

    /// <summary>Null when no material of the model matches a role.</summary>
    public static VehicleSurfaceMaterials? Create(Node3D model, VehicleMaterialRoles roles, VehiclePaintSettings paint, VehicleAoBake? ao = null,
        IReadOnlyList<Node3D>? wheelHubs = null, float wheelRadius = 0f, string? windshieldPath = null)
    {
        // Une voiture mobile ne doit pas contribuer au SDFGI (statique par défaut : revoxélisation à chaque image, plaques claires et reflet bleu sous la caisse).
        foreach (Node node in model.FindChildren("*", "GeometryInstance3D", true, false))
            if (node is GeometryInstance3D geometry) geometry.GIMode = GeometryInstance3D.GIModeEnum.Dynamic;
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
                    if (!converted.TryGetValue(source.ResourceName, out material))
                    {
                        converted[source.ResourceName] = material = Convert(source, role, paint, ao);
                        material.SetShaderParameter("rim_aniso", HasTangents(mesh, surface) ? 0.6f : 0f);
                        result.Track(material, role);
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
            // Contact shadow: a quad on the ground multiplying the road by (1 - mask); it can only darken (the former Decal lit a rectangle).
            ShaderMaterial shadow = new() { Shader = GD.Load<Shader>(ContactShadowShaderPath), RenderPriority = -1 };
            shadow.SetShaderParameter("mask", contact);
            model.AddChild(new MeshInstance3D
            {
                Name = "ContactShadow",
                Position = ao.GroundCenter + Vector3.Up * 0.02f,
                Mesh = new PlaneMesh { Size = ao.GroundSize, Material = shadow },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                GIMode = GeometryInstance3D.GIModeEnum.Disabled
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
        Update();
    }

    void IVehicleVisualExtension.Reset() { }

    private static readonly StringName UniformSpray = "dirt_spray", UniformFront = "dirt_front", UniformTop = "dirt_top", UniformWet = "wet",
        UniformDust = "brake_dust", UniformScratch = "scratch", UniformSpeed = "speed_mps", UniformGlow = "disc_glow",
        UniformWaterFilm = "water_film", UniformWaterFilmActive = "water_film_active", UniformBugs = "bugs", UniformRubber = "rubber_specks";

    // Variants of the water film textures (it alternates two viewport textures): converting an object allocates a managed handle per call.
    private readonly Texture2D?[] _filmTextures = new Texture2D?[2];
    private readonly Variant[] _filmVariants = new Variant[2];
    private int _filmNext;

    private Variant FilmVariant(Texture2D texture)
    {
        for (int i = 0; i < _filmTextures.Length; i++)
            if (ReferenceEquals(_filmTextures[i], texture)) return _filmVariants[i];
        int slot = _filmNext;
        _filmNext = (_filmNext + 1) % _filmTextures.Length;
        _filmVariants[slot].Dispose();
        _filmTextures[slot] = texture;
        return _filmVariants[slot] = Variant.From(texture);
    }

    /// <summary>Feeds the dirt, wetness, dust and scratches (no allocation). <paramref name="waterFilm"/> null: no water film on this car.</summary>
    internal void ApplySurfaceState(float spray, float front, float top, float wetness, float dust, Vector4 scratch, float speedMps, Texture2D? waterFilm,
        float bugs = 0f, float rubberSpecks = 0f)
    {
        // Each value is converted to a Variant once, then shared by every material.
        Variant vSpray = spray, vFront = front, vTop = top, vBugs = bugs, vRubber = rubberSpecks, vWet = wetness, vSpeed = speedMps;
        Variant vFilm = waterFilm is null ? default : FilmVariant(waterFilm), vActive = waterFilm is not null, vScratch = scratch;
        for (int i = 0; i < _bodyMaterials.Count; i++)
        {
            ShaderMaterial material = _bodyMaterials[i];
            material.SetShaderParameter(UniformSpray, vSpray);
            material.SetShaderParameter(UniformFront, vFront);
            material.SetShaderParameter(UniformTop, vTop);
            material.SetShaderParameter(UniformBugs, vBugs);
            material.SetShaderParameter(UniformRubber, vRubber);
            material.SetShaderParameter(UniformWet, vWet);
            material.SetShaderParameter(UniformSpeed, vSpeed);
            material.SetShaderParameter(UniformWaterFilm, vFilm);
            material.SetShaderParameter(UniformWaterFilmActive, vActive);
        }
        for (int i = 0; i < _scratchable.Count; i++) _scratchable[i].SetShaderParameter(UniformScratch, vScratch);
        vScratch.Dispose();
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

    /// <summary>
    /// Feeds the world-to-car transform to every material (no allocation): three rows as <see cref="Vector4"/>, the shader rebuilds the
    /// same mat4. A <see cref="Projection"/> or <see cref="Transform3D"/> Variant would allocate a managed disposer per image.
    /// </summary>
    internal void Update()
    {
        if (!_model.IsInsideTree()) return;
        Transform3D t = _model.GlobalTransform.AffineInverse();
        Variant row0 = new Vector4(t.Basis.Row0.X, t.Basis.Row0.Y, t.Basis.Row0.Z, t.Origin.X);
        Variant row1 = new Vector4(t.Basis.Row1.X, t.Basis.Row1.Y, t.Basis.Row1.Z, t.Origin.Y);
        Variant row2 = new Vector4(t.Basis.Row2.X, t.Basis.Row2.Y, t.Basis.Row2.Z, t.Origin.Z);
        for (int i = 0; i < _materials.Count; i++)
        {
            ShaderMaterial material = _materials[i];
            material.SetShaderParameter(UniformWorldToLocalRow0, row0);
            material.SetShaderParameter(UniformWorldToLocalRow1, row1);
            material.SetShaderParameter(UniformWorldToLocalRow2, row2);
        }
    }
}
