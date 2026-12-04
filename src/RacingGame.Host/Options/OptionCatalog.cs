namespace RacingGame.Host;

/// <summary>Catalogue d'options (contrat-options.md). Corps au prompt 04 et suivants.</summary>
public sealed class OptionCatalog : IOptionCatalog
{
    /// <summary>Catalogue hors partie sur le dossier utilisateur du contenu (prompt 04).</summary>
    public static OptionCatalog Open(HostContent content) => throw new NotImplementedException();

    public IReadOnlyList<string> Groups => throw new NotImplementedException();
    public string GroupLabel(string group) => throw new NotImplementedException();
    public IReadOnlyList<OptionDescriptor> Descriptors => throw new NotImplementedException();
    public OptionState GetState(string id) => throw new NotImplementedException();
    public OptionSetResult Set(string id, OptionValue value) => throw new NotImplementedException();
    public bool IsReadOnly => throw new NotImplementedException();
    public long Revision => throw new NotImplementedException();
    public void Reload() => throw new NotImplementedException();
    public SessionRequest BuildRequest() => throw new NotImplementedException();
    public void Flush() => throw new NotImplementedException();
}
