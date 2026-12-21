using RacingGame.Controls;

namespace RacingGame.Host;

// Profils (liste, Nouveau, Dupliquer, Restaurer ; nom du profil).
public sealed partial class HostControls
{
    public IReadOnlyList<HostProfileInfo> Profiles =>
        _service.Library.Profiles.Select(p => new HostProfileInfo(p.Id.ToString("D"), p.Name)).ToArray();

    public string ActiveProfileId => Active.Id.ToString("D");

    public HostControlsResult SelectProfile(string id)
    {
        if (_readOnly()) return HostControlsResult.ReadOnly;
        ControlProfile? profile = Guid.TryParse(id, out Guid guid) ? _service.Library.Profiles.FirstOrDefault(p => p.Id == guid) : null;
        return profile is null ? Reject("Profil inconnu.") : Write(profile.Clone());
    }

    public HostControlsResult NewProfile(string name) => Write(ControlDefaults.Hardware(name));

    public HostControlsResult DuplicateProfile(string name) => Write(Active.Duplicate(name));

    public HostControlsResult RenameProfile(string name)
    {
        ControlProfile draft = Active.Clone();
        draft.Name = name;
        return Write(draft);
    }

    /// <summary>Valeurs par défaut du profil actif (transmission, embrayage, liaisons, retour de force), nom et identité conservés.</summary>
    public HostControlsResult RestoreProfile()
    {
        ControlProfile draft = Active.Clone(), defaults = DefaultsForActive();
        draft.Transmission = defaults.Transmission;
        draft.Clutch = defaults.Clutch;
        draft.LegacyKeyboardReverse = defaults.LegacyKeyboardReverse;
        draft.InputHudEnabled = defaults.InputHudEnabled;
        draft.SuspensionHubEnabled = defaults.SuspensionHubEnabled;
        draft.TyresHudEnabled = defaults.TyresHudEnabled;
        draft.StandingsHudEnabled = defaults.StandingsHudEnabled;
        draft.WheelRotationRangeDegrees = defaults.WheelRotationRangeDegrees;
        draft.Ffb = defaults.Ffb;
        draft.Bindings.Clear();
        foreach (ActionBindings binding in defaults.Bindings) draft.SetBindings(binding);
        return Write(draft);
    }

    private ControlProfile DefaultsForActive() => Active.LegacyKeyboardReverse
        ? ControlDefaults.Keyboard("Clavier", HostKeyboard.Default)
        : ControlDefaults.Hardware(Active.Name);
}
