namespace RacingGame.ForceFeedback;

/// <summary>
/// Force-feedback processing stages known to the composition. Filled at composition time, before the runtime is created; read-only
/// afterwards, so it takes no lock. <see cref="Register"/> must not be called once a runtime reads the catalog.
/// </summary>
public sealed class ForceFeedbackProcessorCatalog
{
    public const string DefaultId = "physique";

    private readonly List<ForceFeedbackProcessorDescriptor> _entries = [];

    private ForceFeedbackProcessorCatalog(ForceFeedbackProcessorDescriptor physical) => _entries.Add(physical);

    /// <summary>The default stage: <see cref="ForceFeedbackProcessor"/>, one shared instance.</summary>
    public static ForceFeedbackProcessorDescriptor Physical { get; } = new(
        DefaultId, "Physique", UsesMixSettings: true, (s, g, r, sys) => new ForceFeedbackProcessor(s, g, r, sys));

    /// <param name="physical">Replaces how the default stage is built, under the same identifier (vehicle workshop); null: <see cref="Physical"/>.</param>
    public static ForceFeedbackProcessorCatalog CreateDefault(ForceFeedbackProcessorFactory? physical = null) =>
        new(physical is null ? Physical : Physical with { Create = physical });

    /// <summary>Entries in registration order, the default stage first.</summary>
    public IReadOnlyList<ForceFeedbackProcessorDescriptor> Entries => _entries;

    /// <exception cref="ArgumentException">The identifier is empty, blank or already registered.</exception>
    public void Register(ForceFeedbackProcessorDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        if (string.IsNullOrWhiteSpace(descriptor.Id)) throw new ArgumentException("Identifiant de processeur vide.", nameof(descriptor));
        if (Find(descriptor.Id) is not null) throw new ArgumentException($"Processeur « {descriptor.Id} » déjà enregistré.", nameof(descriptor));
        _entries.Add(descriptor);
    }

    /// <summary>The entry with this identifier; null, empty or unknown identifiers resolve to the default stage.</summary>
    public ForceFeedbackProcessorDescriptor Resolve(string? id) =>
        string.IsNullOrEmpty(id) ? _entries[0] : Find(id) ?? _entries[0];

    private ForceFeedbackProcessorDescriptor? Find(string id)
    {
        foreach (ForceFeedbackProcessorDescriptor entry in _entries)
            if (string.Equals(entry.Id, id, StringComparison.Ordinal)) return entry;
        return null;
    }
}
