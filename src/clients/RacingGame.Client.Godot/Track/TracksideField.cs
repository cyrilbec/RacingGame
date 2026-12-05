using System.Text.Json;
using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Objets de bord de piste (pneus, glissières, poteaux) : lit trackside.json et pose les instances en
/// <see cref="MultiMeshInstance3D"/> par (objet, cellule de 25 m, niveau). Le niveau est choisi par la plage de visibilité
/// (LOD0 de 0 à 30 m, LOD1 de 30 à 90 m, LOD2 au-delà, sans ombre). La teinte de chaque instance multiplie l'albédo.
/// </summary>
internal sealed partial class TracksideField : Node3D
{
    internal const string FileName = "trackside.json";
    /// <summary>Bibliothèque commune : content/trackside, reliée au projet par une jonction.</summary>
    internal const string Library = "res://trackside";
    private const float CellMeters = 25f, Lod0End = 30f, Lod1End = 90f;
    private static readonly string[] LevelNames = ["LOD0", "LOD1", "LOD2"];

    private readonly record struct Instance(Transform3D Transform, Color Tint);

    private readonly Dictionary<string, Mesh[]?> _models = [];
    private readonly HashSet<string> _missing = [];

    /// <summary>Nombre total d'instances posées.</summary>
    internal int InstanceCount { get; private set; }

    /// <summary>Nombre de <see cref="MultiMeshInstance3D"/> créés.</summary>
    internal int MultiMeshCount { get; private set; }

    internal TracksideField() => Name = "TracksideField";

    /// <summary>Sans trackside.json : null et aucun effet. Appelé après la végétation.</summary>
    public static TracksideField? TryAttach(Node3D visual, string packageDirectory)
    {
        string path = packageDirectory.PathJoin(FileName);
        if (!global::Godot.FileAccess.FileExists(path)) return null;
        JsonElement root;
        try
        {
            using global::Godot.FileAccess file = global::Godot.FileAccess.Open(path, global::Godot.FileAccess.ModeFlags.Read);
            root = JsonDocument.Parse(file.GetAsText()).RootElement.Clone();
        }
        catch (JsonException ex)
        {
            GD.PushWarning($"{path} is unreadable: {ex.Message}");
            return null;
        }
        TracksideField field = new();
        field.Build(root.GetProperty("instances"));
        visual.AddChild(field);
        GD.Print($"TRACKSIDE {packageDirectory.TrimEnd('/').GetFile()} instances={field.InstanceCount} noeuds={field.MultiMeshCount}");
        return field;
    }

    private void Build(JsonElement instances)
    {
        Dictionary<(string Asset, int CellX, int CellZ), List<Instance>> cells = [];
        foreach (JsonElement item in instances.EnumerateArray())
        {
            string asset = item.GetProperty("asset").GetString() ?? "";
            if (!Models(asset, out _)) continue;
            Vector3 at = new(item.GetProperty("x").GetSingle(), item.GetProperty("y").GetSingle(), item.GetProperty("z").GetSingle());
            float yaw = Mathf.DegToRad(item.GetProperty("yawDeg").GetSingle());
            JsonElement s = item.GetProperty("scale"), t = item.GetProperty("tint");
            Basis rotation = new(Vector3.Up, yaw);
            Basis basis = new(rotation.Column0 * s[0].GetSingle(), rotation.Column1 * s[1].GetSingle(), rotation.Column2 * s[2].GetSingle());
            Color tint = new(t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle());
            var key = (asset, (int)MathF.Floor(at.X / CellMeters), (int)MathF.Floor(at.Z / CellMeters));
            if (!cells.TryGetValue(key, out List<Instance>? list)) cells[key] = list = [];
            list.Add(new Instance(new Transform3D(basis, at), tint));
        }

        foreach (((string asset, int cx, int cz), List<Instance> list) in cells)
        {
            Mesh[] meshes = _models[asset]!;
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
                    VisibilityRangeBegin = level == 0 ? 0f : level == 1 ? Lod0End : Lod1End,
                    VisibilityRangeEnd = level == 0 ? Lod0End : level == 1 ? Lod1End : 0f,
                    VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled,
                    CastShadow = level < 2 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
                });
                MultiMeshCount++;
            }
            InstanceCount += list.Count;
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
                ArrayMesh copy = (ArrayMesh)source.Duplicate();
                for (int s = 0; s < copy.GetSurfaceCount(); s++)
                {
                    if (copy.SurfaceGetMaterial(s) is BaseMaterial3D material)
                    {
                        BaseMaterial3D tinted = (BaseMaterial3D)material.Duplicate();
                        tinted.VertexColorUseAsAlbedo = true;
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

    /// <summary>Pour le contrôle : instances posées et nombre de <see cref="MultiMeshInstance3D"/>.</summary>
    public global::Godot.Collections.Dictionary Stats() => new() { ["instances"] = InstanceCount, ["noeuds"] = MultiMeshCount };
}
