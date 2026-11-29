namespace RacingGame.Frontend.Content;

/// <summary>Accès au contenu par chemins relatifs, séparateur '/', sans "res://".</summary>
public interface IContentStore
{
    bool FileExists(string path);
    /// <exception cref="FileNotFoundException">Fichier absent.</exception>
    Stream OpenRead(string path);
    /// <summary>Noms seuls, triés ordinalement.</summary>
    IReadOnlyList<string> ListDirectories(string path);
}
