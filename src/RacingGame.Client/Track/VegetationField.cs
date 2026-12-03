using System.Text.Json;
using Godot;

namespace RacingGame.Client.Track;

/// <summary>
/// Arbres 3D d'un circuit (plan 39, contrat-affichage.md) : lit vegetation.json, masque les cartes d'arbres du visuel et
/// pose les arbres en <see cref="MultiMeshInstance3D"/> par (essence, variante, niveau). Le niveau (LOD0 à LOD2) est choisi
/// par le CPU à 10 Hz, ou dès que la caméra a bougé de plus de 4 m ; au-delà de la dernière distance, l'arbre est caché.
/// Calque de rendu partagé avec <see cref="GrassBlades"/> : exclu des rétroviseurs. Sans fondu ni imposteur (prompt 07).
/// </summary>
internal sealed partial class VegetationField : Node3D
{
    internal const string FileName = "vegetation.json";
    internal const string ShaderPath = "res://Track/Vegetation.gdshader";
    private const float UpdateSeconds = 0.1f, MoveMeters = 4f, Hysteresis = 0.05f, MinScale = 0.5f, MaxScale = 1.5f, MinHardScale = 0.3f;
    private const int Levels = 3, Stride = 16;
    private const int Hidden = -1;

    private static readonly string[] LevelNames = ["LOD0", "LOD1", "LOD2"];

    private sealed class Model
    {
        public required string Species;
        public required ArrayMesh[] Meshes;
        public float HeightM, CrownRadiusM;
    }

    private readonly record struct TreeData(Vector3 Foot, float YawRad, float Scale, float CrownRadius);

    private sealed class Group
    {
        public required Model Model;
        public required List<TreeData> Trees;
        public required MultiMeshInstance3D[] Nodes;
        public required float[][] Buffers;
        public required int[] Counts;
        public required bool[] Dirty;
        public required int[] Level;
    }

    private readonly List<Group> _groups = [];
    private readonly float[] _distances = RenderQualitySettings.VegetationLodDistances;
    private readonly Dictionary<string, int> _counts = new() { ["lod0"] = 0, ["lod1"] = 0, ["lod2"] = 0, ["imp"] = 0, ["caches"] = 0 };
    private float _clock = UpdateSeconds;
    private Vector3 _lastEye = new(float.NaN, 0f, 0f);

    /// <summary>Nombre total d'arbres posés.</summary>
    internal int TreeCount { get; private set; }

    /// <summary>Nombre de <see cref="MultiMeshInstance3D"/> créés.</summary>
    internal int MultiMeshCount => _groups.Sum(g => g.Nodes.Length);

    internal VegetationField() => Name = "VegetationField";

    /// <summary>Sans vegetation.json : null et aucun effet. Appelé après les matériaux du circuit.</summary>
    public static VegetationField? TryAttach(Node3D visual, string packageDirectory)
    {
        string path = packageDirectory.PathJoin(FileName);
        if (!Godot.FileAccess.FileExists(path)) return null;
        JsonElement root;
        try
        {
            using Godot.FileAccess file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
            root = JsonDocument.Parse(file.GetAsText()).RootElement.Clone();
        }
        catch (JsonException ex)
        {
            GD.PushWarning($"{path} is unreadable: {ex.Message}");
            return null;
        }
        string library = root.GetProperty("library").GetString() ?? "res://vegetation";
        HashSet<string> replaced = [.. root.GetProperty("replacesMaterials").EnumerateArray().Select(e => e.GetString() ?? "")];
        MaskCards(visual, replaced);

        VegetationField field = new();
        field.Build(root.GetProperty("trees"), library);
        visual.AddChild(field);
        GD.Print($"VEGETATION {packageDirectory.TrimEnd('/').GetFile()} arbres={field.TreeCount} noeuds={field.MultiMeshCount}");
        return field;
    }

    /// <summary>Surfaces dont le matériau est remplacé par les arbres 3D : cachées, ou retirées d'un maillage qui en garde d'autres.</summary>
    private static void MaskCards(Node3D visual, HashSet<string> replaced)
    {
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>().ToList())
        {
            if (instance.Mesh is not { } mesh) continue;
            int surfaces = mesh.GetSurfaceCount();
            List<int> hit = [];
            for (int s = 0; s < surfaces; s++)
                if (replaced.Contains(MaterialName(instance, mesh, s))) hit.Add(s);
            if (hit.Count == 0) continue;
            if (hit.Count == surfaces)
            {
                instance.Visible = false;
            }
            else
            {
                ArrayMesh kept = new();
                for (int s = 0; s < surfaces; s++)
                {
                    if (hit.Contains(s)) continue;
                    kept.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, mesh.SurfaceGetArrays(s));
                    kept.SurfaceSetMaterial(kept.GetSurfaceCount() - 1, instance.GetSurfaceOverrideMaterial(s) ?? mesh.SurfaceGetMaterial(s));
                }
                instance.Mesh = kept;
            }
            GD.Print($"VEGETATION masque {instance.Name} surfaces={hit.Count}");
        }
    }

    private static string MaterialName(MeshInstance3D instance, Mesh mesh, int surface)
    {
        string over = instance.GetSurfaceOverrideMaterial(surface)?.ResourceName ?? "";
        return over != "" ? over : mesh.SurfaceGetMaterial(surface)?.ResourceName ?? "";
    }

    private void Build(JsonElement trees, string library)
    {
        Dictionary<(string Species, int Variant), List<TreeData>> byVariant = [];
        Dictionary<(string, int), Model?> models = [];
        foreach (JsonElement tree in trees.EnumerateArray())
        {
            string species = tree.GetProperty("species").GetString() ?? "";
            int variant = tree.GetProperty("variant").GetInt32();
            if (!models.TryGetValue((species, variant), out Model? model))
                models[(species, variant)] = model = LoadModel(library, species, variant);
            if (model is null) continue;
            float height = tree.GetProperty("heightM").GetSingle(), rMax = tree.GetProperty("rMaxM").GetSingle();
            float scale = Math.Clamp(MathF.Min(height / model.HeightM, rMax / model.CrownRadiusM), MinScale, MaxScale);
            // Le plancher d'échelle ne doit pas rentrer la couronne dans le couloir : on réduit encore, ou l'arbre reste caché.
            if (model.CrownRadiusM * scale > rMax) scale = rMax / model.CrownRadiusM >= MinHardScale ? rMax / model.CrownRadiusM : 0f;
            Vector3 foot = new(tree.GetProperty("x").GetSingle(), tree.GetProperty("y").GetSingle(), tree.GetProperty("z").GetSingle());
            if (!byVariant.TryGetValue((species, variant), out List<TreeData>? list)) byVariant[(species, variant)] = list = [];
            list.Add(new TreeData(foot, Mathf.DegToRad(tree.GetProperty("yawDeg").GetSingle()), scale, model.CrownRadiusM * scale));
        }

        int shadowLod = RenderQualitySettings.VegetationShadowLod;
        foreach (((string species, int variant), List<TreeData> list) in byVariant)
        {
            Model model = models[(species, variant)]!;
            Group group = new()
            {
                Model = model, Trees = list, Nodes = new MultiMeshInstance3D[Levels], Buffers = new float[Levels][],
                Counts = new int[Levels], Dirty = new bool[Levels], Level = Enumerable.Repeat(Hidden - 1, list.Count).ToArray()
            };
            for (int level = 0; level < Levels; level++)
            {
                MultiMesh multimesh = new()
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
                    Mesh = model.Meshes[level], InstanceCount = list.Count, VisibleInstanceCount = 0
                };
                group.Buffers[level] = new float[list.Count * Stride];
                multimesh.Buffer = group.Buffers[level];
                multimesh.VisibleInstanceCount = 0;
                MultiMeshInstance3D node = new()
                {
                    Name = $"{species}_v{variant}_{LevelNames[level]}", Multimesh = multimesh, Layers = GrassBlades.RenderLayer,
                    CastShadow = level <= shadowLod ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
                    CustomAabb = new Aabb(new Vector3(-4000f, -200f, -4000f), new Vector3(8000f, 600f, 8000f))
                };
                group.Nodes[level] = node;
                AddChild(node);
            }
            _groups.Add(group);
            TreeCount += list.Count;
        }
    }

    private static Model? LoadModel(string library, string species, int variant)
    {
        string path = $"{library}/{species}/{species}_v{variant}.glb";
        if (ResourceLoader.Load<PackedScene>(path) is not { } scene)
        {
            GD.PushWarning($"VEGETATION modele absent : {path}");
            return null;
        }
        Node root = scene.Instantiate();
        try
        {
            ArrayMesh[] meshes = new ArrayMesh[Levels];
            MeshInstance3D? lod0 = root.FindChild(LevelNames[0], true, false) as MeshInstance3D;
            float height = lod0 is null ? 0f : Extra(lod0, "heightM"), crown = lod0 is null ? 0f : Extra(lod0, "crownRadiusM");
            if (height <= 0f || crown <= 0f)
            {
                GD.PushWarning($"VEGETATION extras heightM/crownRadiusM absents : {path}");
                return null;
            }
            for (int level = 0; level < Levels; level++)
            {
                if (root.FindChild(LevelNames[level], true, false) is not MeshInstance3D node || node.Mesh is not ArrayMesh source)
                {
                    GD.PushWarning($"VEGETATION niveau {LevelNames[level]} absent : {path}");
                    return null;
                }
                meshes[level] = (ArrayMesh)source.Duplicate();
                AssignMaterials(meshes[level], $"{library}/{species}", species, height);
            }
            return new Model { Species = species, Meshes = meshes, HeightM = height, CrownRadiusM = crown };
        }
        finally
        {
            root.Free();
        }
    }

    private static float Extra(Node node, string key)
    {
        if (node.HasMeta("extras") && node.GetMeta("extras").AsGodotDictionary() is { } extras && extras.TryGetValue(key, out Variant value))
            return value.AsSingle();
        return 0f;
    }

    private static readonly Dictionary<string, ShaderMaterial> MaterialCache = [];

    /// <summary>Un matériau par (essence, nom de surface) : textures partagées du dossier de l'essence.</summary>
    private static void AssignMaterials(ArrayMesh mesh, string folder, string species, float heightM)
    {
        for (int s = 0; s < mesh.GetSurfaceCount(); s++)
        {
            string name = mesh.SurfaceGetMaterial(s)?.ResourceName ?? "";
            string key = $"{species}/{name}";
            if (!MaterialCache.TryGetValue(key, out ShaderMaterial? material))
            {
                bool bark = name == "Bark";
                string texture = bark ? "bark.png" : name == "Moss" ? "moss.png" : species is "washingtonia" or "sabal" ? "fronds.png" : "leaves.png";
                material = new ShaderMaterial { Shader = GD.Load<Shader>(ShaderPath), ResourceName = key };
                material.SetShaderParameter("albedo_tex", GD.Load<Texture2D>($"{folder}/{texture}"));
                material.SetShaderParameter("leaf", !bark);
                material.SetShaderParameter("use_hash", RenderQualitySettings.Has(RenderFeature.AlphaHash));
                material.SetShaderParameter("wind", RenderQualitySettings.Has(RenderFeature.FoliageWind));
                material.SetShaderParameter("height_m", heightM);
                if (bark)
                {
                    material.SetShaderParameter("normal_tex", GD.Load<Texture2D>($"{folder}/bark_n.png"));
                    material.SetShaderParameter("use_normal", true);
                    material.SetShaderParameter("roughness_value", 0.9f);
                }
                MaterialCache[key] = material;
            }
            mesh.SurfaceSetMaterial(s, material);
        }
    }

    public override void _Process(double delta)
    {
        _clock += (float)delta;
        if (GetViewport()?.GetCamera3D() is not { } camera) return;
        Vector3 eye = ToLocal(camera.GlobalPosition);
        bool moved = float.IsNaN(_lastEye.X) || new Vector2(eye.X - _lastEye.X, eye.Z - _lastEye.Z).Length() > MoveMeters;
        if (_clock < UpdateSeconds && !moved) return;
        _clock = 0f;
        _lastEye = eye;
        Update(new Vector2(eye.X, eye.Z));
    }

    private void Update(Vector2 eye)
    {
        foreach (Group group in _groups)
        {
            for (int i = 0; i < group.Trees.Count; i++)
            {
                Vector3 foot = group.Trees[i].Foot;
                float distance = new Vector2(foot.X - eye.X, foot.Z - eye.Y).Length();
                int wanted = Hidden, current = group.Level[i];
                for (int level = 0; level < Levels && group.Trees[i].Scale > 0f; level++)
                    if (distance < _distances[level] * (1f + (level == current ? Hysteresis : 0f))) { wanted = level; break; }
                if (wanted == current) continue;
                if (current >= 0) group.Dirty[current] = true;
                if (wanted >= 0) group.Dirty[wanted] = true;
                group.Level[i] = wanted;
            }
            for (int level = 0; level < Levels; level++)
                if (group.Dirty[level]) Upload(group, level);
        }
        _counts["lod0"] = _counts["lod1"] = _counts["lod2"] = _counts["caches"] = 0;
        foreach (Group group in _groups)
            foreach (int level in group.Level)
                _counts[level < 0 ? "caches" : LevelNames[level].ToLowerInvariant()]++;
    }

    private static void Upload(Group group, int level)
    {
        float[] buffer = group.Buffers[level];
        int n = 0;
        for (int i = 0; i < group.Trees.Count; i++)
        {
            if (group.Level[i] != level) continue;
            TreeData tree = group.Trees[i];
            float c = MathF.Cos(tree.YawRad) * tree.Scale, s = MathF.Sin(tree.YawRad) * tree.Scale;
            int o = n * Stride;
            buffer[o] = c; buffer[o + 1] = 0f; buffer[o + 2] = s; buffer[o + 3] = tree.Foot.X;
            buffer[o + 4] = 0f; buffer[o + 5] = tree.Scale; buffer[o + 6] = 0f; buffer[o + 7] = tree.Foot.Y;
            buffer[o + 8] = -s; buffer[o + 9] = 0f; buffer[o + 10] = c; buffer[o + 11] = tree.Foot.Z;
            buffer[o + 12] = 1f; buffer[o + 13] = 0f; buffer[o + 14] = 0f; buffer[o + 15] = 0f;
            n++;
        }
        group.Counts[level] = n;
        MultiMesh multimesh = group.Nodes[level].Multimesh;
        multimesh.Buffer = buffer;
        multimesh.VisibleInstanceCount = n;
        group.Dirty[level] = false;
    }

    /// <summary>Pour le contrôle : comptes par niveau (<c>lod0</c>, <c>lod1</c>, <c>lod2</c>, <c>imp</c>, <c>caches</c>), <c>arbres</c> et <c>noeuds</c>.</summary>
    public Godot.Collections.Dictionary Stats()
    {
        Godot.Collections.Dictionary stats = new() { ["arbres"] = TreeCount, ["noeuds"] = MultiMeshCount };
        foreach ((string key, int value) in _counts) stats[key] = value;
        return stats;
    }

    /// <summary>Pour le contrôle : un <c>Vector3(x, rayon, z)</c> par arbre posé (rayon de couronne mis à l'échelle).</summary>
    public Godot.Collections.Array<Vector3> Crowns()
    {
        Godot.Collections.Array<Vector3> crowns = [];
        foreach (Group group in _groups)
            foreach (TreeData tree in group.Trees) crowns.Add(new Vector3(tree.Foot.X, tree.CrownRadius, tree.Foot.Z));
        return crowns;
    }

    /// <summary>Pour le contrôle : nombre de surfaces des matériaux remplacés encore visibles dans le décor.</summary>
    public int VisibleReplacedSurfaces(string[] replaced)
    {
        HashSet<string> names = [.. replaced];
        int visible = 0;
        foreach (MeshInstance3D instance in Descendants(GetParent()).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh || !instance.IsVisibleInTree()) continue;
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
                if (names.Contains(MaterialName(instance, mesh, s))) visible++;
        }
        return visible;
    }

    private static IEnumerable<Node> Descendants(Node root)
    {
        foreach (Node child in root.GetChildren())
        {
            yield return child;
            foreach (Node nested in Descendants(child)) yield return nested;
        }
    }
}
