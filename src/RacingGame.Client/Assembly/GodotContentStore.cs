using Godot;
using RacingGame.Frontend.Content;
using FileAccess = Godot.FileAccess;

namespace RacingGame.Client.Assembly;

/// <summary>Contenu du projet Godot : seul endroit qui préfixe "res://" les chemins de contenu.</summary>
internal sealed class GodotContentStore : IContentStore
{
    public static readonly GodotContentStore Instance = new();

    public static string ResPath(string path) => "res://" + path;

    public bool FileExists(string path) => FileAccess.FileExists(ResPath(path));

    public Stream OpenRead(string path)
    {
        string resource = ResPath(path);
        if (!FileAccess.FileExists(resource)) throw new FileNotFoundException($"Cannot find '{resource}'.", resource);
        using FileAccess file = FileAccess.Open(resource, FileAccess.ModeFlags.Read)
            ?? throw new IOException($"Cannot open '{resource}': {FileAccess.GetOpenError()}.");
        return new MemoryStream(file.GetBuffer((long)file.GetLength()), writable: false);
    }

    public IReadOnlyList<string> ListDirectories(string path)
    {
        string[] names = DirAccess.GetDirectoriesAt(ResPath(path)) ?? [];
        Array.Sort(names, StringComparer.Ordinal);
        return names;
    }
}
