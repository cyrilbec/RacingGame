namespace RacingGame.Host;

/// <summary>
/// Contenu fourni par le client à l'hôte : octets et listage par chemin relatif au package, dossier utilisateur, moteur.
/// Seule interface du contrat qu'un client implémente (le moteur de ressources du client est la seule source de ses fichiers).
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
}
