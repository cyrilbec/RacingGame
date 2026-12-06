namespace RacingGame.Host;

/// <summary>Source d'options de l'hôte (catalogue local, catalogue du jeu lié, copie en lecture seule) ; le launcher ne la voit que par <see cref="IOptionCatalog"/> (<see cref="LauncherOptions"/>).</summary>
internal interface IOptionSource
{
    IReadOnlyList<string> Groups { get; }
    string GroupLabel(string group);
    IReadOnlyList<OptionDescriptor> Descriptors { get; }
    OptionState GetState(string id);
    OptionSetResult Set(string id, OptionValue value);
    bool IsReadOnly { get; }
    long Revision { get; }
}

/// <summary>Unique implémentation de <see cref="IOptionCatalog"/> : une vue stable sur une source d'options (la même vue pour la même source).</summary>
internal sealed class LauncherOptions : IOptionCatalog
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IOptionSource, LauncherOptions> Views = new();
    private readonly IOptionSource _source;

    private LauncherOptions(IOptionSource source) => _source = source;

    internal static LauncherOptions For(IOptionSource source) => Views.GetValue(source, s => new LauncherOptions(s));

    public IReadOnlyList<string> Groups => _source.Groups;
    public string GroupLabel(string group) => _source.GroupLabel(group);
    public IReadOnlyList<OptionDescriptor> Descriptors => _source.Descriptors;
    public OptionState GetState(string id) => _source.GetState(id);
    public OptionSetResult Set(string id, OptionValue value) => _source.Set(id, value);
    public bool IsReadOnly => _source.IsReadOnly;
    public long Revision => _source.Revision;
}
