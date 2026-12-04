namespace RacingGame.Host;

public sealed record EngineLaunchSettings(HostEngine Engine, string ExecutablePath, string Arguments, string ContentDirectory);

public static class EngineLaunch
{
    public static (string FileName, string Arguments) Build(EngineLaunchSettings s, string sessionPath) => throw new NotImplementedException();
    public static string? FindRepositoryRoot(string startDirectory) => throw new NotImplementedException();
}

public enum EngineSessionState : byte { Ready = 0, Running = 1 }

/// <summary>Processus d'un moteur lancé ; remplaçable dans les scénarios.</summary>
internal interface IEngineProcess : IDisposable
{
    bool HasExited { get; }
}

public sealed class EngineSession : IDisposable
{
    public EngineSession(HostUserData data, EngineLaunchSettings settings) => throw new NotImplementedException();

    /// <summary>Démarreur de processus simulé pour les scénarios : (fichier, arguments) → processus.</summary>
    internal EngineSession(HostUserData data, EngineLaunchSettings settings, Func<string, string, IEngineProcess> start)
        => throw new NotImplementedException();

    public EngineSessionState State => throw new NotImplementedException();
    public bool CanLaunch => throw new NotImplementedException();
    public string? Error => throw new NotImplementedException();
    public bool Launch() => throw new NotImplementedException();
    public void Update() => throw new NotImplementedException();
    public void Dispose() => throw new NotImplementedException();
}
