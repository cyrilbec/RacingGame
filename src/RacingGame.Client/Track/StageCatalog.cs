using Godot;
using RacingGame.Session;
using FileAccess = Godot.FileAccess;

namespace RacingGame.Client.Track;

internal static class StageCatalog
{
    private const string Root = "res://stages";

    internal readonly record struct Entry(string Id, string DisplayName, bool HasRubberMap);

    public static Entry[] Discover()
    {
        List<Entry> entries = [];
        foreach (string id in DirAccess.GetDirectoriesAt(Root))
        {
            if (!FileAccess.FileExists(PackageDirectory(id).PathJoin("stage.json")))
            {
                GD.PushWarning($"Ignoring stage '{id}': stage.json is missing.");
                continue;
            }
            try
            {
                StagePackage package = StagePackage.Read(path => Open(id, path));
                foreach (string path in new[] { package.Route, package.Terrain, package.Scenery, package.Obstacles }.OfType<string>())
                    if (!FileAccess.FileExists(PackageDirectory(id).PathJoin(path)))
                        throw new InvalidDataException($"Missing stage file '{path}'.");
                if (!ResourceLoader.Exists(VisualPath(id, package), nameof(PackedScene)))
                    throw new InvalidDataException($"Missing stage scene '{package.Visual}'.");
                bool hasRubberMap = package.Rubber?.Map is { } map && FileAccess.FileExists(PackageDirectory(id).PathJoin(map));
                entries.Add(new Entry(id, package.DisplayName, hasRubberMap));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException)
            {
                GD.PushWarning($"Ignoring stage '{id}': {ex.Message}");
            }
        }
        return entries.OrderBy(entry => entry.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Id, StringComparer.Ordinal).ToArray();
    }

    public static (StageSetup Setup, Node3D Visual) Load(string id)
    {
        StagePackage package = StagePackage.Read(path => Open(id, path));
        StageSetup setup = package.Load(path => Open(id, path));
        string visualPath = VisualPath(id, package);
        if (ResourceLoader.Load<PackedScene>(visualPath) is not { } scene || !scene.CanInstantiate())
            throw new InvalidDataException($"Cannot instantiate stage scene '{visualPath}'.");
        Node? instance = scene.Instantiate();
        if (instance is Node3D visual)
        {
            if (!package.Visual.StartsWith("shared:", StringComparison.Ordinal))
            {
                StageMaterials.Apply(visual, PackageDirectory(id));
                StageMaterials.LowerTyreMarkLayer(visual);
            }
            return (setup, visual);
        }
        instance?.Free();
        throw new InvalidDataException($"Stage scene '{visualPath}' requires a Node3D root.");
    }

    private static string PackageDirectory(string id) => Root.PathJoin(id);

    private static Stream Open(string id, string path)
    {
        if (!StagePackage.IsId(id))
            throw new InvalidDataException($"Invalid stage folder name '{id}'.");
        string resource = PackageDirectory(id).PathJoin(path);
        if (!FileAccess.FileExists(resource)) throw new FileNotFoundException($"Cannot find '{resource}'.", resource);
        using FileAccess file = FileAccess.Open(resource, FileAccess.ModeFlags.Read)
            ?? throw new IOException($"Cannot open '{resource}': {FileAccess.GetOpenError()}.");
        return new MemoryStream(file.GetBuffer((long)file.GetLength()), writable: false);
    }

    private static string VisualPath(string id, StagePackage package) =>
        package.Visual.StartsWith("shared:", StringComparison.Ordinal)
            ? "res://assets".PathJoin(package.Visual["shared:".Length..])
            : PackageDirectory(id).PathJoin(package.Visual);
}
