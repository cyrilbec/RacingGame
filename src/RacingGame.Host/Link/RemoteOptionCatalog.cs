namespace RacingGame.Host;

/// <summary>Catalogue du jeu vu du launcher : descripteurs du dernier <c>state</c>, états du dernier <c>state</c>, <c>Set</c> par le tube.</summary>
internal sealed class RemoteOptionCatalog : IOptionCatalog
{
    private static readonly IReadOnlyList<OptionChoice> NoChoices = [];

    private readonly LauncherLink _link;
    private Snapshot _snapshot = new([], new(StringComparer.Ordinal));
    private int _seq;
    private long _revision;

    public RemoteOptionCatalog(LauncherLink link) => _link = link;

    /// <summary>Prend en compte un message du jeu (<c>state</c>, <c>setResult</c>) ; faux s'il ne le concerne pas.</summary>
    public bool Accept(ILinkMessage message)
    {
        switch (message)
        {
            case StateMessage state:
                Dictionary<string, WireOption> byId = new(state.Options.Count, StringComparer.Ordinal);
                foreach (WireOption option in state.Options) byId[option.Id] = option;
                // Instantané remplacé en bloc : jamais d'état à moitié lu.
                _snapshot = new Snapshot(state.Descriptors ?? _snapshot.Descriptors, byId);
                _revision++;
                return true;
            case SetResultMessage:
                return true;
            default:
                return false;
        }
    }

    public IReadOnlyList<string> Groups => OptionCatalog.GroupIds;

    public string GroupLabel(string group) => OptionCatalog.LabelOfGroup(group);

    public IReadOnlyList<OptionDescriptor> Descriptors => _snapshot.Descriptors;

    public OptionState GetState(string id) =>
        _snapshot.ById.TryGetValue(id, out WireOption? option)
            ? new OptionState(new OptionValue(option.N, option.C), option.V, option.E, option.Choices ?? NoChoices)
            : new OptionState(default, false, false, NoChoices);

    public OptionSetResult Set(string id, OptionValue value)
    {
        if (IsReadOnly) return new OptionSetResult(OptionSetStatus.ReadOnly, GetState(id).Value);
        _link.Send(new SetMessage(++_seq, id, value.Number, value.Choice));
        return new OptionSetResult(OptionSetStatus.Pending, value);
    }

    public bool IsReadOnly => !_link.IsConnected;

    public long Revision => _revision;

    private sealed record Snapshot(IReadOnlyList<OptionDescriptor> Descriptors, Dictionary<string, WireOption> ById);
}
