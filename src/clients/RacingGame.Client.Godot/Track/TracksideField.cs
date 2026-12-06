using System.Text.Json;
using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Objets de bord de piste (pneus, glissières, poteaux) : lit trackside.json et dressing.json et pose les instances en
/// <see cref="MultiMeshInstance3D"/> par (objet, cellule de 25 m, niveau). Le niveau est choisi par la plage de visibilité
/// (LOD0 de 0 à 30 m, LOD1 de 30 à 90 m, LOD2 au-delà, sans ombre). La teinte de chaque instance multiplie l'albédo.
/// </summary>
internal sealed partial class TracksideField : Node3D
{
    internal const string FileName = "trackside.json";
    /// <summary>Habillage (camping, panneaux, postes, écrans) : même schéma, généré par place_dressing.py.</summary>
    internal const string DressingFileName = "dressing.json";
    /// <summary>Silhouettes d'immeubles lointaines : même schéma, généré par place_horizon.py.</summary>
    internal const string HorizonFileName = "horizon.json";
    /// <summary>Bibliothèque commune : content/trackside, reliée au projet par une jonction.</summary>
    internal const string Library = "res://trackside";
    private const float CellMeters = 25f, Lod0End = 30f, Lod1End = 90f;
    /// <summary>Piles de pneus : (x, z) à 0,15 m près ; LOD0 jusqu'à 25 m, LOD1 jusqu'à 60 m, colonne au-delà (cellules de 100 m).</summary>
    private const float PileTolerance = 0.15f, PileLod0End = 25f, PileLod1End = 60f, StackCellMeters = 100f;
    private const string TyreAsset = "tyre", StackAsset = "tyre_stack";
    private const float TyreHeight = 0.22f, StackRadiusRatio = 0.325f / 0.327f;
    private static readonly string[] LevelNames = ["LOD0", "LOD1", "LOD2"];

    private readonly record struct Instance(Transform3D Transform, Color Tint);

    private readonly Dictionary<string, Mesh[]?> _models = [];
    /// <summary>Distances de changement de niveau par objet (clé <c>lodMeters</c> de assets.json : fin du LOD0, fin du LOD1) ; défaut : constantes ci-dessus.</summary>
    private readonly Dictionary<string, (float Lod0, float Lod1)> _lodMeters = [];
    private readonly HashSet<string> _missing = [];

    /// <summary>Nombre total d'instances posées.</summary>
    internal int InstanceCount { get; private set; }

    /// <summary>Nombre de <see cref="MultiMeshInstance3D"/> créés.</summary>
    internal int MultiMeshCount { get; private set; }

    /// <summary>Nombre de piles de pneus remplacées au loin par une colonne <c>tyre_stack</c>.</summary>
    internal int StackCount { get; private set; }

    /// <summary>Nombre de pneus appartenant à une pile.</summary>
    internal int PileTyreCount { get; private set; }

    private readonly List<Vector4> _columns = [];

    internal TracksideField() => Name = "TracksideField";

    /// <summary>Sans trackside.json, dressing.json ni horizon.json : null et aucun effet. Appelé après la végétation.</summary>
    public static TracksideField? TryAttach(Node3D visual, string packageDirectory)
    {
        List<JsonElement> instances = [];
        bool found = false;
        foreach (string name in new[] { FileName, DressingFileName, HorizonFileName })
        {
            string path = packageDirectory.PathJoin(name);
            if (!global::Godot.FileAccess.FileExists(path)) continue;
            try
            {
                using global::Godot.FileAccess file = global::Godot.FileAccess.Open(path, global::Godot.FileAccess.ModeFlags.Read);
                JsonElement root = JsonDocument.Parse(file.GetAsText()).RootElement.Clone();
                instances.AddRange(root.GetProperty("instances").EnumerateArray());
                found = true;
            }
            catch (JsonException ex)
            {
                GD.PushWarning($"{path} is unreadable: {ex.Message}");
            }
        }
        if (!found) return null;
        TracksideField field = new();
        field.ReadLodMeters();
        field.Build(instances);
        visual.AddChild(field);
        GD.Print($"TRACKSIDE {packageDirectory.TrimEnd('/').GetFile()} instances={field.InstanceCount} noeuds={field.MultiMeshCount}");
        return field;
    }

    private void Build(List<JsonElement> instances)
    {
        Dictionary<(string Asset, int CellX, int CellZ), List<Instance>> cells = [];
        List<Instance> tyres = [];
        bool stacks = Models(TyreAsset, out _) && Models(StackAsset, out _);
        foreach (JsonElement item in instances)
        {
            string asset = item.GetProperty("asset").GetString() ?? "";
            if (!Models(asset, out _)) continue;
            Vector3 at = new(item.GetProperty("x").GetSingle(), item.GetProperty("y").GetSingle(), item.GetProperty("z").GetSingle());
            float yaw = Mathf.DegToRad(item.GetProperty("yawDeg").GetSingle());
            JsonElement s = item.GetProperty("scale"), t = item.GetProperty("tint");
            Basis rotation = new(Vector3.Up, yaw);
            Basis basis = new(rotation.Column0 * s[0].GetSingle(), rotation.Column1 * s[1].GetSingle(), rotation.Column2 * s[2].GetSingle());
            Color tint = new(t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle());
            if (stacks && asset == TyreAsset)
            {
                tyres.Add(new Instance(new Transform3D(basis, at), tint));
                continue;
            }
            var key = (asset, (int)MathF.Floor(at.X / CellMeters), (int)MathF.Floor(at.Z / CellMeters));
            if (!cells.TryGetValue(key, out List<Instance>? list)) cells[key] = list = [];
            list.Add(new Instance(new Transform3D(basis, at), tint));
        }

        if (tyres.Count > 0) BuildTyres(tyres, cells);

        foreach (((string asset, int cx, int cz), List<Instance> list) in cells)
        {
            Mesh[] meshes = _models[asset]!;
            (float lod0End, float lod1End) = _lodMeters.TryGetValue(asset, out var custom) ? custom : (Lod0End, Lod1End);
            Vector3 origin = new((cx + 0.5f) * CellMeters, 0f, (cz + 0.5f) * CellMeters);
            for (int level = 0; level < LevelNames.Length; level++)
            {
                MultiMesh multimesh = new()
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
                    Mesh = meshes[level], InstanceCount = list.Count
                };
                for (int i = 0; i < list.Count; i++)
                {
                    multimesh.SetInstanceTransform(i, new Transform3D(list[i].Transform.Basis, list[i].Transform.Origin - origin));
                    multimesh.SetInstanceColor(i, list[i].Tint);
                }
                AddChild(new MultiMeshInstance3D
                {
                    Name = $"{asset}_{cx}_{cz}_{LevelNames[level]}", Multimesh = multimesh, Position = origin,
                    VisibilityRangeBegin = level == 0 ? 0f : level == 1 ? lod0End : lod1End,
                    VisibilityRangeEnd = level == 0 ? lod0End : level == 1 ? lod1End : 0f,
                    VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled,
                    CastShadow = level < 2 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
                });
                MultiMeshCount++;
            }
            InstanceCount += list.Count;
        }
    }

    /// <summary>
    /// Regroupe les pneus en piles (au moins 2 pneus à 0,15 m en (x, z)) : les pneus isolés suivent la règle générale
    /// (cellules « cells »), les pneus de pile ont leurs propres distances et une colonne <c>tyre_stack</c> au-delà de 60 m.
    /// </summary>
    private void BuildTyres(List<Instance> tyres, Dictionary<(string Asset, int CellX, int CellZ), List<Instance>> cells)
    {
        float scale = RenderQualitySettings.Current == RenderQuality.Ultra ? 1.5f : 1f;
        Dictionary<(int, int), List<int>> grid = [];
        for (int i = 0; i < tyres.Count; i++)
        {
            Vector3 o = tyres[i].Transform.Origin;
            var gk = ((int)MathF.Floor(o.X / PileTolerance), (int)MathF.Floor(o.Z / PileTolerance));
            if (!grid.TryGetValue(gk, out List<int>? bucket)) grid[gk] = bucket = [];
            bucket.Add(i);
        }
        bool[] taken = new bool[tyres.Count];
        Dictionary<(int, int), List<List<int>>> stackCells = [];
        Dictionary<(int, int), List<Instance>> pileTyres = [];
        for (int i = 0; i < tyres.Count; i++)
        {
            if (taken[i]) continue;
            Vector3 o = tyres[i].Transform.Origin;
            List<int> pile = [];
            int gx = (int)MathF.Floor(o.X / PileTolerance), gz = (int)MathF.Floor(o.Z / PileTolerance);
            for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            {
                if (!grid.TryGetValue((gx + dx, gz + dz), out List<int>? bucket)) continue;
                foreach (int j in bucket)
                {
                    if (taken[j]) continue;
                    Vector3 p = tyres[j].Transform.Origin;
                    if (MathF.Abs(p.X - o.X) <= PileTolerance && MathF.Abs(p.Z - o.Z) <= PileTolerance) pile.Add(j);
                }
            }
            foreach (int j in pile) taken[j] = true;
            if (pile.Count < 2)
            {
                var key = (TyreAsset, (int)MathF.Floor(o.X / CellMeters), (int)MathF.Floor(o.Z / CellMeters));
                if (!cells.TryGetValue(key, out List<Instance>? list)) cells[key] = list = [];
                list.Add(tyres[i]);
                continue;
            }
            var cell = ((int)MathF.Floor(o.X / StackCellMeters), (int)MathF.Floor(o.Z / StackCellMeters));
            if (!stackCells.TryGetValue(cell, out List<List<int>>? piles)) stackCells[cell] = piles = [];
            piles.Add(pile);
            if (!pileTyres.TryGetValue(cell, out List<Instance>? members)) pileTyres[cell] = members = [];
            foreach (int j in pile) members.Add(tyres[j]);
            PileTyreCount += pile.Count;
        }

        Mesh[] tyreMeshes = _models[TyreAsset]!;
        Mesh stackMesh = _models[StackAsset]![0];
        foreach (((int cx, int cz), List<List<int>> piles) in stackCells)
        {
            Vector3 origin = new((cx + 0.5f) * StackCellMeters, 0f, (cz + 0.5f) * StackCellMeters);
            MultiMesh columns = new()
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = stackMesh, InstanceCount = piles.Count
            };
            for (int k = 0; k < piles.Count; k++)
            {
                Vector3 centre = Vector3.Zero, size = Vector3.Zero;
                Color tint = new(0, 0, 0);
                float bottom = float.MaxValue, top = float.MinValue, yaw = 0f;
                foreach (int j in piles[k])
                {
                    Transform3D t = tyres[j].Transform;
                    centre += t.Origin;
                    size += t.Basis.Scale;
                    tint += tyres[j].Tint;
                    bottom = MathF.Min(bottom, t.Origin.Y);
                    top = MathF.Max(top, t.Origin.Y + TyreHeight * t.Basis.Scale.Y);
                    yaw = MathF.Atan2(-t.Basis.Column0.Z, t.Basis.Column0.X);
                }
                float n = piles[k].Count;
                centre /= n; size /= n; tint = new Color(tint.R / n, tint.G / n, tint.B / n);
                Basis basis = new Basis(Vector3.Up, yaw).Scaled(new Vector3(size.X * StackRadiusRatio, top - bottom, size.Z * StackRadiusRatio));
                columns.SetInstanceTransform(k, new Transform3D(basis, new Vector3(centre.X - origin.X, bottom, centre.Z - origin.Z)));
                columns.SetInstanceColor(k, tint);
                _columns.Add(new Vector4(centre.X, centre.Z, bottom, top - bottom));
            }
            AddChild(new MultiMeshInstance3D
            {
                Name = $"{StackAsset}_{cx}_{cz}", Multimesh = columns, Position = origin,
                VisibilityRangeBegin = PileLod1End * scale, VisibilityRangeEnd = 0f,
                VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On
            });
            MultiMeshCount++;
            StackCount += piles.Count;

            // Pneus de la pile : plus de LOD2 (la colonne le remplace), un LOD1 plus court.
            Dictionary<(int, int), List<Instance>> subCells = [];
            foreach (Instance inst in pileTyres[(cx, cz)])
            {
                var sub = ((int)MathF.Floor(inst.Transform.Origin.X / CellMeters), (int)MathF.Floor(inst.Transform.Origin.Z / CellMeters));
                if (!subCells.TryGetValue(sub, out List<Instance>? l)) subCells[sub] = l = [];
                l.Add(inst);
            }
            foreach (((int sx, int sz), List<Instance> list) in subCells)
            {
                Vector3 subOrigin = new((sx + 0.5f) * CellMeters, 0f, (sz + 0.5f) * CellMeters);
                for (int level = 0; level < 2; level++)
                {
                    MultiMesh multimesh = new()
                    {
                        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
                        Mesh = tyreMeshes[level], InstanceCount = list.Count
                    };
                    for (int i = 0; i < list.Count; i++)
                    {
                        multimesh.SetInstanceTransform(i, new Transform3D(list[i].Transform.Basis, list[i].Transform.Origin - subOrigin));
                        multimesh.SetInstanceColor(i, list[i].Tint);
                    }
                    AddChild(new MultiMeshInstance3D
                    {
                        Name = $"{TyreAsset}_pile_{cx}_{cz}_{sx}_{sz}_{LevelNames[level]}", Multimesh = multimesh, Position = subOrigin,
                        VisibilityRangeBegin = level == 0 ? 0f : PileLod0End * scale,
                        VisibilityRangeEnd = (level == 0 ? PileLod0End : PileLod1End) * scale,
                        VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled,
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.On
                    });
                    MultiMeshCount++;
                }
                InstanceCount += list.Count;
            }
        }
    }

    private void ReadLodMeters()
    {
        string path = $"{Library}/assets.json";
        if (!global::Godot.FileAccess.FileExists(path)) return;
        try
        {
            using global::Godot.FileAccess file = global::Godot.FileAccess.Open(path, global::Godot.FileAccess.ModeFlags.Read);
            foreach (JsonElement asset in JsonDocument.Parse(file.GetAsText()).RootElement.GetProperty("assets").EnumerateArray())
            {
                if (!asset.TryGetProperty("lodMeters", out JsonElement lod) || lod.GetArrayLength() != 2) continue;
                _lodMeters[asset.GetProperty("id").GetString() ?? ""] = (lod[0].GetSingle(), lod[1].GetSingle());
            }
        }
        catch (JsonException ex)
        {
            GD.PushWarning($"{path} is unreadable: {ex.Message}");
        }
    }

    private bool Models(string asset, out Mesh[]? meshes)
    {
        if (_models.TryGetValue(asset, out meshes)) return meshes is not null;
        meshes = _models[asset] = Load(asset);
        return meshes is not null;
    }

    private static Mesh[]? Load(string asset)
    {
        string path = $"{Library}/{asset}/{asset}.glb";
        if (ResourceLoader.Load<PackedScene>(path) is not { } scene)
        {
            GD.PushWarning($"TRACKSIDE modele absent : {path}");
            return null;
        }
        Node root = scene.Instantiate();
        try
        {
            Mesh[] meshes = new Mesh[LevelNames.Length];
            for (int level = 0; level < meshes.Length; level++)
            {
                if (root.FindChild(LevelNames[level], true, false) is not MeshInstance3D node || node.Mesh is not ArrayMesh source)
                {
                    GD.PushWarning($"TRACKSIDE niveau {LevelNames[level]} absent : {path}");
                    return null;
                }
                ArrayMesh copy = asset == TracksideFlag.Asset ? TracksideFlag.AnimatedCopy(source) : (ArrayMesh)source.Duplicate();
                for (int s = 0; s < copy.GetSurfaceCount(); s++)
                {
                    if (asset == TracksideFlag.Asset && copy.SurfaceGetMaterial(s)?.ResourceName == TracksideFlag.MaterialName)
                    {
                        copy.SurfaceSetMaterial(s, TracksideFlag.Create(Library));
                        continue;
                    }
                    if (TracksideSway.Applies(asset))
                    {
                        copy.SurfaceSetMaterial(s, TracksideSway.Create(Library, asset));
                        continue;
                    }
                    if (copy.SurfaceGetMaterial(s) is BaseMaterial3D material)
                    {
                        BaseMaterial3D tinted = (BaseMaterial3D)material.Duplicate();
                        tinted.VertexColorUseAsAlbedo = true;
                        ApplyTextures(tinted, asset);
                        copy.SurfaceSetMaterial(s, tinted);
                    }
                }
                meshes[level] = copy;
            }
            return meshes;
        }
        finally
        {
            root.Free();
        }
    }

    /// <summary>
    /// Textures d'un objet à plusieurs matériaux : un matériau nommé <c>&lt;objet&gt;_&lt;nom&gt;</c> reçoit <c>&lt;objet&gt;_&lt;nom&gt;_albedo.png</c>,
    /// <c>_n.png</c> (normale) et <c>_r.png</c> (rugosité) du dossier de l'objet. Les objets à matériau unique (pneu, glissière...) restent unis.
    /// </summary>
    private static void ApplyTextures(BaseMaterial3D material, string asset)
    {
        string name = material.ResourceName;
        if (name.Length == 0 || name == asset || !name.StartsWith(asset + "_", StringComparison.Ordinal)) return;
        string stem = $"{Library}/{asset}/{name}";
        if (ResourceLoader.Exists($"{stem}_albedo.png")) material.AlbedoTexture = ResourceLoader.Load<Texture2D>($"{stem}_albedo.png");
        if (ResourceLoader.Exists($"{stem}_n.png"))
        {
            material.NormalEnabled = true;
            material.NormalTexture = ResourceLoader.Load<Texture2D>($"{stem}_n.png");
        }
        if (ResourceLoader.Exists($"{stem}_r.png"))
        {
            material.Roughness = 1f;
            material.RoughnessTexture = ResourceLoader.Load<Texture2D>($"{stem}_r.png");
        }
    }

    /// <summary>Pour le contrôle : colonnes <c>tyre_stack</c> posées, (x, z, altitude de la base, hauteur) en repère du circuit.</summary>
    public global::Godot.Collections.Array<Vector4> Columns() => [.. _columns];

    /// <summary>Pour le contrôle : instances posées et nombre de <see cref="MultiMeshInstance3D"/>.</summary>
    public global::Godot.Collections.Dictionary Stats() => new() { ["instances"] = InstanceCount, ["noeuds"] = MultiMeshCount, ["colonnes"] = StackCount, ["pneusPile"] = PileTyreCount };
}
