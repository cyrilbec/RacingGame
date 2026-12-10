using System.Text.Json;
using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Objets de bord de piste (pneus, glissières, poteaux) : lit trackside.json et dressing.json et pose les instances en
/// <see cref="MultiMeshInstance3D"/> par (objet, cellule de 25 m, niveau). Le niveau est choisi par la plage de visibilité
/// (LOD0 de 0 à 30 m, LOD1 de 30 à 90 m, LOD2 au-delà, sans ombre). La teinte de chaque instance multiplie l'albédo.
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
    private Node3D? _sourceVisual;
    private readonly Dictionary<string, int> _bindingById = new(StringComparer.Ordinal);
    private bool _inspectionMode;
    private readonly Dictionary<MeshInstance3D, TracksideInfo> _tyreSources = [];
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
        foreach (TracksideInfo item in instances)
        {
            if (TryBuildDynamicPlacement(item)) continue;
            string asset = item.Asset;
            if (!Models(asset, out _)) continue;
            if (asset.StartsWith(SmallPrefix, StringComparison.Ordinal) && !wallFoot) continue;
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
                    VisibilityRangeEnd = level == 0 ? lod0End : level == 1 ? lod1End : 0f,
                    VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled,
                    CastShadow = level < 2 && !small ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
                });
                MultiMeshCount++;
            }
            InstanceCount += list.Count;
        }
    }

    private void ConfigureDynamic(Node3D visual, IReadOnlyList<TracksideObjectInfo> objects)
    {
        _sourceVisual = visual;
        _dynamicInfo = objects;
        for (int binding = 0; binding < objects.Count; binding++)
        {
            TracksideObjectInfo info = objects[binding];
            _bindingById[info.Id] = binding;
            foreach (string key in info.VisualBindings)
            {
                string[] parts = key.Split('#', 3);
                if (parts.Length != 3) continue;
                string file = Path.GetFileName(parts[0]);
                try
                {
                    using JsonDocument doc = JsonDocument.Parse(parts[2]);
                    JsonElement root = doc.RootElement;
                    if (parts[1] == "replace" && root.TryGetProperty("indices", out JsonElement ranges))
                    {
                        foreach (JsonElement range in ranges.EnumerateArray())
                        {
                            int first = range[0].GetInt32(), count = range[1].GetInt32();
                            for (int i = first; i < first + count; i++) _dynamicSources[(file, i)] = binding;
                        }
                    }
                    else if (parts[1] == "replace" && file == "sebring.glb" && info.Id == "sebring-cone-490") DetachCone(root, binding);
                }
                catch (JsonException) { }
            }
            if (info.Family == 2 && info.ParentId is null && info.Id == "sebring-board-590") AddMovingObject(info, binding, "brake_board_300");
            if (info.ParentId is not null) AddPiece(info, binding);
            if (info.Family == 1) _movingMeshes[binding] = [];
            AddInspectionLabel(info, binding);
        }
    }

    private bool TryBuildDynamicPlacement(TracksideInfo item)
    {
        if (!_dynamicSources.TryGetValue((Path.GetFileName(item.SourceFile), item.SourceIndex), out int binding)) return false;
        if (_dynamicInfo[binding].Family != 1) { InstanceCount++; return true; }
        if (!Models(TyreAsset, out Mesh[]? meshes)) return true;
        MeshInstance3D tyre = new()
        {
            Name = $"DynamicTyre_{binding}_{item.SourceIndex}", Mesh = meshes![0],
            Transform = SourceTransform(item), Visible = true
        };
        AddChild(tyre);
        if (!_movingMeshes.TryGetValue(binding, out List<MeshInstance3D>? list)) _movingMeshes[binding] = list = [];
        list.Add(tyre);
        _tyreSources[tyre] = item;
        InstanceCount++;
        return true;
    }

    private Transform3D SourceTransform(TracksideInfo item)
    {
        Vector3 at = CoordinateConverter.ToGodotPosition(item.PositionMeters);
        Basis rot = new(Vector3.Up, item.YawRad);
        Vector3 scale = new(item.ScaleXyz.X, item.ScaleXyz.Y, item.ScaleXyz.Z);
        return new Transform3D(new Basis(rot.Column0 * scale.X, rot.Column1 * scale.Y, rot.Column2 * scale.Z), at);
    }

    private void AddMovingObject(TracksideObjectInfo info, int binding, string asset)
    {
        if (!Models(asset, out Mesh[]? meshes)) return;
        MeshInstance3D node = new() { Name = $"Trackside_{info.Id}", Mesh = meshes![0], Visible = false };
        AddChild(node);
        _movingMeshes[binding] = [node];
        _movingOffsets[binding] = Transform3D.Identity;
    }

    private void AddPiece(TracksideObjectInfo info, int binding)
    {
        Mesh mesh = new BoxMesh { Size = new Vector3(info.HalfSizeMeters.Y * 2f, info.HalfSizeMeters.Z * 2f, info.HalfSizeMeters.X * 2f) };
        MeshInstance3D node = new() { Name = $"Piece_{info.Id}", Mesh = mesh, Visible = false };
        AddChild(node);
        _movingMeshes[binding] = [node];
    }

    private void DetachCone(JsonElement visual, int binding)
    {
        if (_sourceVisual?.FindChild("cone_022.001", true, false) is not MeshInstance3D source) return;
        if (source.Mesh is not ArrayMesh original) return;
        Transform3D sourceToVisual = source.Transform;
        for (Node? parent = source.GetParent(); parent is not null && parent != _sourceVisual; parent = parent.GetParent())
            if (parent is Node3D spatial) sourceToVisual = spatial.Transform * sourceToVisual;
        TracksideObjectInfo info = _dynamicInfo[binding];
        JsonElement range = visual.GetProperty("triangles")[0];
        int expectedTriangles = range[1].GetInt32();
        ArrayMesh selected = new(), retained = new();
        int selectedTriangles = 0;
        for (int surface = 0; surface < original.GetSurfaceCount(); surface++)
        {
            global::Godot.Collections.Array arrays = original.SurfaceGetArrays(surface);
            Variant indexVariant = arrays[(int)Mesh.ArrayType.Index];
            int[] indices = indexVariant.VariantType == Variant.Type.Nil
                ? Enumerable.Range(0, arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length).ToArray()
                : indexVariant.AsInt32Array();
            int triangles = indices.Length / 3;
            List<int> chosen = [], remainder = [];
            Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            System.Numerics.Vector3 side = System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(info.Up, info.Forward));
            bool Inside(int vertexIndex)
            {
                System.Numerics.Vector3 p = CoordinateConverter.ToIsoPosition(sourceToVisual * vertices[vertexIndex]);
                System.Numerics.Vector3 relative = p - info.PositionMeters;
                float margin = .01f;
                return MathF.Abs(System.Numerics.Vector3.Dot(relative, info.Forward)) <= info.HalfSizeMeters.X + margin
                    && MathF.Abs(System.Numerics.Vector3.Dot(relative, side)) <= info.HalfSizeMeters.Y + margin
                    && MathF.Abs(System.Numerics.Vector3.Dot(relative, info.Up)) <= info.HalfSizeMeters.Z + margin;
            }
            for (int triangle = 0; triangle < triangles; triangle++)
            {
                int a = indices[triangle * 3], b = indices[triangle * 3 + 1], c = indices[triangle * 3 + 2];
                bool target = Inside(a) && Inside(b) && Inside(c);
                List<int> bucket = target ? chosen : remainder;
                if (target) selectedTriangles++;
                bucket.Add(a); bucket.Add(b); bucket.Add(c);
            }
            if (chosen.Count > 0)
            {
                global::Godot.Collections.Array chosenArrays = (global::Godot.Collections.Array)arrays.Duplicate(true);
                chosenArrays[(int)Mesh.ArrayType.Index] = chosen.ToArray();
                selected.AddSurfaceFromArrays(original.SurfaceGetPrimitiveType(surface), chosenArrays);
                selected.SurfaceSetMaterial(selected.GetSurfaceCount() - 1, original.SurfaceGetMaterial(surface));
            }
            if (remainder.Count > 0)
            {
                global::Godot.Collections.Array keptArrays = (global::Godot.Collections.Array)arrays.Duplicate(true);
                keptArrays[(int)Mesh.ArrayType.Index] = remainder.ToArray();
                retained.AddSurfaceFromArrays(original.SurfaceGetPrimitiveType(surface), keptArrays);
                retained.SurfaceSetMaterial(retained.GetSurfaceCount() - 1, original.SurfaceGetMaterial(surface));
            }
        }
        if (selectedTriangles != expectedTriangles)
        {
            GD.PushWarning($"TRACKSIDE {info.Id}: extraction geometrica {selectedTriangles}/{expectedTriangles} triangles; rendu source conserve.");
            return;
        }
        System.Numerics.Vector3 x = info.Forward, y = System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(info.Up, x)), z = System.Numerics.Vector3.Cross(x, y);
        System.Numerics.Matrix4x4 basis = new(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1);
        System.Numerics.Quaternion rotation = System.Numerics.Quaternion.Normalize(System.Numerics.Quaternion.CreateFromRotationMatrix(basis));
        Transform3D initialPose = new(new Basis(CoordinateConverter.ToGodotRotation(rotation)), CoordinateConverter.ToGodotPosition(info.PositionMeters));
        Transform3D offset = initialPose.AffineInverse() * sourceToVisual;
        source.Mesh = retained;
        MeshInstance3D node = new() { Name = "DynamicGLBCone_sebring-cone-490", Mesh = selected, Transform = offset, Visible = false };
        AddChild(node);
        _movingMeshes[binding] = [node];
        _movingOffsets[binding] = offset;
    }

    private void AddInspectionLabel(TracksideObjectInfo info, int binding)
    {
        string candidates = string.Join(",", info.VisualBindings.Select(key =>
        {
            string[] parts = key.Split('#', 3);
            return parts.Length >= 2 ? $"{Path.GetFileName(parts[0])}:{parts[1]}" : "invalide";
        }).Distinct(StringComparer.Ordinal));
        Label3D label = new()
        {
            Name = $"Inspect_{info.Id}", Text = $"{info.Id} famille={info.Family} demi={info.HalfSizeMeters} candidats={candidates}",
            FontSize = 32, PixelSize = 0.002f, Visible = _inspectionMode
        };
        AddChild(label);
        _inspectionLabels[binding] = label;
    }

    internal void Present(ReadOnlySpan<TracksideObjectView> states)
    {
        for (int i = 0; i < states.Length; i++)
        {
            TracksideObjectView state = states[i];
            int binding = (int)state.BindingIndex;
            if ((uint)binding >= (uint)_dynamicInfo.Count) continue;
            TracksideObjectInfo info = _dynamicInfo[binding];
            Transform3D pose = new(new Basis(CoordinateConverter.ToGodotRotation(state.Pose.Rotation)), CoordinateConverter.ToGodotPosition(state.Pose.Position));
            if (_movingMeshes.TryGetValue(binding, out List<MeshInstance3D>? meshes))
            {
                bool active = (state.Flags & 1) != 0;
                foreach (MeshInstance3D mesh in meshes)
                {
                    mesh.Visible = active && (info.ParentId is null || !_bindingById.TryGetValue(info.ParentId, out int parentBinding)
                        || (parentBinding < states.Length && (states[parentBinding].Flags & 4) != 0));
                    if (info.Family == 1)
                    {
                        if (_tyreSources.TryGetValue(mesh, out TracksideInfo item))
                        {
                            Transform3D local = SourceTransform(item);
                            Vector3 anchor = CoordinateConverter.ToGodotPosition(info.PositionMeters);
                            Vector3 relative = local.Origin - anchor;
                            mesh.Transform = new Transform3D(local.Basis, pose.Origin + pose.Basis * relative - pose.Basis.X * state.CompressionMeters);
                        }
                        float scale = 1f - Mathf.Clamp(state.CompressionMeters / MathF.Max(.1f, info.HalfSizeMeters.X), 0f, .65f);
                        Vector3 localNormal = mesh.Basis.Inverse() * pose.Basis.X;
                        mesh.Scale = Mathf.Abs(localNormal.X) >= Mathf.Abs(localNormal.Z)
                            ? new Vector3(scale, 1f, 1f) : new Vector3(1f, 1f, scale);
                    }
                    else mesh.Transform = pose * _movingOffsets.GetValueOrDefault(binding, Transform3D.Identity);
                }
            }
            if (_inspectionLabels.TryGetValue(binding, out Label3D? label))
            {
                label.GlobalPosition = pose.Origin + Vector3.Up * (info.HalfSizeMeters.Z + .25f);
                label.Visible = _inspectionMode;
            }
        }
    }

    internal void SetInspectionMode(bool enabled)
    {
        _inspectionMode = enabled;
        foreach (Label3D label in _inspectionLabels.Values) label.Visible = enabled;
    }

    internal static void SetInspectionForVerification(bool enabled) => Active?.SetInspectionMode(enabled);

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
