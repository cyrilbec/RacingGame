using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Assembly;

/// <summary>Contenu du projet Godot : seul endroit qui préfixe "res://" les chemins de contenu.</summary>
internal sealed class GodotContentStore : IContentSource
{
    public static readonly GodotContentStore Instance = new();

    public static string ResPath(string path) => "res://" + path;

    public HostEngine Engine => HostEngine.Godot;

    public string UserDataDirectory => LegacySettingsImporter.SettingsDirectory;

    /// <summary>Données hors moteur : racine de contenu sur le disque (dossier du projet Godot ; <c>content</c> à côté de l'exécutable une fois exporté).</summary>
    private IContentSource Disk => _disk ??= ClientHost.Factory.UserData.OpenDiskContent(ContentRoot(), UserDataDirectory, HostEngine.Godot);
    private IContentSource? _disk;

    private static string ContentRoot() => ClientHost.Factory.UserData.ResolveContentRoot(null) is { } root && OS.HasFeature("template")
        ? root
        : ProjectSettings.GlobalizePath("res://");

    public bool Exists(string path) => Disk.Exists(path);

    public byte[] ReadBytes(string path) => Disk.ReadBytes(path);

    public IReadOnlyList<string> ListDirectories(string path) => Disk.ListDirectories(path);

    public bool TryGetDiskPath(string path, out string diskPath) => Disk.TryGetDiskPath(path, out diskPath);

    public bool SceneExists(string path) => ResourceLoader.Exists(ResPath(path), nameof(PackedScene));

    public void Warn(string message) => GD.PushWarning(message);
}
