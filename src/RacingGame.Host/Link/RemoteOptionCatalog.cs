namespace RacingGame.Host;

/// <summary>Catalogue du jeu vu du launcher : descripteurs statiques, états du dernier <c>state</c>, <c>Set</c> par le tube.</summary>
internal sealed class RemoteOptionCatalog : IOptionCatalog
{
    public RemoteOptionCatalog(LauncherLink link) => throw new NotImplementedException();

    /// <summary>Prend en compte un message du jeu (<c>state</c>, <c>setResult</c>) ; faux s'il ne le concerne pas.</summary>
    public bool Accept(ILinkMessage message) => throw new NotImplementedException();

    public IReadOnlyList<string> Groups => throw new NotImplementedException();
    public string GroupLabel(string group) => throw new NotImplementedException();
    public IReadOnlyList<OptionDescriptor> Descriptors => throw new NotImplementedException();
    public OptionState GetState(string id) => throw new NotImplementedException();
    public OptionSetResult Set(string id, OptionValue value) => throw new NotImplementedException();
    public bool IsReadOnly => throw new NotImplementedException();
    public long Revision => throw new NotImplementedException();
}