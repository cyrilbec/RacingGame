namespace RacingGame.Harness;

/// <summary>
/// Remplacement d'un fichier par sa nouvelle version. Sous Windows, un lecteur de passage (page de visualisation, antivirus, indexeur) refuse le remplacement tant qu'il tient
/// le fichier ouvert : on réessaie pendant deux secondes, car abandonner ferait perdre un calcul de plusieurs heures.
/// </summary>
public static class FileReplacer
{
    private const int Attempts = 40;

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
