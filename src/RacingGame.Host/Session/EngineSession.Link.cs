using System.Diagnostics;
using RacingGame.Controls.DirectInput;

namespace RacingGame.Host;

public sealed partial class EngineSession
{
    private static int s_linkCounter;
    private static readonly long QuitTimeout = Stopwatch.Frequency * 10;

    private LauncherLink? _link;
    private RemoteOptionCatalog? _remote;
    private ReadOnlyOptionCatalog? _localReadOnly;
    private bool _paused;
    private string? _pausedPage;
    private bool _relaunch;
    private long _quitDeadline;

    /// <summary>Le jeu lancé a ouvert le lien (sinon partie autonome).</summary>
    public bool IsLinked => _link is { IsConnected: true } link && link.GamePid != 0;

    /// <summary>Prêt : options du dossier utilisateur ; lié : catalogue à distance ; partie hors lien : lecture seule.</summary>
    public IOptionCatalog Options => LauncherOptions.For(Source);

    private IOptionSource Source =>
        State == EngineSessionState.Ready ? _data.Options
        : IsLinked && _remote is not null ? _remote
        : _localReadOnly ??= new ReadOnlyOptionCatalog(_data.Options);

    /// <summary><c>session</c> ou <c>ffb</c> quand <see cref="State"/> vaut <see cref="EngineSessionState.Paused"/>.</summary>
    public string? PausedPage => State == EngineSessionState.Paused ? _pausedPage : null;

    /// <summary>Poignée de la fenêtre du launcher, envoyée dans <c>welcome</c>.</summary>
    public nint WindowHandle { get; set; }

    /// <summary>Le launcher est passé devant ; le jeu reprend (décompte côté jeu).</summary>
    public void Resume() => SendToGame(new ResumeMessage());

    /// <summary>Comme <see cref="Resume"/>, avec un nouvel essai.</summary>
    public void Restart() => SendToGame(new RestartMessage());

    /// <summary>Demande la sortie du jeu ; <see cref="EngineSessionState.Ready"/> à la sortie du processus, ou après 10 s.</summary>
    public void Quit()
    {
        if (_process is null || !IsLinked || _link is null) return;
        _link.Send(new QuitMessage());
        _quitDeadline = Stopwatch.GetTimestamp() + QuitTimeout;
    }

    /// <summary>Quitte le jeu puis le relance dès <see cref="EngineSessionState.Ready"/> avec la requête courante.</summary>
    public void NewSession()
    {
        if (_process is null || !IsLinked) return;
        Quit();
        _relaunch = true;
    }

    private void SendToGame(ILinkMessage message)
    {
        if (_link is null || State != EngineSessionState.Paused) return;
        WindowFocus.BringToFront(_link.GameWindow);
        _link.Send(message);
    }

    private (string File, string Arguments) StartLink(string sessionPath)
    {
        EndLink();
        if (!_settings.Arguments.Contains("{link}", StringComparison.Ordinal)) return EngineLaunch.Build(_settings, sessionPath);
        string name = $"RacingGame.Link.{Environment.ProcessId}.{Interlocked.Increment(ref s_linkCounter)}";
        _link = LauncherLink.Create(name, WindowHandle);
        _remote = new RemoteOptionCatalog(_link);
        return EngineLaunch.Build(_settings, sessionPath, name);
    }

    private void UpdateLink()
    {
        if (_link is null) return;
        _link.Update();
        while (_link.TryRead(out ILinkMessage message))
        {
            if (_remote!.Accept(message)) continue;
            switch (message)
            {
                case PausedMessage paused:
                    _paused = true;
                    _pausedPage = paused.Page;
                    break;
                case ResumedMessage:
                    _paused = false;
                    break;
            }
        }
        if (!_link.IsConnected) _paused = false;
    }

    private void EndLink()
    {
        _link?.Dispose();
        _link = null;
        _remote = null;
        _paused = false;
        _pausedPage = null;
        _quitDeadline = 0;
    }
}

/// <summary>Options locales d'une partie hors lien (ou lien rompu) : lecture seule, quel que soit le verrou.</summary>
internal sealed class ReadOnlyOptionCatalog(IOptionSource inner) : IOptionSource
{
    public IReadOnlyList<string> Groups => inner.Groups;
    public string GroupLabel(string group) => inner.GroupLabel(group);
    public IReadOnlyList<OptionDescriptor> Descriptors => inner.Descriptors;
    public OptionState GetState(string id) => inner.GetState(id);
    public OptionSetResult Set(string id, OptionValue value) => new(OptionSetStatus.ReadOnly, inner.GetState(id).Value);
    public bool IsReadOnly => true;
    public long Revision => inner.Revision;
}
