using RacingGame.Controls.DirectInput;

namespace RacingGame.Host;

// Lien avec le launcher (contrat-lien.md) : connexion dans Start, messages lus et états envoyés dans Tick, sur le thread principal.
public sealed partial class GameHost
{
    private const int LinkConnectTimeoutMilliseconds = 5000;

    private GameLink? _link;
    private long _sentRevision = -1;
    private bool _stateRequested;

    /// <summary>Connexion au tube de <see cref="HostOptions.LinkName"/> ; échec : mode autonome, journal d'avertissement.</summary>
    private void ConnectLink()
    {
        if (_options.LinkName is not { Length: > 0 } name) return;
        string engine = _options.Content.Engine.ToString().ToLowerInvariant();
        _link = GameLink.TryConnect(name, engine, _options.WindowHandle, LinkConnectTimeoutMilliseconds, _options.Log);
        if (_link is null) Report(HostLogLevel.Warning, $"Lien du launcher indisponible ({name}) : mode autonome.");
    }

    /// <summary>Messages du launcher puis états ; sans message ni changement : aucune allocation.</summary>
    private void PumpLink()
    {
        if (_link is not { } link) return;
        link.Update();
        while (link.TryRead(out ILinkMessage message))
        {
            switch (message)
            {
                case SetMessage set:
                    OptionSetResult result = Options.Set(set.Id, new OptionValue(set.N, set.C));
                    link.Send(new SetResultMessage(set.Seq, result.Status));
                    _stateRequested = true;
                    break;
                case ResumeMessage when _pausedInLauncher:
                    ResumeFromLauncher();
                    break;
                case RestartMessage when _pausedInLauncher:
                    _loop?.QueueReset();
                    ResumeFromLauncher();
                    break;
                case QuitMessage:
                    _events.EnqueueQuitRequested();
                    break;
            }
        }
        if (_pausedInLauncher && !LinkUsable) _pausedInLauncher = false;   // tube rompu : pause autonome, Échap reprend
        if (link.Welcomed && link.IsConnected && (_stateRequested || Options.Revision != _sentRevision)) SendState(link);
    }

    /// <summary>Présentation de la raison <see cref="PauseReason.User"/> : la pause se règle dans le launcher.</summary>
    private bool _pausedInLauncher;

    private bool LinkUsable => _link is { IsConnected: true, Welcomed: true };

    /// <summary>
    /// Pause dans le launcher : raison User levée, launcher mis au premier plan par ce processus (qui le tient), puis <c>paused</c>.
    /// Faux si le lien n'est pas utilisable ou en rejeu / édition : l'appelant garde le comportement autonome.
    /// </summary>
    private bool TryPauseInLauncher(string page)
    {
        if (!_started || _pause is not { } pause || _link is not { } link || !LinkUsable || _replayDirector is not null) return false;
        if (pause.IsRaised(PauseReason.Editing)) return false;
        if (_pausedInLauncher) return true;
        _resumeRemaining = 0f;
        pause.Set(PauseReason.Countdown, false);
        pause.Set(PauseReason.User, true);
        _pausedInLauncher = true;
        WindowFocus.BringToFront(link.LauncherWindow);
        link.Send(new PausedMessage(page));
        return true;
    }

    /// <summary>Le launcher a déjà remis le jeu devant : <c>resumed</c>, puis décompte de reprise.</summary>
    private void ResumeFromLauncher()
    {
        _pausedInLauncher = false;
        _link?.Send(new ResumedMessage());
        if (_pause is { } pause) StartResumeCountdown(pause);
    }

    private void SendState(GameLink link)
    {
        OptionCatalog catalog = Options;
        IReadOnlyList<OptionDescriptor> descriptors = catalog.Descriptors;
        WireOption[] options = new WireOption[descriptors.Count];
        for (int i = 0; i < options.Length; i++)
        {
            OptionState state = catalog.GetState(descriptors[i].Id);
            options[i] = new WireOption(descriptors[i].Id, state.Value.Number, state.Value.Choice, state.Visible, state.Enabled,
                state.Choices.Count > 0 ? state.Choices : null);
        }
        _sentRevision = catalog.Revision;
        _stateRequested = false;
        link.Send(new StateMessage(_sentRevision, options, [.. descriptors]));
    }
}
