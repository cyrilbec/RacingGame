using Godot;
using RacingGame.Host;
using FileAccess = Godot.FileAccess;

namespace RacingGame.Client.Assembly;

/// <summary>Contenu du projet Godot : seul endroit qui préfixe "res://" les chemins de contenu.</summary>
internal sealed class GodotContentStore : HostContent
{
    public static readonly GodotContentStore Instance = new();

    public static string ResPath(string path) => "res://" + path;

    public override HostEngine Engine => HostEngine.Godot;

    public override string UserDataDirectory => LegacySettingsImporter.SettingsDirectory;

    public override bool Exists(string path) => FileAccess.FileExists(ResPath(path));

    public override byte[] ReadBytes(string path)
    {
        string resource = ResPath(path);
        if (!FileAccess.FileExists(resource)) throw new FileNotFoundException($"Cannot find '{resource}'.", resource);
        using FileAccess file = FileAccess.Open(resource, FileAccess.ModeFlags.Read)
            ?? throw new IOException($"Cannot open '{resource}': {FileAccess.GetOpenError()}.");
        return file.GetBuffer((long)file.GetLength());
    }

    public override IReadOnlyList<string> ListDirectories(string path)
    {
        string[] names = DirAccess.GetDirectoriesAt(ResPath(path)) ?? [];
        Array.Sort(names, StringComparer.Ordinal);
        return names;
    }
}
