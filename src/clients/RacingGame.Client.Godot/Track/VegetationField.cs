using System.Text.Json;
using Godot;
using RacingGame.Client.Godot.Look;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Arbres 3D d'un circuit : lit vegetation.json, masque les cartes d'arbres du visuel et
/// pose les arbres en <see cref="MultiMeshInstance3D"/> par (essence, variante, niveau). Le niveau (LOD0 à LOD2) est choisi
/// par le CPU à 10 Hz, ou dès que la caméra a bougé de plus de 4 m ; au-delà de la dernière distance (infinie dans les réglages livrés), l'arbre est caché.
/// Calque de rendu partagé avec <see cref="GrassBlades"/> : exclu des rétroviseurs. Quatrième niveau : imposteur (quad à 8 vues). Fondu tramé de 0,3 s entre niveaux.
/// </summary>
internal sealed partial class VegetationField : Node3D
{
    /// <summary>Bibliothèque commune des essences : content/vegetation, reliée au projet par une jonction.</summary>
    internal const string Library = "res://vegetation";
    internal const string ShaderPath = "res://Track/Vegetation.gdshader", ImpostorShaderPath = "res://Track/VegetationImpostor.gdshader";
    private const float UpdateSeconds = 0.1f, MoveMeters = 4f, Hysteresis = 0.05f, FadeSeconds = 0.3f;
    private const int Levels = 4, Stride = 16, Impostor = 3;
    private const int Hidden = -1;
    // Emplacement libre d'un tampon : arbre de taille nulle, sous le sol (fini, pour le balancement du shader).
    private const float HoleScale = 1e-6f, HoleY = -1000f;

    private static readonly string[] LevelNames = ["LOD0", "LOD1", "LOD2", "IMP"];

    private sealed class Model
    {
        public required string Species;
        public required Mesh[] Meshes;
        public float HeightM, CrownRadiusM, ImpostorSizeM;
    }

    /// <summary>Modèle nu d'un groupe (<c>_v&lt;k&gt;_bare.glb</c>), chargé au premier besoin ; null : absent, la variante feuillue reste (cuisson Blender à faire).</summary>
    private sealed class BareState
    {
        public Model? Model;
        public bool Tried, Shown;
    }

    private readonly record struct TreeData(Vector3 Foot, float YawRad, float Scale, float CrownRadius);

    private sealed class Group
    {
        public required Model Model;
        public required List<TreeData> Trees;
        public required MultiMeshInstance3D[] Nodes;
        public required float[][] Buffers;
        public required int[] Counts;
        public required int[][] Slots;
        public required bool[][] Used;
        public required bool[] Dirty;
        public required int[] Level;
        public required int[] Previous;
        public required float[] Fade;
        public bool Fading;
        public required int Variant;
        public readonly BareState Bare = new();
    }

    private readonly List<Group> _groups = [];
    private float[] _distances = RenderQualitySettings.VegetationLodDistances;
    private int _shadowLod = RenderQualitySettings.VegetationShadowLod;
    private readonly Dictionary<string, int> _counts = new() { ["lod0"] = 0, ["lod1"] = 0, ["lod2"] = 0, ["imp"] = 0, ["caches"] = 0 };
    private float _clock = UpdateSeconds;
    private Vector3 _lastEye = new(float.NaN, 0f, 0f);

    /// <summary>Nombre total d'arbres posés.</summary>
    internal int TreeCount { get; private set; }

    /// <summary>Nombre de <see cref="MultiMeshInstance3D"/> créés.</summary>
    internal int MultiMeshCount => _groups.Sum(g => g.Nodes.Length);

    internal VegetationField() => Name = "VegetationField";

    /// <summary>Sans vegetation.json : null et aucun effet. Appelé après les matériaux du circuit.</summary>
    public static VegetationField? TryAttach(Node3D visual, string packageDirectory, StageSceneInfo scene)
    {
        if (scene.Plants.Count == 0 && scene.ReplacedMaterials.Count == 0)
        {
            SeasonLook.UseForest([]);
            return null;
        }
        HashSet<string> replaced = [.. scene.ReplacedMaterials];
        MaskCards(visual, replaced);

        UseSpecies(scene);
        VegetationField field = new();
        field.UseHighTuning(scene.Values.VegetationHigh);
        field.Build(scene.Plants, Library);
        field.SetAlphaFloor(scene.Look.Vegetation?.AlphaCutoffFloor ?? 0f);
        field.ApplySeason();
        SeasonLook.UseForest(field._groups.GroupBy(g => g.Model.Species).Where(g => speciesRanks.ContainsKey(g.Key)).Select(g => (g.Key, speciesRanks[g.Key], g.Sum(x => x.Trees.Count))));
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

    private void Build(IReadOnlyList<PlantInfo> trees, string library)
    {
        Dictionary<(string Species, int Variant), List<TreeData>> byVariant = [];
        Dictionary<(string, int), Model?> models = [];
        foreach (PlantInfo tree in trees)
        {
            string species = tree.Species;
            int variant = tree.Variant;
            if (!models.TryGetValue((species, variant), out Model? model))
                models[(species, variant)] = model = LoadModel(library, species, variant);
            if (model is null) continue;
            // Échelle (plancher compris) et pose : calculées par la description du cœur.
            float scale = tree.Scale;
            Vector3 foot = CoordinateConverter.ToGodotPosition(tree.PositionMeters);
            if (!byVariant.TryGetValue((species, variant), out List<TreeData>? list)) byVariant[(species, variant)] = list = [];
            list.Add(new TreeData(foot, tree.YawRad, scale, model.CrownRadiusM * scale));
        }

        foreach (((string species, int variant), List<TreeData> list) in byVariant)
        {
            Model model = models[(species, variant)]!;
            Group group = new()
            {
                Model = model, Trees = list, Nodes = new MultiMeshInstance3D[Levels], Buffers = new float[Levels][],
                Counts = new int[Levels], Slots = new int[Levels][], Used = new bool[Levels][], Dirty = new bool[Levels], Level = Enumerable.Repeat(Hidden - 1, list.Count).ToArray(),
                Previous = Enumerable.Repeat(Hidden, list.Count).ToArray(), Fade = Enumerable.Repeat(1f, list.Count).ToArray(), Variant = variant
            };
            for (int level = 0; level < Levels; level++)
            {
                MultiMesh multimesh = new()
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
                    Mesh = model.Meshes[level], InstanceCount = list.Count, VisibleInstanceCount = 0
                };
                group.Buffers[level] = new float[list.Count * Stride];
                group.Slots[level] = Enumerable.Repeat(-1, list.Count).ToArray();
                group.Used[level] = new bool[list.Count];
                multimesh.Buffer = group.Buffers[level];
                multimesh.VisibleInstanceCount = 0;
                MultiMeshInstance3D node = new()
                {
                    Name = $"{species}_v{variant}_{LevelNames[level]}", Multimesh = multimesh, Layers = GrassBlades.RenderLayer,
                    CastShadow = level <= _shadowLod && level < Impostor ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
                    CustomAabb = new Aabb(new Vector3(-4000f, -200f, -4000f), new Vector3(8000f, 600f, 8000f))
                };
                group.Nodes[level] = node;
                AddChild(node);
            }
            _groups.Add(group);
            TreeCount += list.Count;
        }
    }

    /// <summary><paramref name="bare"/> : variante nue (<c>_bare</c>, saisons) ; absente, null sans avertissement.</summary>
    private static Model? LoadModel(string library, string species, int variant, bool bare = false)
    {
        string suffix = bare ? "_bare" : "";
        string path = $"{library}/{species}/{species}_v{variant}{suffix}.glb";
        if (bare && !ResourceLoader.Exists(path)) return null;
        if (ResourceLoader.Load<PackedScene>(path) is not { } scene)
        {
            if (!bare) GD.PushWarning($"VEGETATION modele absent : {path}");
            return null;
        }
        Node root = scene.Instantiate();
        try
        {
            Mesh[] meshes = new Mesh[Levels];
            MeshInstance3D? lod0 = root.FindChild(LevelNames[0], true, false) as MeshInstance3D;
            float height = lod0 is null ? 0f : Extra(lod0, "heightM"), crown = lod0 is null ? 0f : Extra(lod0, "crownRadiusM");
            if (height <= 0f || crown <= 0f)
            {
                GD.PushWarning($"VEGETATION extras heightM/crownRadiusM absents : {path}");
                return null;
            }
            float impostorSize = Extra(lod0!, "impostorSizeM");
            for (int level = 0; level < Impostor; level++)
            {
                if (root.FindChild(LevelNames[level], true, false) is not MeshInstance3D node || node.Mesh is not ArrayMesh source)
                {
                    GD.PushWarning($"VEGETATION niveau {LevelNames[level]} absent : {path}");
                    return null;
                }
                ArrayMesh copy = (ArrayMesh)source.Duplicate();
                AssignMaterials(copy, $"{library}/{species}", species, height);
                meshes[level] = copy;
            }
            if (impostorSize <= 0f)
            {
                GD.PushWarning($"VEGETATION impostorSizeM absent : {path}");
                return null;
            }
            string atlas = $"{library}/{species}/{species}_v{variant}_imp{suffix}";
            if (bare && !ResourceLoader.Exists($"{atlas}.png")) atlas = $"{library}/{species}/{species}_v{variant}_imp";
            ShaderMaterial impostor = new() { Shader = GD.Load<Shader>(ImpostorShaderPath), ResourceName = $"{species}_v{variant}_imp{suffix}" };
            impostor.SetShaderParameter("atlas_tex", GD.Load<Texture2D>($"{atlas}.png"));
            impostor.SetShaderParameter("atlas_n_tex", GD.Load<Texture2D>($"{atlas}_n.png"));
            impostor.SetShaderParameter("use_hash", RenderQualitySettings.Has(RenderFeature.AlphaHash));
            impostor.SetShaderParameter("wind", RenderQualitySettings.Has(RenderFeature.WindImpostors));
            impostor.SetShaderParameter("height_m", height);
            meshes[Impostor] = new QuadMesh { Size = new Vector2(impostorSize, impostorSize), CenterOffset = new Vector3(0f, impostorSize * 0.5f, 0f), Material = impostor };
            return new Model { Species = species, Meshes = meshes, HeightM = height, CrownRadiusM = crown, ImpostorSizeM = impostorSize };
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
    private static Dictionary<string, Foliage> foliageBySpecies = [];

    /// <summary>Feuillage d'une essence publié par l'hôte (<see cref="StageSceneInfo.SpeciesFoliage"/> et <see cref="StageSceneInfo.SpeciesLooks"/>) : texture (palmes ou feuilles),
    /// puis en option carte de normales, <c>fixedCardNormals</c> (même normale sur les deux faces des cartes) et <c>alphaMipScale</c> (gain d'alpha par mipmap).</summary>
    private readonly record struct Foliage(string Texture, string? Normal, bool FixedCardNormals, float? AlphaMipScale, string? BloomTexture = null, Color? BloomColor = null);

    private static void UseSpecies(StageSceneInfo scene)
    {
        foliageBySpecies = scene.SpeciesFoliage.ToDictionary(p => p.Key, p =>
        {
            scene.SpeciesLooks.TryGetValue(p.Key, out SpeciesLookInfo look);
            Color? bloomColor = look.BloomColor is { Length: 3 } c ? new Color(c[0], c[1], c[2]) : null;
            return new Foliage(p.Value, look.Normal, look.FixedCardNormals, look.AlphaMipScale, look.BloomTexture, bloomColor);
        });
        // Rang d'une essence dans species.json (indice de SeasonView) : ordre de publication du registre.
        speciesRanks = scene.SpeciesFoliage.Keys.Select((id, rank) => (id, rank)).ToDictionary(p => p.id, p => p.rank);
    }

    private static Dictionary<string, int> speciesRanks = [];

    /// <summary>Atlas fleuri d'une essence : <c>res://vegetation/&lt;bloomTexture&gt;</c> ; null si l'essence n'en a pas ou si le fichier manque (importé ou non).</summary>
    private static Texture2D? FoliageBloomTexture(Foliage foliage)
    {
        if (foliage.BloomTexture is not { } file) return null;
        string path = $"{Library}/{file}";
        return ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
    }

    private static Foliage FoliageOf(string species)
    {
        if (foliageBySpecies.TryGetValue(species, out Foliage foliage)) return foliage;
        GD.PushWarning($"{species} is missing from the published species: leaves.png used.");
        return new Foliage("leaves.png", null, false, null);
    }

    /// <summary>Un matériau par (essence, nom de surface) : textures partagées du dossier de l'essence.</summary>
    private static void AssignMaterials(ArrayMesh mesh, string folder, string species, float heightM)
    {
        for (int s = 0; s < mesh.GetSurfaceCount(); s++)
        {
            string name = mesh.SurfaceGetMaterial(s)?.ResourceName ?? "";
            string key = $"{species}/{name}";
            if (!MaterialCache.TryGetValue(key, out ShaderMaterial? material))
            {
                bool bark = name == "Bark", moss = name == "Moss";
                Foliage foliage = FoliageOf(species);
                string texture = bark ? "bark.png" : moss ? "moss.png" : foliage.Texture;
                material = new ShaderMaterial { Shader = GD.Load<Shader>(ShaderPath), ResourceName = key };
                material.SetShaderParameter("albedo_tex", GD.Load<Texture2D>($"{folder}/{texture}"));
                material.SetShaderParameter("leaf", !bark);
                material.SetShaderParameter("use_hash", RenderQualitySettings.Has(RenderFeature.AlphaHash));
                material.SetShaderParameter("wind", RenderQualitySettings.Has(RenderFeature.WindTrees));
                material.SetShaderParameter("wind_branches", RenderQualitySettings.Has(RenderFeature.WindBranches));
                material.SetShaderParameter("wake", RenderQualitySettings.Has(RenderFeature.WindWake));
                material.SetShaderParameter("height_m", heightM);
                material.SetShaderParameter("fixed_card_normals", !bark && foliage.FixedCardNormals);
                if (!bark && foliage.AlphaMipScale is { } mipGain) material.SetShaderParameter("alpha_mip_scale", mipGain);
                // Mousse des essences à normales fixes : moins de rétroéclairage, sinon elle vire au crème.
                if (moss && foliage.FixedCardNormals) material.SetShaderParameter("backlight_scale", 0.2f);
                string? normalMap = bark ? "bark_n.png" : moss ? null : foliage.Normal;
                if (normalMap is not null)
                {
                    material.SetShaderParameter("normal_tex", GD.Load<Texture2D>($"{folder}/{normalMap}"));
                    material.SetShaderParameter("use_normal", true);
                    material.SetShaderParameter("roughness_value", bark ? 0.9f : 0.85f);
                }
                // Floraison : atlas fleuri de même découpe que l'atlas feuillu (bloomTexture de phenology.json) ; absent du disque : teinte bloomColor.
                if (!bark && !moss && FoliageBloomTexture(foliage) is { } bloomTexture)
                {
                    material.SetShaderParameter("season_bloom_tex", bloomTexture);
                    material.SetShaderParameter("season_bloom_tex_on", true);
                }
                MaterialCache[key] = material;
            }
            mesh.SurfaceSetMaterial(s, material);
        }
    }

    public override void _Process(double delta)
    {
        if (_seasonVersion != SeasonLook.Version) ApplySeason();
        _clock += (float)delta;
        if (GetViewport()?.GetCamera3D() is not { } camera) return;
        AdvanceFades((float)delta);
        Vector3 eye = ToLocal(camera.GlobalPosition);
        bool moved = float.IsNaN(_lastEye.X) || new Vector2(eye.X - _lastEye.X, eye.Z - _lastEye.Z).Length() > MoveMeters;
        if (_clock < UpdateSeconds && !moved) return;
        _clock = 0f;
        _lastEye = eye;
        Update(new Vector2(eye.X, eye.Z));
    }

    /// <summary>Fait avancer les fondus en cours ; le niveau quitté disparaît des tampons quand le fondu est fini.</summary>
    private void AdvanceFades(float delta)
    {
        float step = delta / FadeSeconds;
        foreach (Group group in _groups)
        {
            if (!group.Fading) continue;
            bool any = false;
            for (int i = 0; i < group.Trees.Count; i++)
            {
                if (group.Fade[i] >= 1f) continue;
                group.Fade[i] += step;
                if (group.Level[i] >= 0) group.Dirty[group.Level[i]] = true;
                if (group.Previous[i] >= 0) group.Dirty[group.Previous[i]] = true;
                if (group.Fade[i] >= 1f) { group.Fade[i] = 1f; group.Previous[i] = Hidden; }
                else any = true;
            }
            group.Fading = any;
            for (int level = 0; level < Levels; level++)
                if (group.Dirty[level]) Upload(group, level);
        }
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
                if (group.Previous[i] >= 0) group.Dirty[group.Previous[i]] = true;
                if (current >= 0) group.Dirty[current] = true;
                if (wanted >= 0) group.Dirty[wanted] = true;
                // Premier placement : sans fondu. Ensuite : le niveau quitté reste affiché pendant le fondu.
                bool first = current < Hidden;
                group.Previous[i] = first ? Hidden : current;
                group.Fade[i] = first ? 1f : 0f;
                group.Fading |= !first;
                group.Level[i] = wanted;
            }
            for (int level = 0; level < Levels; level++)
                if (group.Dirty[level]) Upload(group, level);
        }
        _counts["lod0"] = _counts["lod1"] = _counts["lod2"] = _counts["imp"] = _counts["caches"] = 0;
        foreach (Group group in _groups)
            foreach (int level in group.Level)
                _counts[level < 0 ? "caches" : LevelNames[level].ToLowerInvariant()]++;
    }

    /// <summary>
    /// Un arbre garde son emplacement dans le tampon tant qu'il reste dans le niveau : Godot calcule les vecteurs de
    /// mouvement par emplacement, et un arbre déplacé recevrait pendant une image le déplacement d'un voisin (FSR2 et flou
    /// de mouvement faussés, arbres qui papillotent). Un arbre qui sort laisse un trou, repris par le prochain entrant ;
    /// celui-ci arrive avec un fondu à 0, donc sans pixel affiché pendant l'image où son emplacement change de contenu.
    /// </summary>
    private static void Upload(Group group, int level)
    {
        float[] buffer = group.Buffers[level];
        int[] slots = group.Slots[level];
        bool[] used = group.Used[level];
        int free = 0;
        for (int i = 0; i < group.Trees.Count; i++)
        {
            bool entering = group.Level[i] == level, leaving = group.Previous[i] == level && group.Fade[i] < 1f;
            int slot = slots[i];
            if (!entering && !leaving)
            {
                if (slot < 0) continue;
                int hole = slot * Stride;
                Array.Clear(buffer, hole, Stride);
                buffer[hole] = buffer[hole + 5] = buffer[hole + 10] = HoleScale;
                buffer[hole + 7] = HoleY;
                used[slot] = false;
                slots[i] = -1;
                continue;
            }
            if (slot < 0)
            {
                while (used[free]) free++;
                slots[i] = slot = free;
                used[slot] = true;
            }
            TreeData tree = group.Trees[i];
            float c = MathF.Cos(tree.YawRad) * tree.Scale, s = MathF.Sin(tree.YawRad) * tree.Scale;
            int o = slot * Stride;
            buffer[o] = c; buffer[o + 1] = 0f; buffer[o + 2] = s; buffer[o + 3] = tree.Foot.X;
            buffer[o + 4] = 0f; buffer[o + 5] = tree.Scale; buffer[o + 6] = 0f; buffer[o + 7] = tree.Foot.Y;
            buffer[o + 8] = -s; buffer[o + 9] = 0f; buffer[o + 10] = c; buffer[o + 11] = tree.Foot.Z;
            // x = progression du fondu du nouveau niveau, y = 1 pour le niveau quitté (tramage complémentaire).
            buffer[o + 12] = group.Fade[i]; buffer[o + 13] = leaving && !entering ? 1f : 0f; buffer[o + 14] = 0f; buffer[o + 15] = 0f;
        }
        // Les trous de fin de tampon ne sont pas dessinés ; ceux du milieu attendent un entrant.
        int n = used.Length;
        while (n > 0 && !used[n - 1]) n--;
        group.Counts[level] = n;
        MultiMesh multimesh = group.Nodes[level].Multimesh;
        multimesh.Buffer = buffer;
        multimesh.VisibleInstanceCount = n;
        group.Dirty[level] = false;
    }

    /// <summary>Pour le contrôle : comptes par niveau (<c>lod0</c>, <c>lod1</c>, <c>lod2</c>, <c>imp</c>, <c>caches</c>), <c>arbres</c> et <c>noeuds</c>.</summary>
    public global::Godot.Collections.Dictionary Stats()
    {
        global::Godot.Collections.Dictionary stats = new() { ["arbres"] = TreeCount, ["noeuds"] = MultiMeshCount };
        foreach ((string key, int value) in _counts) stats[key] = value;
        return stats;
    }

    /// <summary>
    /// Pour le contrôle : uniformes de vent posés. <c>arbres</c> et <c>imposteurs</c> comptent les matériaux, <c>arbres_vent</c> et
    /// <c>imposteurs_vent</c> ceux dont <c>wind</c> est vrai (suit WindTrees et WindImpostors), <c>hauteur_ok</c> ceux dont <c>height_m</c> est positif.
    /// </summary>
    public global::Godot.Collections.Dictionary WindUniforms()
    {
        int trees = 0, treesOn = 0, imps = 0, impsOn = 0, heights = 0;
        foreach (ShaderMaterial material in MaterialCache.Values)
        {
            trees++;
            if (material.GetShaderParameter("wind").AsBool()) treesOn++;
            if (material.GetShaderParameter("height_m").AsSingle() > 0f) heights++;
        }
        HashSet<Material> seen = [];
        foreach (Group group in _groups)
        {
            if (group.Nodes[Impostor].Multimesh.Mesh is not QuadMesh { Material: ShaderMaterial quad } || !seen.Add(quad)) continue;
            imps++;
            if (quad.GetShaderParameter("wind").AsBool()) impsOn++;
            if (quad.GetShaderParameter("height_m").AsSingle() > 0f) heights++;
        }
        return new() { ["arbres"] = trees, ["arbres_vent"] = treesOn, ["imposteurs"] = imps, ["imposteurs_vent"] = impsOn, ["hauteur_ok"] = heights };
    }

    /// <summary>Pour le contrôle : un <c>Vector3(x, rayon, z)</c> par arbre posé (rayon de couronne mis à l'échelle).</summary>
    public global::Godot.Collections.Array<Vector3> Crowns()
    {
        global::Godot.Collections.Array<Vector3> crowns = [];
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
