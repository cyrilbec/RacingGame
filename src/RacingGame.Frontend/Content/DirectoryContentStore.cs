namespace RacingGame.Frontend.Content;

/// <summary>Contenu lu par System.IO depuis une racine absolue.</summary>
public sealed class DirectoryContentStore(string root) : IFileBackedContentStore
{
    private string Resolve(string path) => Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));

    public bool TryGetDiskPath(string path, out string diskPath)
    {
        diskPath = Resolve(path);
        return File.Exists(diskPath);
    }

    public bool FileExists(string path) => File.Exists(Resolve(path));

    public Stream OpenRead(string path)
    {
        string full = Resolve(path);
        if (!File.Exists(full)) throw new FileNotFoundException($"Cannot find '{path}'.", path);
        return new MemoryStream(File.ReadAllBytes(full), writable: false);
    }

    public IReadOnlyList<string> ListDirectories(string path)
    {
        string full = Resolve(path);
        if (!Directory.Exists(full)) return [];
        string[] names = [.. Directory.GetDirectories(full).Select(Path.GetFileName).OfType<string>()];
        Array.Sort(names, StringComparer.Ordinal);
        return names;
    }
}
