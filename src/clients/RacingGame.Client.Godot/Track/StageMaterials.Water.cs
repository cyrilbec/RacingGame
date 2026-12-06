using System.Text.Json;
using System.Text.RegularExpressions;
using Godot;
using FileAccess = global::Godot.FileAccess;

namespace RacingGame.Client.Godot.Track;

/// <summary>Eau (mer, piscine, bassin) et jets de fontaine de <see cref="StageMaterials"/>, pilotés par <c>materials_look.json</c>.</summary>
internal static partial class StageMaterials
{
    private const string WaterShaderPath = "res://Track/UrbanWater.gdshader";
    private const float JetGravity = 9.81f;
    private const float FountainVisibleMeters = 450f;

    private sealed record WaterLook(Color Deep, Color Shallow, float WaveLength, float WaveSlope, float WaveSpeed, float PatchSize, float Roughness, float Foam);

    private static readonly Dictionary<string, WaterLook> WaterKinds = new()
    {
        ["sea"] = new(new Color(0.045f, 0.16f, 0.21f), new Color(0.10f, 0.31f, 0.33f), 7f, 0.16f, 1f, 45f, 0.05f, 0f),
        ["pool"] = new(new Color(0.05f, 0.38f, 0.50f), new Color(0.30f, 0.72f, 0.76f), 1.2f, 0.07f, 0.5f, 6f, 0.03f, 0f),
        ["fountain"] = new(new Color(0.07f, 0.26f, 0.31f), new Color(0.24f, 0.50f, 0.53f), 0.9f, 0.22f, 1.4f, 3f, 0.06f, 0.75f),
    };

    private sealed record FountainJet(Vector3 At, float Height, Vector2 Lean);

    /// <summary>
    /// Clé facultative <c>water</c> de <c>materials_look.json</c> (<c>[{"match":"expression","kind":"sea|pool|fountain"}]</c>) :
    /// les matériaux opaques reconnus passent à UrbanWater.gdshader, tous préréglages. Sans clé, rien ne change.
    /// Journal : <c>EAU id surfaces=n</c>.
    /// </summary>
    internal static int ApplyWater(Node3D visual, string packageDirectory)
    {
        List<(Regex Match, string Kind)> rules = ReadWater(packageDirectory);
        if (rules.Count == 0) return 0;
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
                string? kind = rules.FirstOrDefault(r => r.Match.IsMatch(name)).Kind;
                if (kind is null) continue;
                if (!materials.TryGetValue(name, out ShaderMaterial? water)) materials[name] = water = Water(shader, name, WaterKinds[kind]);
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
    /// Clé facultative <c>fountainJets</c> de <c>materials_look.json</c> (<c>[{"at":[x,y,z],"height":m,"lean":[dx,dz]}]</c>, repère
    /// du circuit ; <c>lean</c> : déport horizontal du jet quand il repasse à la hauteur de sa buse) : jets de gouttes et brume,
    /// dès le préréglage Moyen. À appeler après <see cref="MarkGround"/> : les gouttes ne sont pas un sol. Sans clé, rien ne
    /// change. Journal : <c>FONTAINE id jets=n</c>.
    /// </summary>
    internal static int AttachFountain(Node3D visual, string packageDirectory)
    {
        if (RenderQualitySettings.Current < RenderQuality.Moyen) return 0;
        List<FountainJet> jets = ReadFountainJets(packageDirectory);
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

    private static List<(Regex Match, string Kind)> ReadWater(string packageDirectory) =>
        ReadLookList(packageDirectory, "water", entry =>
        {
            string kind = entry.GetProperty("kind").GetString() ?? "";
            if (!WaterKinds.ContainsKey(kind)) throw new FormatException($"kind inconnu ({kind})");
            return (new Regex(entry.GetProperty("match").GetString()!, RegexOptions.CultureInvariant), kind);
        });

    private static List<FountainJet> ReadFountainJets(string packageDirectory) =>
        ReadLookList(packageDirectory, "fountainJets", entry =>
        {
            JsonElement at = entry.GetProperty("at");
            Vector2 lean = entry.TryGetProperty("lean", out JsonElement l) ? new Vector2(l[0].GetSingle(), l[1].GetSingle()) : Vector2.Zero;
            float height = entry.GetProperty("height").GetSingle();
            if (!(height > 0f)) throw new FormatException("height doit être positif");
            return new FountainJet(new Vector3(at[0].GetSingle(), at[1].GetSingle(), at[2].GetSingle()), height, lean);
        });

    /// <summary>Tableau <paramref name="key"/> de <c>materials_look.json</c>. Absent : liste vide ; illisible : avertissement et liste vide.</summary>
    private static List<T> ReadLookList<T>(string packageDirectory, string key, Func<JsonElement, T> parse)
    {
        string path = packageDirectory.PathJoin(SurfaceFamilies.FileName);
        if (!FileAccess.FileExists(path)) return [];
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        try
        {
            JsonElement root = JsonDocument.Parse(file.GetAsText()).RootElement;
            return root.TryGetProperty(key, out JsonElement entries) ? entries.EnumerateArray().Select(parse).ToList() : [];
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException or FormatException
            or KeyNotFoundException or IndexOutOfRangeException)
        {
            GD.PushWarning($"{path}: {key} is unreadable: {ex.Message}");
            return [];
        }
    }
}
