using System.Diagnostics;
using Godot;
using RacingGame.Client.Gameplay;
using RacingGame.Controls;
using RacingGame.Controls.DirectInput;
using RacingGame.Physics.Contracts;
using RacingGame.ForceFeedback;
using RacingGame.Session;
using RacingGame.Session.Driving;
using CompositionMode = RacingGame.Controls.TransmissionMode;

namespace RacingGame.Client.Controls;

/// <summary>Keeps the profile, input sources and actuator owner alive across Godot scenes.</summary>
public partial class ControlsHost : Node
{
    private static readonly InputElement[] Keys = Enum.GetValues<Key>()
        .Where(key => key is not (Key.None or Key.Special or Key.Unknown))
        .Distinct().Select(key => new InputElement(InputKind.Key, (int)key, OS.GetKeycodeString(key), 0, 1))
        .ToArray();
    private static readonly ControlDevice Keyboard = new(ControlDefaults.KeyboardDevice, Keys, []);

    private readonly List<DevicePress> _presses = [];
    private readonly CommandGates _gates = new();
    private readonly DrivingCommandMapper _mapper;
    private readonly List<IControlBackend> _backends = [];
    private HashSet<(DeviceIdentity Device, InputElementId Input)> _additionalHeld = [];
    private HashSet<DeviceIdentity> _available = [];
    private IReadOnlyCollection<DeviceIdentity> _heldGearDevices = [];
    private bool _focused;
    private bool _editing;
    private long _generation;
    private long _attempt = -1;
    private long _ignorePressesBefore;
    private ProfileFfb? _gainBeforeChange;
    private double _gainSaveRemaining;
    private ProfileStore _store = null!;
    public SimulationRate SimulationRate { get; private set; }
    public ForceFeedbackRate ForceFeedbackRate { get; private set; }
    private ConfiguredDriver? _driver;
    private RealtimePhysicsLoop? _loop;
    private ForceFeedbackRuntime _feedback = null!;
    private Action? _reset;
    private Action? _camera;
    private Action? _freeCamera;
    private Action? _telemetry;
    private Action? _ffbSettings;
    private Func<int?>? _engagedGear;

    public ControlsHost() => _mapper = new(_gates);

    public static ControlsHost Get(Node context) => context.GetNode<ControlsHost>("/root/ControlsHost");
    /// <summary>Per-vehicle cockpit, seat, FOV and mirror settings.</summary>
    public VehicleSettingsSession Cockpit { get; private set; } = null!;
    public ProfileLibrary Library { get; private set; } = null!;
    public ControlProfile ActiveProfile => Library.ActiveProfile;
    public IReadOnlyList<DeviceSample> Samples { get; private set; } = [];
    public IReadOnlyList<ControlDevice> Devices { get; private set; } = [];
    public string FeedbackStatus => _feedback.Status;
    public string? InputStatus => _feedback.DirectInput?.InputIssue;
    public bool IsFeedbackTestRunning => _feedback.IsTestRunning;
    public bool IsFocused => _focused;
    public bool InputHudVisible { get; private set; }
    /// <summary>Suspension hub drawing; hidden by default, toggled by its control action and remembered in the profile.</summary>
    public bool SuspensionHubVisible { get; private set; }
    /// <summary>Held look command: 0 none, 1 left, 2 right, 3 behind (see <c>ChaseCamera.LookDirection</c>).</summary>
    public int LookDirection { get; private set; }
    public event Action<float, float, float, float, float, bool>? InputHudUpdated;
    /// <summary>Raised with +1 or -1 when the driver asks for another page of the dashboard screen.</summary>
    public event Action<int>? DashboardPageRequested;
    public bool IsGearConfirmationRequired { get; private set; }
    public int? EngagedGear => _engagedGear?.Invoke();
    public int? RequestedGear => _driver?.Transmission.RequestedGear;
    internal RealtimeLoopMetrics? LoopMetrics => _loop is { IsRunning: true } loop ? loop.Metrics : null;
    public string? ProfileNotice { get; private set; }
    internal ForceFeedbackRuntime Feedback => _feedback;
    internal Error SetSimulationRate(int frequencyHz)
    {
        SimulationRate rate = new(frequencyHz);
        Error result = SimulationConfiguration.Save(rate);
        if (result == Error.Ok) SimulationRate = rate;
        return result;
    }
    internal Error SetForceFeedbackRate(int frequencyHz)
    {
        ForceFeedbackRate rate = new(frequencyHz);
        Error result = SimulationConfiguration.Save(rate);
        if (result == Error.Ok) ForceFeedbackRate = rate;
        return result;
    }
    internal bool IsEditing => _editing;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _store = new(ProjectSettings.GlobalizePath("user://controls"));
        var loaded = _store.Load();
        ProfileNotice = loaded.Warning;
        if (loaded.Library is { } library)
            Library = library;
        else
        {
            ControlProfile profile = ControlDefaults.Keyboard("Clavier", DefaultKeyboardKeys.Keys);
            Library = new ProfileLibrary { ActiveProfileId = profile.Id, Profiles = [profile] };
            if (loaded.Warning is null)
            {
                try { _store.Save(Library); }
                catch (Exception ex) when (IsProfileError(ex)) { ProfileNotice = $"Profil par défaut non sauvegardé. {ex.Message}"; }
            }
        }

        Cockpit = new(message => ProfileNotice = message);
        ProfileNotice ??= Cockpit.Load(ProjectSettings.GlobalizePath("user://"));

        Window window = GetWindow();
        bool headless = DisplayServer.GetName() == "headless";
        _focused = headless || window.HasFocus();
        nint handle = headless ? 0 : (nint)DisplayServer.WindowGetNativeHandle(
            DisplayServer.HandleType.WindowHandle, window.GetWindowId());
        SimulationRate = SimulationConfiguration.Load();
        ForceFeedbackRate = SimulationConfiguration.LoadForceFeedbackRate();
        _feedback = new(ActiveProfile.Ffb, handle, !headless && OperatingSystem.IsWindows(), _focused, SimulationRate, ForceFeedbackRate);
        if (headless && OS.GetCmdlineUserArgs().Contains("--controls-simulator", StringComparer.Ordinal))
        {
            ControlsSimulation simulation = new() { Name = "ControlsSimulation" };
            AddBackend(simulation.Backend);
            AddChild(simulation);
        }
        window.FocusEntered += OnFocusEntered;
        window.FocusExited += OnFocusExited;
        RefreshSamples();
    }

    internal void Attach(RealtimePhysicsLoop loop, ConfiguredDriver? driver, Action reset, Action camera,
        Action telemetry, Action ffbSettings, Func<int?> engagedGear, Action? freeCamera = null, bool forceFeedback = true)
    {
        _freeCamera = freeCamera;
        _loop = loop;
        _driver = driver;
        _reset = reset;
        _camera = camera;
        _telemetry = telemetry;
        _ffbSettings = ffbSettings;
        _engagedGear = engagedGear;
        InputHudVisible = ActiveProfile.InputHudEnabled;
        SuspensionHubVisible = ActiveProfile.SuspensionHubEnabled;
        _attempt = loop.RequestedAttempt;
        IsGearConfirmationRequired = false;
        _heldGearDevices = [];
        Invalidate(releaseHeld: true);
        _feedback.Attach(forceFeedback ? loop : null);
    }

    internal void Detach(RealtimePhysicsLoop loop)
    {
        if (_loop != loop) return;
        _feedback.Attach(null);
        _loop = null;
        _driver = null;
        _reset = _camera = _freeCamera = _telemetry = _ffbSettings = null;
        _engagedGear = null;
        IsGearConfirmationRequired = false;
        _heldGearDevices = [];
        EndEditing();
        FlushGain();
        Cockpit.Flush();
    }

    /// <summary>Adds a preconfigured input source, for example a simulator driving the same Godot screen.</summary>
    internal void AddBackend(IControlBackend backend)
    {
        if (backend.Id == DeviceIdentity.KeyboardBackend || backend.Id == DeviceIdentity.DirectInputBackend ||
            _backends.Exists(existing => existing.Id == backend.Id))
            throw new ArgumentException("The input backend identifier is already in use.", nameof(backend));
        _backends.Add(backend);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) Cockpit?.Flush();
    }

    public override void _ExitTree()
    {
        if (_feedback is null) return;
        GetWindow().FocusEntered -= OnFocusEntered;
        GetWindow().FocusExited -= OnFocusExited;
        FlushGain();
        Cockpit.Flush();
        _feedback.Dispose();
        foreach (IControlBackend backend in _backends) backend.Dispose();
    }

    public override void _Input(InputEvent @event)
    {
        if (!_focused || _editing || _loop is null ||
            @event is not InputEventKey { Pressed: true, Echo: false } key || key.PhysicalKeycode == Key.None)
            return;
        _presses.Add(new(Keyboard.Identity, new(InputKind.Key, (int)key.PhysicalKeycode), Stopwatch.GetTimestamp()));
    }

    public override void _Process(double delta)
    {
        if (_feedback is null) return;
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
        _loop?.SetPaused(true);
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
        _loop?.SetPaused(false);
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
        InputHudUpdated?.Invoke(0f, 0f, 0f, 0f, 0f, InputHudVisible);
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

    internal void SetGain(int gain)
    {
        if (_editing || gain == ActiveProfile.Ffb.Gain) return;
        var candidate = Library.Clone();
        _gainBeforeChange ??= candidate.ActiveProfile.Ffb;
        candidate.ActiveProfile.Ffb = candidate.ActiveProfile.Ffb with { Gain = Math.Clamp(gain, 0, 100) };
        Library = candidate;
        _feedback.Configure(ActiveProfile.Ffb);
        _gainSaveRemaining = 0.25;
    }

    /// <summary>Edits the processing settings of the active profile from the in-game panel and saves them shortly after.
    /// An out-of-range result is ignored.</summary>
    internal void SetFeedbackSettings(Func<ForceFeedbackSettings, ForceFeedbackSettings> edit)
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

    /// <summary>Applies a copy of the active profile under another name, for GDScript checks. Returns an error message or null.</summary>
    public string? DuplicateActiveProfileNamed(string name) => Apply(ActiveProfile.Duplicate(name));

    /// <summary>Flushes, then reloads the vehicle settings from disk, as after a restart.</summary>
    public void ReloadVehicleSettings() => Cockpit.Reload(ProjectSettings.GlobalizePath("user://"));

    /// <summary>Selection sent to the solver, for GDScript checks: -1 (or NaN for the bias) means the vehicle's default.</summary>
    public Godot.Collections.Dictionary DescribeCockpit()
    {
        CockpitSelection selection = Cockpit.Selection;
        return new()
        {
            ["abs"] = selection.AbsLevel ?? -1, ["tc"] = selection.TcLevel ?? -1,
            ["bias"] = selection.BrakeBiasOffsetPercent ?? float.NaN, ["map"] = selection.EngineMap ?? -1,
            ["throttle"] = selection.ThrottleLevel ?? -1
        };
    }

    /// <summary>Applies a cockpit action by its <see cref="ControlActionKind"/> name, for GDScript checks.</summary>
    public string AdjustCockpitNamed(string action) => Cockpit.AdjustCockpit(Enum.Parse<ControlActionKind>(action)) ?? "";

    /// <summary>Applies a seat action by its <see cref="ControlActionKind"/> name, for GDScript checks.</summary>
    public void AdjustSeatNamed(string action) => Cockpit.AdjustSeat(Enum.Parse<ControlActionKind>(action));

    /// <summary>Sets a mirror's turn, for GDScript checks (0 left, 1 right, 2 centre).</summary>
    public void SetMirrorNamed(int mirror, float yawDegrees, float pitchDegrees) =>
        Cockpit.SetMirror((MirrorId)Math.Clamp(mirror, 0, 2), yawDegrees, pitchDegrees);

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
        if (_focused)
            foreach (InputElement key in Keys)
                values[key.Id] = Input.IsPhysicalKeyPressed((Key)key.Code) ? 1f : 0f;
        List<DeviceSample> samples = [new(Keyboard with { IsAvailable = _focused }, values)];
        if (_feedback.DirectInput is { } native)
        {
            samples.AddRange(native.ReadDevices());
            while (native.TryReadPress(out var press)) _presses.Add(press);
        }

        HashSet<(DeviceIdentity, InputElementId)> held = [];
        foreach (var backend in _backends)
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
                        _presses.Add(new(entry.Identity, entry.Id, Stopwatch.GetTimestamp()));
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
        if (_focused && ActiveProfile.Transmission == CompositionMode.HPattern &&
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
        _ignorePressesBefore = Stopwatch.GetTimestamp();
        _presses.Clear();
        if (releaseHeld) BlockHeld();
    }

    private void BlockHeld(HashSet<DeviceIdentity>? filter = null) => _gates.BlockHeld(Samples, ActiveProfile, filter);

    private void OnFocusEntered()
    {
        _focused = true;
        _feedback.SetFocused(true);
        RefreshSamples();
        Invalidate(releaseHeld: true);
    }

    private void OnFocusExited()
    {
        _focused = false;
        _gates.AllowHeldGearOnClose = false;
        _feedback.SetFocused(false);
        Invalidate(releaseHeld: true);
        PublishNeutral();
    }

    private static bool IsEscape(DigitalBinding? binding) => binding is { Kind: InputKind.Key } && binding.Code == (int)Key.Escape;

    private static bool IsProfileError(Exception ex) =>
        ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException;
}
