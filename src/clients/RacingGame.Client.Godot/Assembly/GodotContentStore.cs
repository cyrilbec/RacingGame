using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Assembly;

/// <summary>Contenu du projet Godot : seul endroit qui préfixe "res://" les chemins de contenu.</summary>
internal sealed class GodotContentStore : HostContent
{
    public static readonly GodotContentStore Instance = new();

    public static string ResPath(string path) => "res://" + path;

    public override HostEngine Engine => HostEngine.Godot;

    public override string UserDataDirectory => LegacySettingsImporter.SettingsDirectory;

    /// <summary>Données hors moteur : racine de contenu sur le disque (dossier du projet Godot ; <c>content</c> à côté de l'exécutable une fois exporté, plan 45).</summary>
    private DirectoryHostContent Disk => _disk ??= new DirectoryHostContent(ContentRoot(), UserDataDirectory, HostEngine.Godot);
    private DirectoryHostContent? _disk;

    private static string ContentRoot() => HostPaths.ResolveContentRoot(null) is { } root && OS.HasFeature("template")
        ? root
        : ProjectSettings.GlobalizePath("res://");

    public override bool Exists(string path) => Disk.Exists(path);

    public override byte[] ReadBytes(string path) => Disk.ReadBytes(path);

    public override IReadOnlyList<string> ListDirectories(string path) => Disk.ListDirectories(path);

    public override bool TryGetDiskPath(string path, out string diskPath) => Disk.TryGetDiskPath(path, out diskPath);
}
