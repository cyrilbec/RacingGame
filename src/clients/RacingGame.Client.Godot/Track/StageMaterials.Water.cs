using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>Eau (mer, piscine, bassin) et jets de fontaine de <see cref="StageMaterials"/>, pilotés par la description de scène (<c>Look.Water</c>, <c>Look.Emitters</c>).</summary>
internal static partial class StageMaterials
{
    private const string WaterShaderPath = "res://Track/UrbanWater.gdshader";
    private const float JetGravity = 9.81f;
    private const float FountainVisibleMeters = 450f;

    private sealed record WaterLook(Color Deep, Color Shallow, float WaveLength, float WaveSlope, float WaveSpeed, float PatchSize, float Roughness, float Foam);

    private static WaterLook LookOf(WaterKind kind)
    {
        WaterLook look = null!;
        switch (kind)
        {
            case WaterKind.Sea:
                look = new(new Color(0.045f, 0.16f, 0.21f), new Color(0.10f, 0.31f, 0.33f), 7f, 0.16f, 1f, 45f, 0.05f, 0f);
                break;
            case WaterKind.Pool:
                look = new(new Color(0.05f, 0.38f, 0.50f), new Color(0.30f, 0.72f, 0.76f), 1.2f, 0.07f, 0.5f, 6f, 0.03f, 0f);
                break;
            case WaterKind.Fountain:
                look = new(new Color(0.07f, 0.26f, 0.31f), new Color(0.24f, 0.50f, 0.53f), 0.9f, 0.22f, 1.4f, 3f, 0.06f, 0.75f);
                break;
        }
        return look;
    }

    private sealed record FountainJet(Vector3 At, float Height, Vector2 Lean);

    /// <summary>
    /// Eaux de la description (matériaux et genre <see cref="WaterKind"/>) :
    /// les matériaux opaques reconnus passent à UrbanWater.gdshader, tous préréglages. Aucune entrée : rien ne change.
    /// Journal : <c>EAU id surfaces=n</c>.
    /// </summary>
    internal static int ApplyWater(Node3D visual, string packageDirectory, IReadOnlyList<WaterSurface> waters)
    {
        if (waters.Count == 0) return 0;
        Dictionary<string, WaterKind> kinds = [];
        foreach (WaterSurface entry in waters)
            foreach (string match in entry.Match) kinds.TryAdd(match, entry.Kind);
        Shader shader = GD.Load<Shader>(WaterShaderPath);
        Dictionary<string, ShaderMaterial> materials = [];
        int replaced = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? source = instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                if (source is not BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Disabled } original) continue;
                string name = original.ResourceName;
                if (!kinds.TryGetValue(name, out WaterKind kind)) continue;
                if (!materials.TryGetValue(name, out ShaderMaterial? water)) materials[name] = water = Water(shader, name, LookOf(kind));
                instance.SetSurfaceOverrideMaterial(surface, water);
                replaced++;
            }
        }
        GD.Print($"EAU {packageDirectory.TrimEnd('/').GetFile()} surfaces={replaced}");
        return replaced;
    }

    private static ShaderMaterial Water(Shader shader, string name, WaterLook look)
    {
        ShaderMaterial material = new() { Shader = shader, ResourceName = name };
        material.SetShaderParameter("deep_color", look.Deep);
        material.SetShaderParameter("shallow_color", look.Shallow);
        material.SetShaderParameter("wave_length", look.WaveLength);
        material.SetShaderParameter("wave_slope", look.WaveSlope);
        material.SetShaderParameter("wave_speed", look.WaveSpeed);
        material.SetShaderParameter("patch_size", look.PatchSize);
        material.SetShaderParameter("roughness_value", look.Roughness);
        material.SetShaderParameter("foam", look.Foam);
        return material;
    }

    /// <summary>
    /// Émetteurs <c>WaterJet</c> de la description (position, hauteur, déport horizontal du jet quand il repasse à la hauteur de sa
    /// buse, en repère ISO converti ici) : jets de gouttes et brume, dès le préréglage Moyen. À appeler après
    /// <see cref="MarkGround"/> : les gouttes ne sont pas un sol. Valeur vide : rien ne change. Journal : <c>FONTAINE id jets=n</c>.
    /// </summary>
    internal static int AttachFountain(Node3D visual, string packageDirectory, IReadOnlyList<Emitter> emitters)
    {
        if (RenderQualitySettings.Current < RenderQuality.Moyen) return 0;
        List<FountainJet> jets = [];
        foreach (Emitter emitter in emitters)
            switch (emitter.Kind)
            {
                case EmitterKind.WaterJet:
                    Vector3 lean = CoordinateConverter.ToGodotPosition(emitter.Lean);
                    jets.Add(new FountainJet(CoordinateConverter.ToGodotPosition(emitter.At), emitter.Height, new Vector2(lean.X, lean.Z)));
                    break;
            }
        if (jets.Count == 0) return 0;
        Node3D fountain = new() { Name = "Fountain" };
        visual.AddChild(fountain);
        GradientTexture2D dot = SoftDot();
        StandardMaterial3D drops = SprayMaterial(dot), haze = SprayMaterial(dot);
        QuadMesh drop = new() { Size = new Vector2(0.13f, 0.13f), Material = drops };
        Vector3 centre = Vector3.Zero;
        float tallest = 0f;
        for (int i = 0; i < jets.Count; i++)
        {
            FountainJet jet = jets[i];
            fountain.AddChild(Jet($"Jet{i}", jet, drop));
            centre += jet.At / jets.Count;
            tallest = Math.Max(tallest, jet.Height);
        }
        float radius = jets.Max(j => new Vector2(j.At.X - centre.X, j.At.Z - centre.Z).Length());
        fountain.AddChild(Mist(centre, radius, tallest, new QuadMesh { Size = new Vector2(1.4f, 1.4f), Material = haze }));
        GD.Print($"FONTAINE {packageDirectory.TrimEnd('/').GetFile()} jets={jets.Count}");
        return jets.Count;
    }

    private static GpuParticles3D Jet(string name, FountainJet jet, Mesh mesh)
    {
        float rise = MathF.Sqrt(2f * JetGravity * jet.Height), flight = 2f * rise / JetGravity;
        Vector3 velocity = new(jet.Lean.X / flight, rise, jet.Lean.Y / flight);
        ParticleProcessMaterial process = new()
        {
            Direction = velocity.Normalized(),
            InitialVelocityMin = velocity.Length() * 0.93f,
            InitialVelocityMax = velocity.Length() * 1.03f,
            Spread = 2.5f,
            Gravity = new Vector3(0f, -JetGravity, 0f),
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = 0.05f,
            ScaleMin = 0.6f,
            ScaleMax = 1.5f,
            Color = new Color(0.92f, 0.96f, 1f, 0.65f)
        };
        float reach = jet.Lean.Length() + 1.5f;
        return Spray(name, jet.At, mesh, process, Math.Clamp((int)(jet.Height * 110f), 120, 600), flight,
            new Aabb(new Vector3(-reach, -2f, -reach), new Vector3(2f * reach, jet.Height + 3f, 2f * reach)));
    }

    private static GpuParticles3D Mist(Vector3 centre, float radius, float height, Mesh mesh)
    {
        ParticleProcessMaterial process = new()
        {
            Direction = Vector3.Up,
            Spread = 70f,
            InitialVelocityMin = 0.1f,
            InitialVelocityMax = 0.5f,
            Gravity = new Vector3(0.12f, -0.08f, 0.06f),
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(radius * 0.7f, height * 0.2f, radius * 0.7f),
            ScaleMin = 0.7f,
            ScaleMax = 1.6f,
            Color = new Color(0.9f, 0.94f, 0.98f, 0.07f)
        };
        float reach = radius + 4f;
        return Spray("Mist", centre + Vector3.Up * height * 0.2f, mesh, process, 70, 3.5f,
            new Aabb(new Vector3(-reach, -3f, -reach), new Vector3(2f * reach, height + 6f, 2f * reach)));
    }

    private static GpuParticles3D Spray(string name, Vector3 position, Mesh mesh, ParticleProcessMaterial process, int amount, float lifetime, Aabb bounds)
    {
        // Fondu à la naissance et à la mort : ni gouttes qui apparaissent, ni brume qui disparaît d'un coup.
        process.ColorRamp = new GradientTexture1D
        {
            Gradient = new Gradient { Offsets = [0f, 0.12f, 0.75f, 1f], Colors = [new Color(1f, 1f, 1f, 0f), Colors.White, Colors.White, new Color(1f, 1f, 1f, 0f)] }
        };
        return new GpuParticles3D
        {
            Name = name,
            Position = position,
            Amount = amount,
            Lifetime = lifetime,
            Preprocess = lifetime,
            LocalCoords = true,
            DrawOrder = GpuParticles3D.DrawOrderEnum.ViewDepth,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityAabb = bounds,
            VisibilityRangeEnd = FountainVisibleMeters,
            ProcessMaterial = process,
            DrawPass1 = mesh
        };
    }

    private static StandardMaterial3D SprayMaterial(Texture2D dot) => new()
    {
        AlbedoTexture = dot,
        VertexColorUseAsAlbedo = true,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
        BillboardKeepScale = true,
        DiffuseMode = BaseMaterial3D.DiffuseModeEnum.LambertWrap,
        SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
        // L'eau pulvérisée diffuse la lumière de tous côtés : un peu d'éclat propre évite les gouttes noires à contre-jour.
        BacklightEnabled = true,
        Backlight = new Color(0.6f, 0.65f, 0.7f),
        CullMode = BaseMaterial3D.CullModeEnum.Disabled
    };

    private static GradientTexture2D SoftDot() => new()
    {
        Width = 32,
        Height = 32,
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f),
        FillTo = new Vector2(1f, 0.5f),
        Gradient = new Gradient { Offsets = [0f, 0.45f, 1f], Colors = [Colors.White, new Color(1f, 1f, 1f, 0.7f), new Color(1f, 1f, 1f, 0f)] }
    };
}
