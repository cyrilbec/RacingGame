using System.Globalization;

namespace RacingGame.Host;

/// <summary>
/// Catalogue d'options : table statique de descripteurs, lecture et écriture par délégués vers les magasins.
/// Façade mince : les règles sont celles des magasins, les groupes sont dans <c>OptionCatalog.*.cs</c>. Thread de l'interface ou du moteur.
/// </summary>
public sealed partial class OptionCatalog : IOptionSource
{
    private static readonly string[] AllGroups = ["session", "weather", "time", "car", "setup", "controls", "hud", "ffb", "view", "render", "render-image", "render-light", "render-world", "render-mirrors", "simulation", "wildlife", "outputs"];

    private static readonly Dictionary<string, string> GroupLabels = new()
    {
        ["session"] = "Partie", ["weather"] = "Météo", ["time"] = "Heure",["car"] = "Voiture", ["setup"] = "Réglages", ["controls"] = "Commandes", ["hud"] = "HUD", ["ffb"] = "Retour de force",
        ["view"] = "Vue", ["render"] = "Rendu", ["render-image"] = "Image", ["render-light"] = "Lumière et ombres",
        ["render-world"] = "Décor et particules", ["render-mirrors"] = "Rétroviseurs", ["simulation"] = "Simulation", ["wildlife"] = "Faune", ["outputs"] = "Sorties de ressenti",
    };

    private static readonly IReadOnlyList<OptionChoice> NoChoices = [];

    private readonly HostContent _content;
    private readonly List<OptionEntry> _entries = [];
    private readonly Dictionary<string, OptionEntry> _byId = new(StringComparer.Ordinal);
    private OptionDescriptor[] _descriptors = [];
    private HostSettings _settings;
    private long _revision;

    private OptionCatalog(HostContent content, ControlsService? controls, GameBinding? game)
    {
        _content = content;
        _game = game;
        // Hors partie sans HostUserData : service de commandes propre au catalogue (sans boucle, sans périphérique).
        Controls = controls ?? new ControlsService(new ControlsServiceOptions { UserDataDirectory = content.UserDataDirectory });
        _settings = OpenSettings();
        BuildSession();
        if (game is not null) _vehicleIndex = Math.Max(0, Array.IndexOf(_vehicleIds, game.VehicleId));
        BuildWeather();
        BuildTime();
        BuildWildlife();
        BuildCar();
        BuildSetup();
        BuildControls();
        BuildHud();
        BuildFfb();
        BuildView();
        BuildRender();
        BuildSimulation();
        BuildOutputs();
        _descriptors = [.. _entries.Select(e => e.Descriptor)];
        RefreshVehicleDescriptors();
        BindCockpit();
    }

    private readonly GameBinding? _game;

    private HostSettings OpenSettings() => new(_content.UserDataDirectory, Controls.Cockpit, _content.Engine);

    private void UpdateDescriptor(string id, Func<OptionDescriptor, OptionDescriptor> change)
    {
        int index = _entries.FindIndex(e => e.Descriptor.Id == id);
        _entries[index].Descriptor = change(_entries[index].Descriptor);
        if (index < _descriptors.Length) _descriptors[index] = _entries[index].Descriptor;
    }

    /// <summary>Bornes qui dépendent du véhicule : carburant et niveaux du cockpit.</summary>
    private void RefreshVehicleDescriptors()
    {
        UpdateDescriptor("session.fuel", d => d with { Max = FuelMaxLiters(Vehicle) });
        RefreshCockpitDescriptors();
        RefreshSetupDescriptors();
    }

    /// <summary>Catalogue hors partie sur le dossier utilisateur du contenu.</summary>
    public static OptionCatalog Open(HostContent content) => new(content, null, null);

    /// <summary>Catalogue branché sur le <see cref="ControlsService"/> d'un <see cref="HostUserData"/>.</summary>
    internal static OptionCatalog Open(HostContent content, ControlsService controls) => new(content, controls, null);

    /// <summary>Catalogue de la partie : les réglages du véhicule et du profil sont ceux de la session.</summary>
    internal static OptionCatalog OpenInGame(HostContent content, ControlsService controls, GameBinding game) => new(content, controls, game);

    internal ControlsService Controls { get; }

    public IReadOnlyList<string> Groups => AllGroups;

    /// <summary>Groupes et libellés : table statique, partagée avec le catalogue à distance.</summary>
    internal static IReadOnlyList<string> GroupIds => AllGroups;

    internal static string LabelOfGroup(string group) => GroupLabels.TryGetValue(group, out string? label) ? label : group;

    public string GroupLabel(string group) => GroupLabels.TryGetValue(group, out string? label) ? label : group;

    public IReadOnlyList<OptionDescriptor> Descriptors => _descriptors;

    public bool IsReadOnly { get; internal set; }

    public long Revision => _revision;

    /// <summary>Le profil actif a changé : les états <c>controls.*</c> et <c>ffb.*</c> sont à relire.</summary>
    internal void Touch() => _revision++;

    public OptionState GetState(string id)
    {
        if (!_byId.TryGetValue(id, out OptionEntry? entry)) return new(default, false, false, NoChoices);
        if (entry.UnitText?.Invoke() is { } unit && unit != entry.Descriptor.Unit) UpdateDescriptor(id, d => d with { Unit = unit });
        return new(entry.Read(), entry.Visible?.Invoke() ?? true, entry.Enabled?.Invoke() ?? true, entry.Choices?.Invoke() ?? NoChoices);
    }

    public OptionSetResult Set(string id, OptionValue value)
    {
        if (!_byId.TryGetValue(id, out OptionEntry? entry)) return new(OptionSetStatus.Rejected, default);
        if (IsReadOnly) return new(OptionSetStatus.ReadOnly, entry.Read());
        OptionState state = GetState(id);
        if (!state.Visible || !state.Enabled) return new(OptionSetStatus.Rejected, state.Value);
        OptionDescriptor d = entry.Descriptor;
        OptionSetStatus status = OptionSetStatus.Applied;
        switch (d.Kind)
        {
            case OptionKind.Toggle:
                value = OptionValue.Of(value.AsBool);
                break;
            case OptionKind.Integer or OptionKind.Real or OptionKind.Date or OptionKind.Time:
                if (double.IsNaN(value.Number) || double.IsInfinity(value.Number)) return new(OptionSetStatus.Rejected, state.Value);
                double clamped = Math.Clamp(value.Number, d.Min, d.Max);
                if (clamped != value.Number) status = OptionSetStatus.Clamped;
                clamped = Math.Clamp(Math.Round(clamped / d.Step) * d.Step, d.Min, d.Max);
                value = OptionValue.Of(d.Kind != OptionKind.Real ? Math.Round(clamped) : Math.Round(clamped, 6));
                break;
            case OptionKind.Text:
                if (value.Choice is null) return new(OptionSetStatus.Rejected, state.Value);
                value = OptionValue.Of(value.Choice.Trim());
                break;
            case OptionKind.Choice:
                if (value.Choice is null || !state.Choices.Any(c => c.Id == value.Choice)) return new(OptionSetStatus.Rejected, state.Value);
                value = OptionValue.Of(value.Choice);
                break;
        }

        if (!entry.Write(value)) return new(OptionSetStatus.Rejected, entry.Read());
        _revision++;
        if (entry.InRequest || id.StartsWith("session.", StringComparison.Ordinal) || id.StartsWith("weather.", StringComparison.Ordinal)) SaveRequest();
        return new(status, entry.Read());
    }

    /// <summary>Relit les magasins (météo, gomme, rendu, simulation).</summary>
    public void Reload()
    {
        _settings = OpenSettings();
        _setupLibrary = null;
        _setupChoices = null;
        _revision++;
    }

    private void SaveRequest()
    {
        try { BuildRequest().Save(Path.Combine(_content.UserDataDirectory, SessionRequest.FileName)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Tout est écrit à chaque <c>Set</c>, <c>session-request.json</c> compris.</summary>
    public void Flush() => Controls.Flush();

    private OptionEntry Add(OptionEntry entry)
    {
        _entries.Add(entry);
        _byId.Add(entry.Descriptor.Id, entry);
        return entry;
    }

    private static string Invariant(int value) => value.ToString(CultureInfo.InvariantCulture);
}
