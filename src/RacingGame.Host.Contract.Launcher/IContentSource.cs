namespace RacingGame.Host;

/// <summary>
/// Contenu lu par le launcher (catalogues, rejeux, options) : octets et listage par chemin relatif au package, dossier utilisateur, moteur.
/// Invisible des clients : ils nomment un dossier de contenu (<see cref="HostLaunch.ContentRoot"/>), comme l'API C.
/// </summary>
public interface IContentSource
{
    HostEngine Engine { get; }
    /// <summary>Chemin absolu du dossier des réglages utilisateur.</summary>
    string UserDataDirectory { get; }
    bool Exists(string path);
    /// <exception cref="FileNotFoundException">Fichier absent.</exception>
    byte[] ReadBytes(string path);
    /// <summary>Noms seuls, triés ordinalement ; vide si le dossier n'existe pas.</summary>
    IReadOnlyList<string> ListDirectories(string path);
    /// <summary>Chemin absolu du fichier s'il existe sur le disque (banques audio lues en flux) ; faux sinon.</summary>
    bool TryGetDiskPath(string path, out string diskPath);
    /// <summary>Le moteur sait instancier la scène (chemin relatif au contenu) ; vrai sans validation.</summary>
    bool SceneExists(string path);
    /// <summary>Avertissement du catalogue (paquet ignoré) ; sans effet par défaut.</summary>
    void Warn(string message);
}
