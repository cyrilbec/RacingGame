using RacingGame.Frontend;
using RacingGame.Frontend.Content;

namespace RacingGame.Host;

/// <summary>Moteur qui héberge le client : fixe le repère des positions publiées (contrat-chargement.md).</summary>
public enum HostEngine : byte { Godot = 0, Unreal = 1, Unity = 2 }

/// <summary>
/// Contenu fourni par le client à l'hôte : octets et listage par chemin relatif au package, dossier utilisateur, moteur. L'hôte
/// l'adapte aux types de Frontend ; le client n'importe ni <c>IContentStore</c> ni <c>EngineCoordinates</c>.
/// </summary>
public abstract class HostContent
{
    public abstract HostEngine Engine { get; }
    /// <summary>Chemin absolu du dossier des réglages utilisateur.</summary>
    public abstract string UserDataDirectory { get; }
    public abstract bool Exists(string path);
    /// <exception cref="FileNotFoundException">Fichier absent.</exception>
    public abstract byte[] ReadBytes(string path);
    /// <summary>Noms seuls, triés ordinalement ; vide si le dossier n'existe pas.</summary>
    public abstract IReadOnlyList<string> ListDirectories(string path);
    /// <summary>Chemin absolu du fichier s'il existe sur le disque (banques audio lues en flux) ; faux sinon.</summary>
    public virtual bool TryGetDiskPath(string path, out string diskPath)
    {
        diskPath = "";
        return false;
    }

    /// <summary>
    /// Vue de ce contenu pour les catalogues de Frontend. Transitoire : le client l'utilise tant que les catalogues du menu ne passent
    /// pas par l'hôte (prompt 14 du plan 22).
    /// </summary>
    public IContentStore AsContentStore() => new Store(this);

    internal EngineCoordinates Coordinates => new(Engine switch
    {
        HostEngine.Unreal => EngineAxes.Unreal,
        HostEngine.Unity => EngineAxes.Unity,
        _ => EngineAxes.Godot,
    });

    private sealed class Store(HostContent content) : IFileBackedContentStore
    {
        public bool FileExists(string path) => content.Exists(path);

        public Stream OpenRead(string path) => new MemoryStream(content.ReadBytes(path), writable: false);

        public IReadOnlyList<string> ListDirectories(string path) => content.ListDirectories(path);

        public bool TryGetDiskPath(string path, out string diskPath) => content.TryGetDiskPath(path, out diskPath);
    }
}

/// <summary>Contenu d'un dossier du disque (tests, clients sans moteur de ressources).</summary>
public sealed class DirectoryHostContent(string root, string userDataDirectory, HostEngine engine = HostEngine.Godot) : HostContent
{
    public override HostEngine Engine => engine;
    public override string UserDataDirectory => userDataDirectory;

    private string Resolve(string path) => Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));

    public override bool Exists(string path) => File.Exists(Resolve(path));

    public override byte[] ReadBytes(string path)
    {
        string full = Resolve(path);
        if (!File.Exists(full)) throw new FileNotFoundException($"Cannot find '{path}'.", path);
        return File.ReadAllBytes(full);
    }

    public override IReadOnlyList<string> ListDirectories(string path)
    {
        string full = Resolve(path);
        if (!Directory.Exists(full)) return [];
        string[] names = [.. Directory.GetDirectories(full).Select(Path.GetFileName).OfType<string>()];
        Array.Sort(names, StringComparer.Ordinal);
        return names;
    }

    public override bool TryGetDiskPath(string path, out string diskPath)
    {
        diskPath = Resolve(path);
        return File.Exists(diskPath);
    }
}
