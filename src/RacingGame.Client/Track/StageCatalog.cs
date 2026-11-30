using Godot;
using RacingGame.Session;
using RacingGame.Client.Assembly;
using Content = RacingGame.Frontend.Content;

namespace RacingGame.Client.Track;

internal static class StageCatalog
{
    internal readonly record struct Entry(string Id, string DisplayName, bool HasRubberMap);

    public static Entry[] Discover() =>
        Content.StageCatalog.Discover(GodotContentStore.Instance.AsContentStore(),
                path => ResourceLoader.Exists(GodotContentStore.ResPath(path), nameof(PackedScene)), GD.PushWarning)
            .Select(entry => new Entry(entry.Id, entry.DisplayName, entry.HasRubberMap)).ToArray();

    public static (StageSetup Setup, Node3D Visual) Load(string id)
    {
        StagePackage package = Content.StageCatalog.ReadPackage(GodotContentStore.Instance.AsContentStore(), id);
        StageSetup setup = package.Load(path => Content.StageCatalog.Open(GodotContentStore.Instance.AsContentStore(), id, path));
        return (setup, LoadVisual(id, package));
    }

    /// <summary>Scène visuelle seule : les données de la spéciale viennent de l'hôte.</summary>
    public static Node3D LoadVisual(string id) =>
        LoadVisual(id, Content.StageCatalog.ReadPackage(GodotContentStore.Instance.AsContentStore(), id));

    private static Node3D LoadVisual(string id, StagePackage package)
    {
        string visualPath = VisualPath(id, package);
        if (ResourceLoader.Load<PackedScene>(visualPath) is not { } scene || !scene.CanInstantiate())
            throw new InvalidDataException($"Cannot instantiate stage scene '{visualPath}'.");
        Node? instance = scene.Instantiate();
        if (instance is Node3D visual)
        {
            if (!package.Visual.StartsWith("shared:", StringComparison.Ordinal))
            {
                StageMaterials.Apply(visual, GodotContentStore.ResPath(Content.StageCatalog.PackageDirectory(id)));
                StageMaterials.LowerTyreMarkLayer(visual);
            }
            return visual;
        }
        instance?.Free();
        throw new InvalidDataException($"Stage scene '{visualPath}' requires a Node3D root.");
    }

    private static string VisualPath(string id, StagePackage package) =>
        GodotContentStore.ResPath(Content.StageCatalog.VisualPath(id, package));
}
