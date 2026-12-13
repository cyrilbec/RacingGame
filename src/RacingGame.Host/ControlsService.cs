using RacingGame.Controls;
using RacingGame.Controls.DirectInput;
using RacingGame.ForceFeedback;
using RacingGame.Frontend.Settings;
using RacingGame.Session;
using RacingGame.Session.Driving;
using TransmissionKind = RacingGame.Controls.TransmissionMode;

namespace RacingGame.Host;

/// <summary>Dernières valeurs de commande à afficher (HUD des entrées) ; remplace l'événement InputHudUpdated.</summary>
public readonly record struct InputHudState(float Steering, float Throttle, float Brake, float Clutch, float Handbrake, bool Visible);

/// <summary>Réglages de construction de <see cref="ControlsService"/> (voir <see cref="HostOptions"/> pour le sens de chacun).</summary>
internal sealed record ControlsServiceOptions
{
    public required string UserDataDirectory { get; init; }
    public nint WindowHandle { get; init; }
    public IReadOnlyList<InputElement>? KeyboardElements { get; init; }
    public KeyboardBindings? DefaultKeyboard { get; init; }
    public Func<int, bool>? IsKeyDown { get; init; }
    public int? EscapeKeyCode { get; init; }
    public IReadOnlyList<IControlBackend> Backends { get; init; } = [];
    public bool Focused { get; init; } = true;
    public ForceFeedbackProcessorCatalog? Processors { get; init; }
    public TimeProvider? Clock { get; init; }
}

/// <summary>
/// Profils, sources de commande et propriétaire du retour de force, hors moteur. Créé une fois et emprunté par chaque
/// <see cref="GameHost"/> (il survit aux changements de voiture) ; l'hôte ne le libère que s'il l'a créé. Appelé sur le thread
/// du moteur uniquement : <see cref="Update"/> avant <see cref="GameHost.Tick"/> à chaque image.
/// </summary>
internal sealed partial class ControlsService : IDisposable
{
    private readonly ControlDevice _keyboard;
    private readonly Func<int, bool>? _isKeyDown;
    private readonly int _escapeKeyCode;
    private readonly List<DevicePress> _presses = [];
    private readonly CommandGates _gates = new();
    private readonly DrivingCommandMapper _mapper;
    private readonly List<IControlBackend> _backends = [];
    private readonly string _userData;
    private HashSet<(DeviceIdentity Device, InputElementId Input)> _additionalHeld = [];
    private HashSet<DeviceIdentity> _available = [];
    private IReadOnlyCollection<DeviceIdentity> _heldGearDevices = [];
    private bool _focused;
    private bool _editing;
    private long _generation;
    private long _attempt = -1;
    private long _ignorePressesBefore;
    private readonly TimeProvider? _clock;
    private long Now => (_loop?.Clock ?? _clock ?? TimeProvider.System).GetTimestamp();
    private ProfileFfb? _gainBeforeChange;
    private double _gainSaveRemaining;
    private readonly ProfileStore _store;
    private ConfiguredDriver? _driver;
    private readonly FastAxisChannel _fastAxes = new();
    private RealtimePhysicsLoop? _loop;

    /// <summary>Arbitre de pause posé par <see cref="GameHost"/> ; seul chemin vers la pause de la boucle.</summary>
    internal PauseArbiter? Arbiter { get; set; }
    internal bool IsKeyHeld(int code) => _isKeyDown?.Invoke(code) == true;
    private readonly ForceFeedbackRuntime _feedback;
    private Action? _reset;
    private Func<int?>? _engagedGear;

    public ControlsService(ControlsServiceOptions options)
    {
        _mapper = new(_gates);
        _clock = options.Clock;
        _userData = options.UserDataDirectory;
        _isKeyDown = options.IsKeyDown;
        _escapeKeyCode = options.EscapeKeyCode ?? HostKeys.Escape;
        _keyboard = new(ControlDefaults.KeyboardDevice, options.KeyboardElements ?? HostKeyboard.Elements, []);
        _store = new(Path.Combine(_userData, "controls"));
        var loaded = _store.Load();
        ProfileNotice = loaded.Warning;
        if (loaded.Library is { } library)
            Library = library;
        else
        {
            ControlProfile profile = ControlDefaults.Keyboard("Clavier", options.DefaultKeyboard ?? HostKeyboard.Default);
            Library = new ProfileLibrary { ActiveProfileId = profile.Id, Profiles = [profile] };
            if (loaded.Warning is null)
            {
                try { _store.Save(Library); }
                catch (Exception ex) when (IsProfileError(ex)) { ProfileNotice = $"Profil par défaut non sauvegardé. {ex.Message}"; }
            }
        }

        Cockpit = new(message => ProfileNotice = message);
        ProfileNotice ??= Cockpit.Load(_userData);

        _focused = options.Focused;
        SimulationSettings settings = SimulationSettings.Load(_userData);
        SimulationRate = new(settings.FrequencyHz);
        ForceFeedbackRate = new(settings.ForceFeedbackHz);
        bool native = options.WindowHandle != 0 && OperatingSystem.IsWindows();
        _feedback = new(ActiveProfile.Ffb, options.WindowHandle, native ? DirectInputWheelService.Create : null, _focused, SimulationRate, ForceFeedbackRate, options.Processors, _clock);
        foreach (IControlBackend backend in options.Backends) AddBackend(backend);
        RefreshSamples();
    }

    public SimulationRate SimulationRate { get; private set; }
    public ForceFeedbackRate ForceFeedbackRate { get; private set; }
    /// <summary>Per-vehicle cockpit, seat, FOV and mirror settings.</summary>
    public VehicleSettingsSession Cockpit { get; }
    public ProfileLibrary Library { get; private set; }
    public ControlProfile ActiveProfile => Library.ActiveProfile;
    public IReadOnlyList<DeviceSample> Samples { get; private set; } = [];
    public IReadOnlyList<ControlDevice> Devices { get; private set; } = [];
    public string FeedbackStatus => _feedback.Status;
    public string? InputStatus => (_feedback.Hardware as DirectInputWheelService)?.InputIssue;
    public bool IsFeedbackTestRunning => _feedback.IsTestRunning;
    public bool IsFocused => _focused;
    /// <summary>Un jeu tourne : périphériques relâchés (sortie FFB libérée, aucune entrée lue hors clavier).</summary>
    public bool IsSuspended { get; private set; }
    public bool IsEditing => _editing;
    /// <summary>Dernières commandes du pilote et visibilité du HUD des entrées.</summary>
    public InputHudState InputHud { get; private set; }
    public bool InputHudVisible { get; private set; }
    /// <summary>Suspension hub drawing; hidden by default, toggled by its control action and remembered in the profile.</summary>
    public bool SuspensionHubVisible { get; private set; }
    /// <summary>Held look command: 0 none, 1 left, 2 right, 3 behind (see <c>CameraRig.LookDirection</c>).</summary>
    public int LookDirection { get; private set; }
    public bool IsGearConfirmationRequired { get; private set; }
    public int? EngagedGear => _engagedGear?.Invoke();
    public int? RequestedGear => _driver?.Transmission.RequestedGear;
    public RealtimeLoopMetrics? LoopMetrics => _loop is { IsRunning: true } loop ? loop.Metrics : null;
    public string? ProfileNotice { get; private set; }
    public ForceFeedbackRuntime Feedback => _feedback;
    /// <summary>Action de côté que le service ne traite pas lui-même (caméra, panneaux, pages du tableau de bord).</summary>
    public event Action<ControlActionKind>? SideActionRequested;

    public void SetDamageMode(HostDamageMode mode) => Cockpit.SetDamageMode((RacingGame.Physics.Contracts.DamageMode)mode);

    public bool SetSimulationRate(int frequencyHz)
    {
        SimulationRate rate = new(frequencyHz);
        if (!(SimulationSettings.Load(_userData) with { FrequencyHz = rate.FrequencyHz }).Save(_userData)) return false;
        SimulationRate = rate;
        return true;
    }

    public bool SetTracksidePhysics(bool enabled) => (SimulationSettings.Load(_userData) with { TracksidePhysics = enabled }).Save(_userData);
    public bool SetTireBarriers(bool enabled) => (SimulationSettings.Load(_userData) with { TireBarriers = enabled }).Save(_userData);

    public bool SetForceFeedbackRate(int frequencyHz)
    {
        ForceFeedbackRate rate = new(frequencyHz);
        if (!(SimulationSettings.Load(_userData) with { ForceFeedbackHz = rate.FrequencyHz }).Save(_userData)) return false;
        ForceFeedbackRate = rate;
        return true;
    }

    public void Attach(RealtimePhysicsLoop loop, ConfiguredDriver? driver, Action reset, Func<int?> engagedGear,
        bool forceFeedback = true)
    {
        _loop = loop;
        _driver = driver;
        driver?.AttachFastAxes(_fastAxes);
        _reset = reset;
        _engagedGear = engagedGear;
        InputHudVisible = ActiveProfile.InputHudEnabled;
        SuspensionHubVisible = ActiveProfile.SuspensionHubEnabled;
        _attempt = loop.RequestedAttempt;
        IsGearConfirmationRequired = false;
        _heldGearDevices = [];
        Invalidate(releaseHeld: true);
        _feedback.Attach(forceFeedback ? loop : null);
    }

    public void Detach(RealtimePhysicsLoop loop)
    {
        if (_loop != loop) return;
        _feedback.Attach(null);
        (_feedback.Hardware as DirectInputWheelService)?.SetFastAxes(null, null);
        _loop = null;
        _driver?.AttachFastAxes(null);
        _driver = null;
        _reset = null;
        _engagedGear = null;
        IsGearConfirmationRequired = false;
        _heldGearDevices = [];
        EndEditing();
        FlushGain();
        Cockpit.Flush();
    }

    /// <summary>Adds a preconfigured input source, for example a simulator driving the same screen.</summary>
    public void AddBackend(IControlBackend backend)
    {
        if (backend.Id == DeviceIdentity.KeyboardBackend || backend.Id == DeviceIdentity.DirectInputBackend ||
            _backends.Exists(existing => existing.Id == backend.Id))
            throw new ArgumentException("The input backend identifier is already in use.", nameof(backend));
        _backends.Add(backend);
    }

    /// <summary>Le moteur a perdu ou retrouvé le focus de la fenêtre.</summary>
    public void SetFocused(bool focused)
    {
        if (focused == _focused) return;
        if (focused)
        {
            _focused = true;
            _feedback.SetFocused(true);
            RefreshSamples();
            Invalidate(releaseHeld: true);
        }
        else
        {
            _focused = false;
            _gates.AllowHeldGearOnClose = false;
            _feedback.SetFocused(false);
            Invalidate(releaseHeld: true);
            PublishNeutral();
        }
    }

    /// <summary>Relâche ou reprend les périphériques (le volant n'est jamais ouvert par deux processus).</summary>
    internal void SetSuspended(bool suspended)
    {
        if (suspended == IsSuspended) return;
        IsSuspended = suspended;
        if (suspended) _feedback.Hardware?.ReleaseOutput();
        RefreshSamples();
        DetectDeviceChanges();
    }

    /// <summary>Appui de touche physique (code propre au moteur, celui de <see cref="ControlsServiceOptions.KeyboardElements"/>).</summary>
    public void NotifyKeyPress(int physicalKeyCode, long timestamp)
    {
        if (!_focused || _editing || _loop is null || physicalKeyCode == 0) return;
        _presses.Add(new(_keyboard.Identity, new(InputKind.Key, physicalKeyCode), timestamp));
    }

    /// <summary>Écrit les réglages en attente (fermeture de la fenêtre).</summary>
    public void Flush()
    {
        FlushGain();
        Cockpit.Flush();
    }

    public void Dispose()
    {
        FlushGain();
        Cockpit.Flush();
        _feedback.Dispose();
        foreach (IControlBackend backend in _backends) backend.Dispose();
    }

    /// <summary>Une image : écritures différées, échantillons, détection de périphériques, commande publiée.</summary>
    public void Update(double delta)
    {
        if (_gainBeforeChange is not null && (_gainSaveRemaining -= delta) <= 0) FlushGain();
        Cockpit.Tick(delta);

        RefreshSamples();
        DetectDeviceChanges();
        if (_loop is { } loop)
        {
            if (_attempt != loop.RequestedAttempt)
            {
                _attempt = loop.RequestedAttempt;
                Invalidate(releaseHeld: true);
            }
            if (_editing || !_focused)
                PublishNeutral();
            else
                PublishDriving();
        }
        _presses.Clear();
    }

    public void BeginEditing()
    {
        if (_editing) return;
        FlushGain();
        Cockpit.Flush();
        _editing = true;
        Invalidate(releaseHeld: true);
        _feedback.SetEditing(true);
        Arbiter?.Set(PauseReason.Editing, true);
        PublishNeutral();
    }

    public void EndEditing()
    {
        if (!_editing) return;
        _editing = false;
        RefreshSamples();
        Invalidate(releaseHeld: true);
        _gates.AllowHeldGearOnClose = false;
        _feedback.SetEditing(false);
        if (_focused) PublishDriving();
        else PublishNeutral();
        _presses.Clear();
        Arbiter?.Set(PauseReason.Editing, false);
    }

    public string? Apply(ControlProfile draft)
    {
        FlushGain();
        Cockpit.Flush();
        var candidate = Library.Clone();
        var saved = draft.Clone();
        saved.Name = saved.Name.Trim();
        if (saved.Bindings.Any(row => IsEscape(row.Primary) || IsEscape(row.Secondary)))
            return "Échap est réservé à la navigation et à l’annulation.";
        if (ProfileValidation.Validate(saved, Devices).FirstOrDefault() is { } issue)
            return issue.Message;
        int existing = candidate.Profiles.FindIndex(profile => profile.Id == saved.Id);
        if (existing < 0) candidate.Profiles.Add(saved);
        else candidate.Profiles[existing] = saved;
        candidate.ActiveProfileId = saved.Id;
        try
        {
            _store.Save(candidate);
        }
        catch (Exception ex) when (IsProfileError(ex))
        {
            return $"Profil non appliqué. {ex.Message}";
        }

        var previous = ActiveProfile;
        Library = candidate;
        ProfileNotice = null;
        InputHudVisible = saved.InputHudEnabled;
        SuspensionHubVisible = saved.SuspensionHubEnabled;
        InputHud = new(0f, 0f, 0f, 0f, 0f, InputHudVisible);
        Cockpit.NotifyChanged();
        _feedback.Configure(saved.Ffb);
        if (previous.Id != saved.Id || previous.Transmission != saved.Transmission ||
            !previous.Bindings.SequenceEqual(saved.Bindings))
        {
            IsGearConfirmationRequired = false;
            _gates.AllowHeldGearOnClose = false;
            _heldGearDevices = [];
        }
        Invalidate(releaseHeld: true);
        if (_editing || !_focused) PublishNeutral();
        else PublishDriving();
        return null;
    }

    public void SetGain(int gain)
    {
        if (_editing || gain == ActiveProfile.Ffb.Gain) return;
        var candidate = Library.Clone();
        _gainBeforeChange ??= candidate.ActiveProfile.Ffb;
        candidate.ActiveProfile.Ffb = candidate.ActiveProfile.Ffb with { Gain = Math.Clamp(gain, OptionBounds.FfbGainMin, OptionBounds.FfbGainMax) };
        Library = candidate;
        _feedback.Configure(ActiveProfile.Ffb);
        _gainSaveRemaining = 0.25;
    }

    public IReadOnlyList<(string Id, string DisplayName, bool UsesMixSettings)> FeedbackProcessors =>
        [.. _feedback.Processors.Entries.Select(e => (e.Id, e.DisplayName, e.UsesMixSettings))];

    /// <summary>Chooses the feedback processing of the active profile and saves it shortly after.</summary>
    public void SetFeedbackProcessor(string id)
    {
        if (_editing || ActiveProfile.Ffb.Processor == id) return;
        var candidate = Library.Clone();
        _gainBeforeChange ??= candidate.ActiveProfile.Ffb;
        candidate.ActiveProfile.Ffb = candidate.ActiveProfile.Ffb with { Processor = id };
        Library = candidate;
        _feedback.Configure(ActiveProfile.Ffb);
        _gainSaveRemaining = 0.25;
    }

    /// <summary>Edits the processing settings of the active profile from the in-game panel and saves them shortly after.
    /// An out-of-range result is ignored.</summary>
    public void SetFeedbackSettings(Func<ForceFeedbackSettings, ForceFeedbackSettings> edit)
    {
        if (_editing) return;
        ForceFeedbackSettings updated = edit(ActiveProfile.Ffb.Settings);
        if (updated == ActiveProfile.Ffb.Settings) return;
        try { updated.Validate(); }
        catch (ArgumentOutOfRangeException) { return; }
        var candidate = Library.Clone();
        _gainBeforeChange ??= candidate.ActiveProfile.Ffb;
        candidate.ActiveProfile.Ffb = candidate.ActiveProfile.Ffb with { Settings = updated };
        Library = candidate;
        _feedback.Configure(ActiveProfile.Ffb);
        _gainSaveRemaining = 0.25;
    }

    /// <summary>Applies a copy of the active profile under another name. Returns an error message or null.</summary>
    public string? DuplicateActiveProfileNamed(string name) => Apply(ActiveProfile.Duplicate(name));

    /// <summary>Flushes, then reloads the vehicle settings from disk, as after a restart.</summary>
    public void ReloadVehicleSettings() => Cockpit.Reload(_userData);

    public string? StartFeedbackTest(ControlProfile draft) => _feedback.StartTest(draft.Ffb);
    public void StopFeedbackTest() => _feedback.StopTest();

    public void ConfirmGearPosition()
    {
        if (!IsGearConfirmationRequired || !_focused) return;
        var resolved = BindingResolver.Resolve(ActiveProfile, Samples);
        ControlAction[] gates = CommandGates.HeldGateActions(ActiveProfile).ToArray();
        var connected = CommandGates.ConnectedGearDevices(resolved, gates);
        if (connected.Count == 0 || _gates.HeldGears(resolved, gates, requireReleased: false).Length > 1) return;
        IsGearConfirmationRequired = false;
        // Confirmation arms a maintained gate even if it is already held while the screen closes.
        _gates.AllowHeldGearOnClose = _editing;
        _gates.ReleaseGateInputs(ActiveProfile, Samples);
        Invalidate(releaseHeld: false);
    }

    private void FlushGain()
    {
        if (_gainBeforeChange is not { } lastFfb) return;
        _gainBeforeChange = null;
        try
        {
            _store.Save(Library);
        }
        catch (Exception ex) when (IsProfileError(ex))
        {
            var previous = Library.Clone();
            previous.ActiveProfile.Ffb = lastFfb;
            Library = previous;
            _feedback.Configure(ActiveProfile.Ffb);
            ProfileNotice = $"Réglage FFB non sauvegardé. {ex.Message}";
        }
    }

    private void RefreshSamples()
    {
        var values = new Dictionary<InputElementId, float>();
        if (_focused && _isKeyDown is { } isKeyDown)
            foreach (InputElement key in _keyboard.Inputs)
                values[key.Id] = isKeyDown(key.Code) ? 1f : 0f;
        List<DeviceSample> samples = [new(_keyboard with { IsAvailable = _focused }, values)];
        if (!IsSuspended && _feedback.Hardware is DirectInputWheelService native)
        {
            samples.AddRange(native.ReadDevices());
            while (native.TryReadPress(out var press)) _presses.Add(press);
        }

        HashSet<(DeviceIdentity, InputElementId)> held = [];
        foreach (IControlBackend backend in IsSuspended ? (IReadOnlyList<IControlBackend>)Array.Empty<IControlBackend>() : _backends)
        {
            foreach (var sample in backend.ReadDevices())
            {
                samples.Add(_focused ? sample : sample with { Device = sample.Device with { IsAvailable = false } });
                if (!_focused || !sample.Device.IsAvailable) continue;
                foreach (InputElement input in sample.Device.Inputs)
                {
                    if (input.Kind == InputKind.Axis || !sample.TryRead(input.Kind, input.Code, out float value) ||
                        value < 0.5f) continue;
                    var entry = (sample.Device.Identity, input.Id);
                    held.Add(entry);
                    if (_available.Contains(entry.Identity) && !_additionalHeld.Contains(entry))
                        _presses.Add(new(entry.Identity, entry.Id, Now));
                }
            }
        }
        _additionalHeld = held;
        Samples = samples;
        Devices = samples.Select(sample => sample.Device).ToArray();
    }

    private void DetectDeviceChanges()
    {
        HashSet<DeviceIdentity> current = Samples.Where(sample => sample.Device.IsAvailable)
            .Select(sample => sample.Device.Identity).ToHashSet();
        if (current.SetEquals(_available)) return;
        if (_focused && ActiveProfile.Transmission == TransmissionKind.HPattern &&
            _heldGearDevices.Any(device => !current.Contains(device)))
        {
            IsGearConfirmationRequired = true;
            _gates.AllowHeldGearOnClose = false;
        }
        // A first sample from a new acquisition is a level, not a new press.
        BlockHeld(current.Except(_available).ToHashSet());
        _available = current;
        Invalidate(releaseHeld: false);
    }

    private void Invalidate(bool releaseHeld)
    {
        _generation++;
        if (_loop is not null && _feedback.Hardware is DirectInputWheelService native)
            native.SetFastAxes(FastAxisMap.Compile(ActiveProfile, Devices, _generation), _fastAxes);
        _ignorePressesBefore = Now;
        _presses.Clear();
        if (releaseHeld) BlockHeld();
    }

    private void BlockHeld(HashSet<DeviceIdentity>? filter = null) => _gates.BlockHeld(Samples, ActiveProfile, filter);

    private bool IsEscape(DigitalBinding? binding) => binding is { Kind: InputKind.Key } && binding.Code == _escapeKeyCode;

    private static bool IsProfileError(Exception ex) =>
        ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException;
}
