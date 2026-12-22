using System.Text.Json;
using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Objets de bord de piste (pneus, glissières, poteaux) : lit trackside.json et dressing.json et pose les instances en
/// <see cref="MultiMeshInstance3D"/> par (objet, cellule de 25 m, niveau). Le niveau est choisi par la plage de visibilité
/// (LOD0 de 0 à 30 m, LOD1 de 30 à 90 m, LOD2 au-delà jusqu'à la limite TracksideFarLimit, sans ombre). La teinte de chaque instance multiplie l'albédo.
/// </summary>
internal sealed partial class TracksideField : Node3D
{
    /// <summary>Bibliothèque commune : content/trackside, reliée au projet par une jonction.</summary>
    internal const string Library = "res://trackside";
    // Cellule et fins de LOD par défaut : celles de la description du cœur (SceneRules).
    private const float CellMeters = SceneConstants.TracksideCellMeters;
    private static readonly float Lod0End = SceneConstants.TracksideNearLodMeters, Lod1End = SceneConstants.TracksideFarLodMeters;
    /// <summary>Piles de pneus : (x, z) à 0,15 m près ; LOD0 jusqu'à 25 m, LOD1 jusqu'à 60 m, colonne au-delà (cellules de 100 m).</summary>
    private const float PileTolerance = 0.15f, PileLod0End = 25f, PileLod1End = 60f, StackCellMeters = 100f;
    private const string TyreAsset = "tyre", StackAsset = "tyre_stack";
    private const float TyreHeight = 0.22f, StackRadiusRatio = 0.325f / 0.327f;
    private static readonly string[] LevelNames = ["LOD0", "LOD1", "LOD2"];

    private readonly record struct Instance(Transform3D Transform, Color Tint);

    private readonly Dictionary<string, Mesh[]?> _models = [];
    /// <summary>Distances de changement de niveau par objet (<see cref="TracksideModelInfo"/> publié par l'hôte : fin du LOD0, fin du LOD1) ; défaut : constantes ci-dessus.</summary>
    private const string SmallPrefix = "wf_";
    private readonly Dictionary<string, (float Lod0, float Lod1)> _lodMeters = [];
    private readonly HashSet<string> _missing = [];
    /// <summary>Comportement animé par objet (<see cref="TracksideModelInfo.Behavior"/>) ; absent : aucun.</summary>
    private readonly Dictionary<string, TracksideBehaviorKind> _behaviors = [];
    private readonly Dictionary<(string File, int Index), int> _dynamicSources = [];
    private readonly Dictionary<int, List<MeshInstance3D>> _movingMeshes = [];
    private readonly Dictionary<int, Label3D> _inspectionLabels = [];
    private IReadOnlyList<TracksideObjectInfo> _dynamicInfo = [];
    private bool _bindingsChecked;
    private Node3D? _sourceVisual;
    private readonly Dictionary<string, int> _bindingById = new(StringComparer.Ordinal);
    private bool _inspectionMode;
    /// <summary>Pneus de chaque barrière (liaison), en attente de <see cref="BuildDynamicTyres"/>.</summary>
    private readonly Dictionary<int, List<Transform3D>> _tyreTransforms = [];
    private readonly Dictionary<int, MultiMeshInstance3D> _tyreBatches = [];
    private readonly record struct PresentedState(bool Valid, bool Visible, float CompressionMeters, Transform3D Pose);
    private PresentedState[] _presented = [];
    private readonly Dictionary<int, Transform3D> _movingOffsets = [];

    internal static TracksideField? Active { get; private set; }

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

    /// <summary>Sans instance dans la description du circuit (<c>StageScene.Trackside</c>) : null et aucun effet. Appelé après la végétation.</summary>
    public static TracksideField? TryAttach(Node3D visual, string packageDirectory, IReadOnlyList<TracksideInfo> instances,
        IReadOnlyDictionary<string, TracksideModelInfo> models, IReadOnlyList<TracksideObjectInfo> dynamicObjects)
    {
        if (instances.Count == 0) return null;
        TracksideField field = new();
        field.ConfigureDynamic(visual, dynamicObjects);
        field.UseLodMeters(models);
        foreach ((string asset, TracksideModelInfo model) in models) field._behaviors[asset] = model.Behavior;
        field.Build(instances);
        field.BuildDynamicTyres();
        visual.AddChild(field);
        Active = field;
        GD.Print($"TRACKSIDE {packageDirectory.TrimEnd('/').GetFile()} instances={field.InstanceCount} noeuds={field.MultiMeshCount}");
        return field;
    }

    private void Build(IReadOnlyList<TracksideInfo> instances)
    {
        Dictionary<(string Asset, int CellX, int CellZ), List<Instance>> cells = [];
        List<Instance> tyres = [];
        bool stacks = Models(TyreAsset, out _) && Models(StackAsset, out _);
        // Réglage « Pied de mur » : Coupé (0) n'affiche pas les petits objets wf_* (plan 94) ; Auto (-1) et Activé (1) les affichent.
        bool wallFoot = RenderSettingsApply.Value(HostRenderSetting.WallFoot) != 0;
        // Réglages du bord de piste : part des wf_* gardés (tirage fixe par rang, le même à chaque chargement) et échelle des distances de détail.
        float keep = RenderQualitySettings.TracksideScatterFraction;
        _distanceScale = RenderQualitySettings.TracksideDistanceScale;
        _shadows = RenderQualitySettings.TracksideShadows;
        _farLimit = RenderQualitySettings.TracksideFarLimit;
        for (int index = 0; index < instances.Count; index++)
        {
            TracksideInfo item = instances[index];
            if (TryBuildDynamicPlacement(item)) continue;
            string asset = item.Asset;
            if (!Models(asset, out _)) continue;
            if (asset.StartsWith(SmallPrefix, StringComparison.Ordinal) && (!wallFoot || !Kept(index, keep))) continue;
            Vector3 at = CoordinateConverter.ToGodotPosition(item.PositionMeters);
            Basis rotation = new(Vector3.Up, item.YawRad);
            Basis basis = new(rotation.Column0 * item.ScaleXyz.X, rotation.Column1 * item.ScaleXyz.Y, rotation.Column2 * item.ScaleXyz.Z);
            Color tint = new(item.Tint.X, item.Tint.Y, item.Tint.Z);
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
            lod0End *= _distanceScale;
            lod1End *= _distanceScale;
            Vector3 origin = new((cx + 0.5f) * CellMeters, 0f, (cz + 0.5f) * CellMeters);
            bool small = asset.StartsWith(SmallPrefix, StringComparison.Ordinal);
            for (int level = 0; level < LevelNames.Length; level++)
            {
                if (small && level == 2) continue; // wf_* : rien au-delà de la fin du LOD1, sans ombre portée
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
                    VisibilityRangeEnd = level == 0 ? lod0End : level == 1 ? lod1End : FarEnd(lod1End),
                    VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled,
                    CastShadow = !small && Casts(level, 1) ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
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
        float scale = (RenderQualitySettings.Current == RenderQuality.Ultra ? 1.5f : 1f) * _distanceScale;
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
                VisibilityRangeBegin = PileLod1End * scale, VisibilityRangeEnd = FarEnd(PileLod1End * scale),
                VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled,
                CastShadow = Casts(2, 2) ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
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
                        CastShadow = Casts(level, 2) ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
                    });
                    MultiMeshCount++;
                }
                InstanceCount += list.Count;
            }
        }
    }

    /// <summary>Échelle des distances de détail du bord de piste (<see cref="RenderQualitySettings.TracksideDistanceScale"/>), lue à la pose.</summary>
    private float _distanceScale = 1f;

    /// <summary>Ombres du bord de piste (<see cref="RenderQualitySettings.TracksideShadows"/>), lues à la pose : 0 coupées, 1 palier proche seul, 2 toutes.</summary>
    private int _shadows = 2;

    /// <summary>Limite d'affichage du bord de piste (<see cref="RenderQualitySettings.TracksideFarLimit"/>, m), lue à la pose ; 0 sans limite.</summary>
    private float _farLimit;

    /// <summary>Fin du dernier palier : la limite, jamais en deçà de son début (le palier reste alors visible sur 1 m) ; 0 (sans fin) sans limite.</summary>
    private float FarEnd(float begin) => _farLimit > 0f ? MathF.Max(_farLimit, begin + 1f) : 0f;

    /// <summary>
    /// Le palier <paramref name="level"/> porte-t-il une ombre ? <paramref name="lastShadowLevel"/> : dernier palier ombré en « Toutes »
    /// (1 pour les objets isolés, 2 pour les piles de pneus et leurs colonnes) ; en « Proches seulement », le palier 0 seul.
    /// </summary>
    private bool Casts(int level, int lastShadowLevel) => _shadows switch
    {
        0 => false,
        1 => level == 0,
        _ => level <= lastShadowLevel,
    };

    /// <summary>Tirage fixe du rang <paramref name="index"/> : gardé si sous la part <paramref name="keep"/> (1 : tous, 0 : aucun).</summary>
    private static bool Kept(int index, float keep) =>
        keep >= 1f || (keep > 0f && unchecked((uint)index * 2654435761u) / (float)uint.MaxValue < keep);

    private void UseLodMeters(IReadOnlyDictionary<string, TracksideModelInfo> models)
    {
        foreach ((string asset, TracksideModelInfo model) in models)
            if (model is { Lod0EndMeters: { } lod0, Lod1EndMeters: { } lod1 }) _lodMeters[asset] = (lod0, lod1);
    }

    private bool Models(string asset, out Mesh[]? meshes)
    {
        if (_models.TryGetValue(asset, out meshes)) return meshes is not null;
        meshes = _models[asset] = Load(asset, _behaviors.GetValueOrDefault(asset));
        return meshes is not null;
    }

    private static Mesh[]? Load(string asset, TracksideBehaviorKind behavior)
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
                ArrayMesh copy = behavior == TracksideBehaviorKind.FlagWave ? TracksideFlag.AnimatedCopy(source) : (ArrayMesh)source.Duplicate();
                for (int s = 0; s < copy.GetSurfaceCount(); s++)
                {
                    switch (behavior)
                    {
                        case TracksideBehaviorKind.FlagWave when copy.SurfaceGetMaterial(s)?.ResourceName == TracksideFlag.MaterialName(asset):
                            copy.SurfaceSetMaterial(s, TracksideFlag.Create(Library, asset));
                            continue;
                        case TracksideBehaviorKind.PersonSway:
                            copy.SurfaceSetMaterial(s, TracksideSway.Create(Library, asset));
                            continue;
                        case TracksideBehaviorKind.None:
                            break;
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
