namespace RacingGame.Host;

public sealed class UserDataLock : IDisposable
{
    public const string FileName = "session.lock";

    private FileStream? _stream;

    private UserDataLock(FileStream stream) => _stream = stream;

    /// <summary>Prend le verrou du dossier ; null si un autre processus ou une autre instance le tient (5 essais espacés de 20 ms).</summary>
    public static UserDataLock? TryAcquire(string userDataDirectory)
    {
        Directory.CreateDirectory(userDataDirectory);
        string path = Path.Combine(userDataDirectory, FileName);
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                return new UserDataLock(new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (attempt < 4) Thread.Sleep(20);
            }
        }

        return null;
    }

    /// <summary>Vrai si le verrou est tenu ; fichier absent : faux, sans l'ouvrir.</summary>
    public static bool IsHeld(string userDataDirectory)
    {
        string path = Path.Combine(userDataDirectory, FileName);
        if (!File.Exists(path)) return false;
        try
        {
            using FileStream probe = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return false;
        }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return true; }
    }

    public static bool IsAnyHeld()
    {
        foreach (HostEngine engine in Enum.GetValues<HostEngine>())
            if (IsHeld(HostPaths.EngineDirectory(engine))) return true;
        return false;
    }

    /// <summary>Variante sans allocation de dossier : <paramref name="directories"/> préparés une fois par l'appelant.</summary>
    internal static bool IsAnyHeld(string[] directories)
    {
        foreach (string directory in directories)
            if (IsHeld(directory)) return true;
        return false;
    }

    public void Dispose()
    {
        _stream?.Dispose();
        _stream = null;
    }
}
