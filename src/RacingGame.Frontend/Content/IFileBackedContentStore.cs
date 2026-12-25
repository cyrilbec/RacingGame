namespace RacingGame.Frontend.Content;

/// <summary>Contenu qui peut aussi donner le chemin disque d'un fichier.</summary>
public interface IFileBackedContentStore : IContentStore
{
    /// <summary>Chemin absolu du fichier s'il existe sur le disque ; faux sinon (le contenu reste lisible par <see cref="IContentStore.OpenRead"/>).</summary>
    bool TryGetDiskPath(string path, out string diskPath);
}
