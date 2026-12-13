using System.Text.Json;
using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

internal sealed partial class TracksideField
{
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
                    else if (parts[1] == "replace" && file.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) && root.TryGetProperty("nodeName", out _)) DetachNode(root, binding);
                    else if (parts[1] == "clip") TracksideClip.Apply(visual, info, root);
                }
                catch (JsonException) { }
            }
            if (info.ParentId is not null) AddPiece(info, binding);
            AddInspectionLabel(info, binding);
        }
    }

    private bool TryBuildDynamicPlacement(TracksideInfo item)
    {
        if (!_dynamicSources.TryGetValue((Path.GetFileName(item.SourceFile), item.SourceIndex), out int binding)) return false;
        TracksideObjectInfo owner = _dynamicInfo[binding];
        if (owner.Family != 1)
        {
            if (owner.Family == 2 && owner.ParentId is null && !_movingMeshes.ContainsKey(binding)) AddMovingObject(owner, binding, item.Asset);
            InstanceCount++;
            return true;
        }
        if (!Models(TyreAsset, out _)) return true;
        if (!_tyreTransforms.TryGetValue(binding, out List<Transform3D>? list)) _tyreTransforms[binding] = list = [];
        list.Add(SourceTransform(item));
        InstanceCount++;
        return true;
    }

    /// <summary>
    /// Un <see cref="MultiMeshInstance3D"/> par barrière de pneus : les pneus y gardent leur pose source et la compression
    /// s'applique en une seule transformation affine du nœud (écrasement vers la face arrière), sans écrire chaque pneu.
    /// </summary>
    private void BuildDynamicTyres()
    {
        if (_tyreTransforms.Count == 0 || !Models(TyreAsset, out Mesh[]? meshes)) return;
        foreach ((int binding, List<Transform3D> transforms) in _tyreTransforms)
        {
            MultiMesh multimesh = new()
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = meshes![0], InstanceCount = transforms.Count
            };
            for (int i = 0; i < transforms.Count; i++) multimesh.SetInstanceTransform(i, transforms[i]);
            MultiMeshInstance3D node = new() { Name = $"DynamicTyres_{binding}", Multimesh = multimesh };
            AddChild(node);
            _tyreBatches[binding] = node;
            MultiMeshCount++;
        }
        _tyreTransforms.Clear();
    }

    /// <summary>Écrasement d'une barrière : x ↦ arrière + C(x − arrière), C retirant la fraction <c>strain</c> de la composante normale.</summary>
    private static Transform3D BarrierCompression(TracksideObjectInfo info, float compressionMeters)
    {
        float depth = 2 * info.HalfSizeMeters.X;
        Vector3 normal = CoordinateConverter.ToGodotPosition(info.Forward);
        Vector3 rear = CoordinateConverter.ToGodotPosition(info.PositionMeters) - depth * normal;
        float strain = Mathf.Clamp(compressionMeters / depth, 0, 1);
        Vector3 Compress(Vector3 v) => v - strain * normal.Dot(v) * normal;
        Basis basis = new(Compress(Vector3.Right), Compress(Vector3.Up), Compress(Vector3.Back));
        return new Transform3D(basis, rear - basis * rear);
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
        _movingOffsets[binding] = new Transform3D(Basis.Identity, CoordinateConverter.ToGodotPosition(info.VisualOriginOffsetMeters));
    }

    private void AddPiece(TracksideObjectInfo info, int binding)
    {
        Mesh mesh = new BoxMesh { Size = new Vector3(info.HalfSizeMeters.Y * 2f, info.HalfSizeMeters.Z * 2f, info.HalfSizeMeters.X * 2f) };
        MeshInstance3D node = new() { Name = $"Piece_{info.Id}", Mesh = mesh, Visible = false };
        AddChild(node);
        _movingMeshes[binding] = [node];
    }

    private void DetachNode(JsonElement visual, int binding)
    {
        string nodeName = visual.GetProperty("nodeName").GetString() ?? "";
        if (_sourceVisual?.FindChild(nodeName, true, false) is not MeshInstance3D source) return;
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
        MeshInstance3D node = new() { Name = $"DynamicGLBNode_{info.Id}", Mesh = selected, Transform = offset, Visible = false };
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

    /// <summary>Contrôle la table de liaison (API 25) une fois par session : même nombre d'entrées que les objets dynamiques.</summary>
    internal void CheckBindings(ReadOnlySpan<TracksideBindingView> bindings)
    {
        if (_bindingsChecked) return;
        _bindingsChecked = true;
        if (bindings.Length != _dynamicInfo.Count)
            GD.PushWarning($"Table de liaison : {bindings.Length} entrées, {_dynamicInfo.Count} objets dynamiques.");
    }

    internal void Present(ReadOnlySpan<TracksideObjectView> states)
    {
        if (_presented.Length != _dynamicInfo.Count) _presented = new PresentedState[_dynamicInfo.Count];
        for (int i = 0; i < states.Length; i++)
        {
            TracksideObjectView state = states[i];
            int binding = (int)state.BindingIndex;
            if ((uint)binding >= (uint)_dynamicInfo.Count) continue;
            TracksideObjectInfo info = _dynamicInfo[binding];
            var rotation = state.Pose.Rotation;
            var position = state.Pose.Position;
            Transform3D pose = new(new Basis(new Quaternion(rotation.X, rotation.Y, rotation.Z, rotation.W)),
                new Vector3(position.X, position.Y, position.Z));
            bool visible = (state.Flags & 1) != 0 && (info.ParentId is null || !_bindingById.TryGetValue(info.ParentId, out int parentBinding)
                || (parentBinding < states.Length && (states[parentBinding].Flags & 4) != 0));
            // Objet inchangé depuis l'image précédente (cas courant : barrière au repos, objet endormi) : aucune écriture au moteur.
            ref PresentedState last = ref _presented[binding];
            if (last.Valid && last.Visible == visible && last.CompressionMeters == state.CompressionMeters && last.Pose == pose) continue;
            last = new PresentedState(true, visible, state.CompressionMeters, pose);
            if (info.Family == 1)
            {
                if (_tyreBatches.TryGetValue(binding, out MultiMeshInstance3D? batch))
                {
                    batch.Visible = visible;
                    batch.Transform = BarrierCompression(info, state.CompressionMeters);
                }
            }
            else if (_movingMeshes.TryGetValue(binding, out List<MeshInstance3D>? meshes))
            {
                Transform3D placed = pose * _movingOffsets.GetValueOrDefault(binding, Transform3D.Identity);
                foreach (MeshInstance3D mesh in meshes)
                {
                    mesh.Visible = visible;
                    mesh.Transform = placed;
                }
            }
            if (_inspectionLabels.TryGetValue(binding, out Label3D? label))
                label.GlobalPosition = pose.Origin + Vector3.Up * (info.HalfSizeMeters.Z + .25f);
        }
    }

    internal void SetInspectionMode(bool enabled)
    {
        _inspectionMode = enabled;
        foreach (Label3D label in _inspectionLabels.Values) label.Visible = enabled;
    }

    internal static void SetInspectionForVerification(bool enabled) => Active?.SetInspectionMode(enabled);
}
