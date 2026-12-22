using System.Globalization;
using RacingGame.Controls;
using RacingGame.Physics.Setup;
using FrontendVehicleCatalog = RacingGame.Frontend.Content.VehicleCatalog;

namespace RacingGame.Host;

// Groupe « setup » : réglages de garage par voiture et par circuit. Le magasin est vehicle-setups.json (VehicleSetupStore) ; la
// partie lit le réglage choisi à sa création (HostServices.CreateSession), jamais l'IA ni une course en ligne. Les réglages proposés
// viennent du bloc « setup » du manifeste (VehicleSetupOffers) : une ligne par réglage connu, visible si la voiture le propose.
public sealed partial class OptionCatalog
{
    /// <summary>Message quand le réglage est refusé en ligne : le serveur de course ne reçoit ni empreinte ni description du réglage.</summary>
    internal const string SetupOnlineMessage = "Course en ligne : la voiture garde son réglage d'origine, le réglage de garage n'est pas transmis aux autres joueurs.";

    private VehicleSetupStore? _setupStore;
    private VehicleSetupLibrary? _setupLibrary;
    private readonly Dictionary<string, VehicleSetupOffers> _setupOffers = [];
    private IReadOnlyList<OptionChoice>? _setupChoices;
    private string _setupName = "";
    private string? _setupNote;

    private bool SetupLocked => Mode != MultiplayerMode.None;

    private VehicleSetupLibrary SetupLibrary
    {
        get
        {
            if (_setupLibrary is not null) return _setupLibrary;
            _setupStore = new VehicleSetupStore(_content.UserDataDirectory);
            VehicleSetupLoadResult loaded = _setupStore.Load();
            _setupNote ??= loaded.Warning;
            return _setupLibrary = loaded.Library ?? new VehicleSetupLibrary();
        }
    }

    private VehicleSetupOffers SetupOffers
    {
        get
        {
            string id = VehicleId;
            if (_setupOffers.TryGetValue(id, out VehicleSetupOffers? known)) return known;
            VehicleSetupOffers offers;
            try { offers = FrontendVehicleCatalog.ReadSetupOffers(_content.AsContentStore(), Vehicle.ManifestPath); }
            catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException)
            {
                offers = VehicleSetupOffers.None;
                _setupNote = $"Réglages de la voiture illisibles : {e.Message}";
            }

            return _setupOffers[id] = offers;
        }
    }

    private string SelectedSetupName => SetupLibrary.SelectedName(VehicleId, Stage.Id);

    private VehicleSetup CurrentSetup => SetupLibrary.Get(VehicleId, Stage.Id, SelectedSetupName);

    private bool SetupEditable => !SetupLocked && !VehicleSetupLibrary.IsOrigin(SelectedSetupName) && SetupOffers.Items.Count > 0;

    /// <summary>Bornes qui dépendent de la voiture : une ligne par réglage connu, ses bornes et son pas viennent du manifeste.</summary>
    private void RefreshSetupDescriptors()
    {
        _setupChoices = null;
        _setupNote = null;
        VehicleSetupOffers offers = SetupOffers;
        foreach (SetupDefinition definition in SetupCatalog.All)
            if (offers.Find(definition.Id) is { } offer)
                UpdateDescriptor(ValueId(definition.Id), d => d with { Min = offer.Min, Max = offer.Max, Step = offer.Step });
    }

    private static string ValueId(string settingId) => "setup.value." + settingId;

    private double SetupValue(string id)
    {
        if (SetupOffers.Find(id) is not { } offer) return 0;
        return CurrentSetup.Values.TryGetValue(id, out double stored) ? offer.Clamp(stored) : offer.Origin;
    }

    private bool SetSetupValue(string id, double number)
    {
        if (!SetupEditable || SetupOffers.Find(id) is not { } offer) return false;
        double value = offer.Clamp(number);
        // À un demi-pas de l'origine, la valeur est l'origine : le réglage n'est pas écrit (il ne touche pas à la voiture).
        VehicleSetup setup = Math.Abs(value - offer.Origin) <= offer.Step * 0.5 + 1e-9 ? CurrentSetup.Without(id) : CurrentSetup.With(id, value);
        return StoreSetup(SelectedSetupName, setup, select: true);
    }

    private bool StoreSetup(string name, VehicleSetup setup, bool select)
    {
        VehicleSetupLibrary library = SetupLibrary;
        string previous = SelectedSetupName;
        if (!library.Save(VehicleId, Stage.Id, name, setup))
        {
            _setupNote = $"Enregistrement impossible : un nom valide est requis et {VehicleSetupLibrary.MaxNamedPerStage} réglages au plus par circuit.";
            return false;
        }

        if (!select) library.Select(VehicleId, Stage.Id, previous);
        _setupChoices = null;
        return PersistSetups();
    }

    private bool PersistSetups()
    {
        try
        {
            _setupStore!.Save(SetupLibrary);
            _setupNote = null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _setupNote = $"Réglages non enregistrés : {e.Message}";
        }

        return true;
    }

    private string UniqueSetupName(string wanted)
    {
        IReadOnlyList<string> names = SetupLibrary.Names(VehicleId, Stage.Id);
        string name = wanted;
        for (int n = 2; names.Contains(name, StringComparer.OrdinalIgnoreCase); n++)
        {
            string suffix = $" ({n})";
            name = (wanted.Length + suffix.Length > VehicleSetupLibrary.MaxNameLength ? wanted[..(VehicleSetupLibrary.MaxNameLength - suffix.Length)].TrimEnd() : wanted) + suffix;
        }

        return name;
    }

    private string NextSetupName()
    {
        IReadOnlyList<string> names = SetupLibrary.Names(VehicleId, Stage.Id);
        for (int n = names.Count + 1; ; n++)
            if (!names.Contains($"Réglage {n}", StringComparer.OrdinalIgnoreCase)) return $"Réglage {n}";
    }

    /// <summary>Enregistre une copie du réglage choisi sous un nouveau nom et la choisit.</summary>
    private bool CopySetup(string name)
    {
        if (SetupLocked || SetupOffers.Items.Count == 0) return true;
        if (StoreSetup(UniqueSetupName(name), CurrentSetup, select: true) && _setupNote is null) _setupName = "";
        return true;
    }

    private IReadOnlyList<OptionChoice> SetupChoices =>
        _setupChoices ??= [new(VehicleSetupLibrary.OriginName, VehicleSetupLibrary.OriginName + " (non modifiable)"),
            .. SetupLibrary.Names(VehicleId, Stage.Id).Select(name => new OptionChoice(name, name))];

    private string SetupStatus()
    {
        string note = _setupNote is null ? "" : " " + _setupNote;
        if (SetupLocked) return SetupOnlineMessage + note;
        if (SetupOffers.Items.Count == 0) return "Cette voiture ne déclare aucun réglage de garage." + note;
        string name = SelectedSetupName;
        string applied = "Le réglage est appliqué au lancement de la partie ou au redémarrage de la session (« Nouvelle partie ») ; « Recommencer » garde celui de la partie en cours. L'IA garde toujours le réglage d'origine.";
        return (VehicleSetupLibrary.IsOrigin(name)
            ? "Réglage d'origine : non modifiable. Enregistrez-le sous un nom ou dupliquez-le pour le régler. "
            : $"Réglage « {name} » choisi pour cette voiture sur ce circuit, enregistré à chaque changement. ") + applied + note;
    }

    private string SetupUnitText(string id, string unit)
    {
        if (SetupOffers.Find(id) is not { } offer) return unit;
        double value = SetupValue(id), delta = value - offer.Origin;
        string origin = offer.Origin.ToString("0.##", CultureInfo.InvariantCulture);
        string gap = Math.Abs(delta) < 1e-6 ? "égal à l'origine" : $"écart {delta.ToString("+0.##;-0.##", CultureInfo.InvariantCulture)}";
        return $"{unit}  (origine {origin} · {gap})".TrimStart();
    }

    private void BuildSetup()
    {
        Add(new(new("setup.profile", "setup", "Réglage", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(SelectedSetupName),
            v => { SetupLibrary.Select(VehicleId, Stage.Id, v.Choice!); return PersistSetups(); })
        { Choices = () => SetupChoices, Visible = () => SetupOffers.Items.Count > 0, Enabled = () => !SetupLocked });
        Add(new(new("setup.name", "setup", "Nom du nouveau réglage", OptionKind.Text, OptionApply.Immediate, 0, 0, 0, ""),
            () => OptionValue.Of(_setupName), v => { _setupName = v.Choice ?? ""; return true; })
        { Visible = () => SetupOffers.Items.Count > 0, Enabled = () => !SetupLocked });
        Add(new(new("setup.saveAs", "setup", "Enregistrer sous ce nom", OptionKind.Command, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(false),
            _ => CopySetup(VehicleSetupLibrary.NormalizeName(_setupName) ?? NextSetupName()))
        { Visible = () => SetupOffers.Items.Count > 0, Enabled = () => !SetupLocked });
        Add(new(new("setup.duplicate", "setup", "Dupliquer le réglage choisi", OptionKind.Command, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(false),
            _ => CopySetup(VehicleSetupLibrary.IsOrigin(SelectedSetupName) ? NextSetupName() : SelectedSetupName + " (copie)"))
        { Visible = () => SetupOffers.Items.Count > 0, Enabled = () => !SetupLocked });
        Add(new(new("setup.delete", "setup", "Supprimer le réglage choisi", OptionKind.Command, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(false),
            _ =>
            {
                if (SetupLibrary.Delete(VehicleId, Stage.Id, SelectedSetupName)) { _setupChoices = null; PersistSetups(); }
                return true;
            })
        { Visible = () => SetupOffers.Items.Count > 0, Enabled = () => SetupEditable });
        Add(new(new("setup.reset", "setup", "Remettre le réglage à l'origine", OptionKind.Command, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(false),
            _ => { StoreSetup(SelectedSetupName, VehicleSetup.Origin, select: true); return true; })
        { Visible = () => SetupOffers.Items.Count > 0, Enabled = () => SetupEditable && !CurrentSetup.IsOrigin });
        Add(new(new("setup.status", "setup", "État", OptionKind.Text, OptionApply.Immediate, 0, 0, 0, ""),
            () => OptionValue.Of(SetupStatus()), _ => false)
        { Visible = () => false, Enabled = () => false });
        foreach (SetupDefinition definition in SetupCatalog.All)
        {
            string id = definition.Id, unit = definition.Unit;
            Add(new(new(ValueId(id), "setup", definition.Label, OptionKind.Real, OptionApply.NextStart, 0, 1, 1, unit),
                () => OptionValue.Of(SetupValue(id)), v => SetSetupValue(id, v.Number))
            { Visible = () => SetupOffers.Find(id) is not null, Enabled = () => SetupEditable, UnitText = () => SetupUnitText(id, unit) });
        }
    }

    /// <summary>Réglage résolu pour une partie : celui choisi pour cette voiture et ce circuit ; d'origine en rejeu, en course en ligne ou sans choix.</summary>
    internal static VehicleSetup ResolveSetup(HostContent content, string vehicleId, string stageId, bool replay, MultiplayerMode mode)
    {
        if (replay || mode != MultiplayerMode.None) return VehicleSetup.Origin;
        VehicleSetupLibrary? library = new VehicleSetupStore(content.UserDataDirectory).Load().Library;
        return library?.Selected(vehicleId, stageId) ?? VehicleSetup.Origin;
    }
}
