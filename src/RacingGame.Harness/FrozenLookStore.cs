using RacingGame.Frontend.Content;
using RacingGame.Frontend.Scene;

namespace RacingGame.Harness;

/// <summary>
/// Contenu du jeu avec les <c>materials_look.json</c> du 2026-12-26, gelés dans <c>tests/RacingGame.Architecture.Tests/Data/materials_look</c> : les valeurs en dur
/// des contrôles portent sur la lecture, pas sur l'aspect des circuits, que l'atelier image (<c>tools/atelier-image.cmd</c>) change librement.
/// </summary>
public sealed class FrozenLookStore : IContentStore
{
    private readonly DirectoryContentStore _content;
    private readonly Dictionary<string, string> _frozen = [];

    public FrozenLookStore(string contentRoot)
    {
        _content = new DirectoryContentStore(contentRoot);
        string folder = Path.Combine(contentRoot, "..", "tests", "RacingGame.Architecture.Tests", "Data", "materials_look");
        foreach (string file in Directory.GetFiles(folder, "*.json"))
            _frozen[$"{StageCatalog.PackageDirectory(Path.GetFileNameWithoutExtension(file))}/materials_look.json"] = file;
    }

    public bool FileExists(string path) => _frozen.ContainsKey(path) || _content.FileExists(path);

    public Stream OpenRead(string path) => _frozen.TryGetValue(path, out string? file) ? File.OpenRead(file) : _content.OpenRead(path);

    public IReadOnlyList<string> ListDirectories(string path) => _content.ListDirectories(path);
}
