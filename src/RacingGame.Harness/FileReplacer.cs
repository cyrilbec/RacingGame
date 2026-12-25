namespace RacingGame.Harness;

/// <summary>
/// Remplacement d'un fichier par sa nouvelle version. Sous Windows, un lecteur de passage (page de visualisation, antivirus, indexeur) refuse le remplacement tant qu'il tient
/// le fichier ouvert : on réessaie pendant deux secondes, car abandonner ferait perdre un calcul de plusieurs heures.
/// </summary>
public static class FileReplacer
{
    private const int Attempts = 40;

    /// <summary>
    /// Réécrit un petit fichier d'avancement sur place, sans refuser les lecteurs ; faux si l'écriture est refusée, la suivante le remettra à jour. Un lecteur peut tomber sur un
    /// fichier à moitié écrit : il relit. Jamais pour un état dont dépend un calcul.
    /// </summary>
    public static bool TryWriteInPlace(string path, ReadOnlySpan<byte> content)
    {
        try
        {
            using FileStream stream = new(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete, 1);
            stream.Write(content);
            stream.SetLength(content.Length);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <param name="wait">Attente entre deux essais ; nul : 50 ms.</param>
    public static void Replace(string temporary, string path, Action? wait = null)
    {
        for (int attempt = 1; ; attempt++)
        {
            try { File.Move(temporary, path, overwrite: true); return; }
            catch (Exception ex) when (attempt < Attempts && ex is (IOException or UnauthorizedAccessException))
            {
                if (wait is null) Thread.Sleep(50); else wait();
            }
        }
    }
}
