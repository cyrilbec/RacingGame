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
            if (message is not SetMessage set) continue;
            OptionSetResult result = Options.Set(set.Id, new OptionValue(set.N, set.C));
            link.Send(new SetResultMessage(set.Seq, result.Status));
            _stateRequested = true;
        }
        if (link.Welcomed && link.IsConnected && (_stateRequested || Options.Revision != _sentRevision)) SendState(link);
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
