using System.Diagnostics;

namespace RacingGame.Host;

public static class EngineLaunch
{
    public static (string FileName, string Arguments) Build(EngineLaunchSettings s, string sessionPath)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (sessionPath.Contains('"') || s.ContentDirectory.Contains('"'))
            throw new ArgumentException("Guillemet interdit dans un chemin de lancement.");
        string arguments = s.Arguments
            .Replace("{session}", "\"" + sessionPath + "\"", StringComparison.Ordinal)
            .Replace("{content}", "\"" + s.ContentDirectory + "\"", StringComparison.Ordinal);
        return (s.ExecutablePath, arguments);
    }

    /// <summary>Comme <see cref="Build(EngineLaunchSettings, string)"/>, et remplace aussi <c>{link}</c> par le nom du tube.</summary>
    public static (string FileName, string Arguments) Build(EngineLaunchSettings s, string sessionPath, string linkName)
    {
        (string fileName, string arguments) = Build(s, sessionPath);
        if (linkName.Contains('"')) throw new ArgumentException("Guillemet interdit dans un nom de tube.");
        return (fileName, arguments.Replace("{link}", "\"" + linkName + "\"", StringComparison.Ordinal));
    }

    /// <summary>Éditeur Unreal (variable <c>RACINGGAME_UNREAL</c>, sinon plus haute version 5.5 au moins sous <c>Epic Games</c>) ; null si absent.</summary>
    public static string? FindUnrealEditor() => FindUnrealEditor(
        Environment.GetEnvironmentVariable("RACINGGAME_UNREAL"),
        [Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Epic Games"),
         Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE") ?? "", "Epic Games")]);

    internal static string? FindUnrealEditor(string? unrealVariable, IReadOnlyList<string> epicGamesRoots)
    {
        static string Exe(string root) => Path.Combine(root, "Engine", "Binaries", "Win64", "UnrealEditor.exe");
        if (!string.IsNullOrWhiteSpace(unrealVariable) && File.Exists(Exe(unrealVariable))) return Exe(unrealVariable);
        foreach (string root in epicGamesRoots)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
            List<(Version Version, string Path)> found = [];
            foreach (string dir in Directory.EnumerateDirectories(root, "UE_5.*"))
            {
                string name = System.IO.Path.GetFileName(dir)[3..];
                if (Version.TryParse(name, out Version? v) && v >= new Version(5, 5) && File.Exists(Exe(dir))) found.Add((v, dir));
            }
            if (found.Count > 0) return Exe(found.OrderByDescending(f => f.Version).First().Path);
        }
        return null;
    }

    /// <summary>Réglages enregistrés (communs à tous les worktrees) ramenés au dépôt d'où le launcher tourne : arguments ou contenu
    /// qui visent un autre dépôt ou un chemin disparu reprennent les défauts ; l'exécutable est gardé tant qu'il existe.
    /// Hors dépôt (<paramref name="repositoryRoot"/> null) : inchangés.</summary>
    public static EngineLaunchSettings Reconcile(EngineLaunchSettings stored, EngineLaunchSettings defaults, string? repositoryRoot)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(defaults);
        if (repositoryRoot is null) return stored;
        string current = Path.GetFullPath(repositoryRoot);
        bool Stale(string path)
        {
            if (!Path.IsPathRooted(path)) return false;
            if (!File.Exists(path) && !Directory.Exists(path)) return true;
            string? other = FindRepositoryRoot(path);
            return other is not null && !string.Equals(Path.GetFullPath(other), current, StringComparison.OrdinalIgnoreCase);
        }
        string executable = File.Exists(stored.ExecutablePath) ? stored.ExecutablePath : defaults.ExecutablePath;
        // Les chemins des arguments sont les segments entre guillemets.
        bool stale = stored.Arguments.Length == 0 || Stale(stored.ContentDirectory)
            || stored.Arguments.Split('"').Where((_, i) => i % 2 == 1).Any(Stale);
        return (stale ? defaults : stored) with { ExecutablePath = executable };
    }

    /// <summary>Remonte jusqu'au dossier qui contient <c>RacingGame.sln</c>.</summary>
    public static string? FindRepositoryRoot(string startDirectory)
    {
        for (DirectoryInfo? d = new(startDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "RacingGame.sln"))) return d.FullName;
        return null;
    }
}

/// <summary>Processus d'un moteur lancé ; remplaçable dans les scénarios.</summary>
internal interface IEngineProcess : IDisposable
{
    bool HasExited { get; }
}

internal sealed class SystemEngineProcess(Process process) : IEngineProcess
{
    public bool HasExited => process.HasExited;
    public void Dispose() => process.Dispose();
}

public sealed partial class EngineSession : ILauncherSession
{
    private readonly HostUserData _data;
    private readonly EngineLaunchSettings _settings;
    private readonly Func<string, string, IEngineProcess> _start;
    private IEngineProcess? _process;

    public EngineSession(HostUserData data, EngineLaunchSettings settings) : this(data, settings, StartSystem) { }

    /// <summary>Démarreur de processus simulé pour les scénarios : (fichier, arguments) → processus.</summary>
    internal EngineSession(HostUserData data, EngineLaunchSettings settings, Func<string, string, IEngineProcess> start)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _start = start ?? throw new ArgumentNullException(nameof(start));
    }

    private static IEngineProcess StartSystem(string file, string arguments)
    {
        Process process = Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = false })
            ?? throw new InvalidOperationException("Le processus n'a pas démarré.");
        return new SystemEngineProcess(process);
    }

    private string Directory => HostPaths.UserDataDirectory(_settings.Engine);

    public EngineSessionState State =>
        _process is null && !UserDataLock.IsHeld(Directory) ? EngineSessionState.Ready
        : _paused && IsLinked ? EngineSessionState.Paused
        : EngineSessionState.Running;

    public bool CanLaunch => State == EngineSessionState.Ready && File.Exists(_settings.ExecutablePath);

    public string? Error { get; private set; }

    /// <summary>Rejeu choisi sur la page Partie ; nul ou vide = partie normale. Vérifié au lancement par <see cref="HostReplays.TryPrepare"/>.</summary>
    public string? ReplayPath { get; set; }

    public bool Launch()
    {
        Error = null;
        if (!CanLaunch)
        {
            Error = State == EngineSessionState.Running ? "Une partie est déjà en cours." : $"Exécutable introuvable : {_settings.ExecutablePath}";
            return false;
        }

        try
        {
            _data.Flush();
            SessionRequest request = _data.Options.BuildRequest();
            if (ReplayPath is { Length: > 0 } replay)
            {
                // Verdict à la création : un refus reste sur la page Partie, sans requête écrite ni processus démarré.
                if (!HostReplays.TryPrepare(new DirectoryHostContent(_settings.ContentDirectory, Directory, _settings.Engine), replay, replay,
                        out _, out string verdict))
                {
                    Error = verdict;
                    return false;
                }
                request = request with { ReplayPath = replay };
            }
            string sessionPath = Path.Combine(Directory, SessionRequest.FileName);
            request.Save(sessionPath);
            (string file, string arguments) = StartLink(sessionPath);
            try { _process = _start(file, arguments); }
            catch { EndLink(); throw; }
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException
            or ArgumentException or System.ComponentModel.Win32Exception)
        {
            Error = e.Message;
            return false;
        }
    }

    public void Update()
    {
        UpdateLink();
        if (_process is { HasExited: true } || (_quitDeadline != 0 && Stopwatch.GetTimestamp() > _quitDeadline))
        {
            _process?.Dispose();
            _process = null;
            EndLink();
            _data.Reload();
        }
        if (_relaunch && State == EngineSessionState.Ready)
        {
            _relaunch = false;
            Launch();
        }
    }

    public void Dispose()
    {
        _process?.Dispose();
        _process = null;
        EndLink();
    }
}
