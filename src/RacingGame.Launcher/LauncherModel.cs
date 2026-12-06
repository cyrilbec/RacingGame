using RacingGame.Host;

namespace RacingGame.Launcher;

/// <summary>Modèle de la fenêtre : réglages du launcher, ouverture d'un moteur, session, touches tenues. Aucune règle : tout vient de Host.</summary>
public sealed class LauncherModel : IDisposable
{
    private readonly LauncherSettings _settings = LauncherSettings.Load();
    private readonly HashSet<int> _held = [];
    private nint _window;

    public HostEngine Engine => _settings.Engine;
    public ILauncherUserData? Data { get; private set; }
    public ILauncherSession? Session { get; private set; }
    public string? OpenError { get; private set; }

    public string ExecutablePath => _settings.For(Engine).ExecutablePath;

    public bool IsKeyDown(int code) => _held.Contains(code);

    public void Open(nint window)
    {
        _window = window;
        OpenEngine(_settings.Engine);
    }

    /// <summary>Change de moteur : <c>Flush</c>, <c>Dispose</c>, ouverture du dossier de l'autre moteur.</summary>
    public void OpenEngine(HostEngine engine)
    {
        Close();
        _settings.Engine = engine;
        _settings.Save();
        EngineLaunchSettings launch = _settings.For(engine);
        ILauncherServices services = LauncherHost.Services;
        string? content = string.IsNullOrEmpty(launch.ContentDirectory) ? services.ResolveContentRoot(null) : launch.ContentDirectory;
        if (content is null || !Directory.Exists(content))
        {
            OpenError = "Contenu du jeu introuvable.";
            return;
        }
        try
        {
            Data = services.OpenUserData(engine, content, _window, IsKeyDown);
            Session = services.CreateSession(Data, launch);
            OpenError = null;
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            Close();
            OpenError = e.Message;
        }
    }

    /// <summary>Nouveau chemin d'exécutable : sans effet tant qu'une partie est en cours.</summary>
    public void SetExecutablePath(string path)
    {
        if (Session is null || Session.State != EngineSessionState.Ready) return;
        EngineLaunchSettings current = _settings.For(Engine);
        if (current.ExecutablePath == path) return;
        _settings.Engines[Engine] = current with { ExecutablePath = path };
        _settings.Save();
        Session.Dispose();
        Session = LauncherHost.Services.CreateSession(Data!, _settings.For(Engine));
    }

    public void KeyDown(int code)
    {
        if (_held.Add(code)) Data?.Controls.NotifyKeyPress(code);
    }

    public void KeyUp(int code) => _held.Remove(code);

    public void SetFocused(bool focused)
    {
        if (!focused) _held.Clear();
        Data?.Controls.SetFocused(focused);
    }

    /// <summary>Minuterie d'interface : <c>ILauncherUserData.Update</c> puis <c>ILauncherSession.Update</c>.</summary>
    public void Update(double deltaSeconds)
    {
        Data?.Update(deltaSeconds);
        Session?.Update();
    }

    private void Close()
    {
        Session?.Dispose();
        Session = null;
        if (Data is not null)
        {
            Data.Flush();
            Data.Dispose();
            Data = null;
        }
    }

    public void Dispose() => Close();
}
