using RacingGame.Session;

namespace RacingGame.Frontend.Content;

public static class StageCatalog
{
    public const string Root = "stages";

    public readonly record struct Entry(string Id, string DisplayName, bool HasRubberMap);

    /// <param name="sceneExists">Validation de la scène visuelle (chemin relatif au contenu) par le moteur.</param>
    /// <param name="warn">Avertissements des spéciales ignorées.</param>
    public static Entry[] Discover(IContentStore store, Func<string, bool>? sceneExists = null, Action<string>? warn = null)
    {
        List<Entry> entries = [];
        foreach (string id in store.ListDirectories(Root))
        {
            if (!store.FileExists(PackageDirectory(id) + "/stage.json"))
            {
                warn?.Invoke($"Ignoring stage '{id}': stage.json is missing.");
                continue;
            }
            try
            {
                StagePackage package = ReadPackage(store, id);
                foreach (string path in new[] { package.Route, package.Terrain, package.Scenery, package.Obstacles }.OfType<string>())
                    if (!store.FileExists($"{PackageDirectory(id)}/{path}"))
                        throw new InvalidDataException($"Missing stage file '{path}'.");
                if (sceneExists is not null && !sceneExists(VisualPath(id, package)))
                    throw new InvalidDataException($"Missing stage scene '{package.Visual}'.");
                bool hasRubberMap = package.Rubber?.Map is { } map && store.FileExists($"{PackageDirectory(id)}/{map}");
                entries.Add(new Entry(id, package.DisplayName, hasRubberMap));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException)
            {
                warn?.Invoke($"Ignoring stage '{id}': {ex.Message}");
            }
        }
        return entries.OrderBy(entry => entry.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Id, StringComparer.Ordinal).ToArray();
    }

    public static string PackageDirectory(string id) => $"{Root}/{id}";

    public static Stream Open(IContentStore store, string id, string path)
    {
        if (!StagePackage.IsId(id))
            throw new InvalidDataException($"Invalid stage folder name '{id}'.");
        return store.OpenRead($"{PackageDirectory(id)}/{path}");
    }

    public static StagePackage ReadPackage(IContentStore store, string id) => StagePackage.Read(path => Open(store, id, path));

    /// <summary>Chemin relatif de la scène visuelle (paquet ou "assets/" partagé).</summary>
    public static string VisualPath(string id, StagePackage package) =>
        package.Visual.StartsWith("shared:", StringComparison.Ordinal)
            ? "assets/" + package.Visual["shared:".Length..]
            : $"{PackageDirectory(id)}/{package.Visual}";
}
