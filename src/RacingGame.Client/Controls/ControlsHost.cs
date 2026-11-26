using System.Diagnostics;
using Godot;
using RacingGame.Client.Gameplay;
using RacingGame.Controls;
using RacingGame.Physics.Contracts;
using RacingGame.ForceFeedback;
using RacingGame.Session;
using RacingGame.Session.Driving;
using CompositionMode = RacingGame.Controls.TransmissionMode;
using SessionMode = RacingGame.Session.Driving.TransmissionMode;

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
    private readonly HashSet<(DeviceIdentity Device, InputElementId Input)> _mustRelease = [];
    private readonly List<IControlBackend> _backends = [];
    private HashSet<(DeviceIdentity Device, InputElementId Input)> _additionalHeld = [];
    private HashSet<DeviceIdentity> _available = [];
    private HashSet<DeviceIdentity> _heldGearDevices = [];
    private bool _focused;
    private bool _editing;
    private bool _allowHeldGearOnClose;
    private long _generation;
    private long _attempt = -1;
    private long _ignorePressesBefore;
    private ProfileFfb? _gainBeforeChange;
    private double _gainSaveRemaining;
    private bool _cameraDirty;
    private double _cameraSaveRemaining;
    private ProfileStore _store = null!;
    private VehicleSettingsStore _vehicleStore = null!;
    private VehicleSettingsLibrary _vehicleSettings = new();
    private string _vehicleId = "";
    public SimulationRate SimulationRate { get; private set; }
    private ConfiguredDriver? _driver;
    private RealtimePhysicsLoop? _loop;
    private ForceFeedbackRuntime _feedback = null!;
    private Action? _reset;
    private bool _pitLimiter;
    // Wiper stalk: kept across a reset (the driver leaves the wipers on); only the blades go back to rest.
    private RacingGame.Physics.Presentation.WiperMode _wiperMode;
    private Action? _camera;
    private Action? _freeCamera;
    private Action? _telemetry;
    private Action? _ffbSettings;
    private Func<int?>? _engagedGear;

    public static ControlsHost Get(Node context) => context.GetNode<ControlsHost>("/root/ControlsHost");
    public ProfileLibrary Library { get; private set; } = null!;
    public ControlProfile ActiveProfile => Library.ActiveProfile;
    public IReadOnlyList<DeviceSample> Samples { get; private set; } = [];
    public IReadOnlyList<ControlDevice> Devices { get; private set; } = [];
    public string FeedbackStatus => _feedback.Status;
    public string? InputStatus => _feedback.DirectInput?.InputIssue;
    public bool IsFeedbackTestRunning => _feedback.IsTestRunning;
    public bool IsFocused => _focused;
    public bool InputHudVisible { get; private set; }
    /// <summary>Held look command: 0 none, 1 left, 2 right, 3 behind (see <c>ChaseCamera.LookDirection</c>).</summary>
    public int LookDirection { get; private set; }
    /// <summary>Package id of the loaded vehicle. Its user settings (FOV, seat) are stored under it.</summary>
    public string VehicleId
    {
        get => _vehicleId;
        set
        {
            if (value == _vehicleId) return;
            FlushCamera();
            _vehicleId = value ?? "";
        }
    }
    /// <summary>User settings of the current vehicle: stored values, or defaults when none is loaded.</summary>
    public VehicleUserSettings CurrentVehicleSettings => _vehicleSettings.Get(_vehicleId);
    /// <summary>Raised when the active profile's interior FOV or the current seat offset changed.</summary>
    public event Action? CameraSettingsChanged;
    /// <summary>Short message describing an in-game camera adjustment.</summary>
    public event Action<string>? CameraFeedback;
    public event Action<float, float, float, float, float, bool>? InputHudUpdated;
    /// <summary>Raised when an ABS, TC, brake bias or engine map action changed a stored cockpit setting.</summary>
    public event Action<string>? CockpitChanged;
    /// <summary>Raised with +1 or -1 when the driver asks for another page of the dashboard screen.</summary>
    public event Action<int>? DashboardPageRequested;
    private CockpitSpecs? _cockpit;
    private float _defaultFrontBrakePercent;

    /// <summary>
    /// Adjustable settings of the loaded vehicle, and its default front brake share in percent. Without a
    /// <c>cockpit</c> section, the actions report that the setting is fixed.
    /// </summary>
    public void ConfigureCockpit(CockpitSpecs? specs, float defaultFrontBrakePercent)
    {
        _cockpit = specs;
        _defaultFrontBrakePercent = defaultFrontBrakePercent;
    }

    /// <summary>Selection sent to the solver: stored choices bounded by the vehicle's own limits.</summary>
    public CockpitSelection CurrentCockpitSelection
    {
        get
        {
            VehicleUserSettings stored = CurrentVehicleSettings;
            CockpitSelection selection = default;
            if (_cockpit?.Abs is { } abs && stored.AbsLevel is { } absLevel) selection.AbsLevel = abs.Clamp(absLevel);
            if (_cockpit?.TractionControl is { } tc && stored.TcLevel is { } tcLevel) selection.TcLevel = tc.Clamp(tcLevel);
            if (_cockpit?.BrakeBias is { } bias && stored.BrakeBiasOffsetPercent is { } offset)
                selection.BrakeBiasOffsetPercent = bias.Clamp(offset);
            if (_cockpit?.ThrottleShape is { } shape && stored.ThrottleLevel is { } throttleLevel)
                selection.ThrottleLevel = shape.Clamp(throttleLevel);
            if (_cockpit?.EngineMaps is { Length: > 0 } maps && stored.EngineMap is { } map)
                selection.EngineMap = Math.Clamp(map, 0, maps.Length - 1);
            return selection;
        }
    }
    public bool IsGearConfirmationRequired { get; private set; }
    public int? EngagedGear => _engagedGear?.Invoke();
    public int? RequestedGear => _driver?.Transmission.RequestedGear;
    internal RealtimeLoopMetrics? LoopMetrics => _loop?.Metrics;
    public string? GearDiagnostic => _driver?.Transmission.Refusal switch
    {
        ShiftRefusal.UnavailableGear => "Rapport indisponible sur ce véhicule.",
        ShiftRefusal.ShiftCooldown => "Boîte encore en cours de changement.",
        ShiftRefusal.ReverseSpeed => "Ralentissez avant de demander la marche arrière.",
        ShiftRefusal.ReverseThrottle => "Relâchez l’accélérateur avant de demander la marche arrière.",
        ShiftRefusal.ConflictingGates => "Plusieurs crans détectés. Point mort engagé.",
        ShiftRefusal.AwaitingConfirmation => "Confirmez la position de la boîte en H dans Options → Commandes.",
        ShiftRefusal.InputOverflow => "Trop de demandes de rapport. Réessayez.",
        ShiftRefusal.Overrev => "Ce rapport imposerait un surrégime.",
        ShiftRefusal.ClutchOrRevMatch => "Débrayez ou accordez le régime avant d’engager ce rapport.",
        _ => null
    };
    public string? ProfileNotice { get; private set; }
    internal ForceFeedbackRuntime Feedback => _feedback;
    internal Error SetSimulationRate(int frequencyHz)
    {
        SimulationRate rate = new(frequencyHz);
        Error result = SimulationConfiguration.Save(rate);
        if (result == Error.Ok) SimulationRate = rate;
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

        LoadVehicleSettings();

        Window window = GetWindow();
        bool headless = DisplayServer.GetName() == "headless";
        _focused = headless || window.HasFocus();
        nint handle = headless ? 0 : (nint)DisplayServer.WindowGetNativeHandle(
            DisplayServer.HandleType.WindowHandle, window.GetWindowId());
        SimulationRate = SimulationConfiguration.Load();
        _feedback = new(ActiveProfile.Ffb, handle, !headless && OperatingSystem.IsWindows(), _focused, SimulationRate);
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
        _attempt = loop.RequestedAttempt;
        IsGearConfirmationRequired = false;
        _heldGearDevices.Clear();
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
        _heldGearDevices.Clear();
        EndEditing();
        FlushGain();
        FlushCamera();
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
        if (what == NotificationWMCloseRequest) FlushCamera();
    }

    public override void _ExitTree()
    {
        if (_feedback is null) return;
        GetWindow().FocusEntered -= OnFocusEntered;
        GetWindow().FocusExited -= OnFocusExited;
        FlushGain();
        FlushCamera();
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
        if (_cameraDirty && (_cameraSaveRemaining -= delta) <= 0) FlushCamera();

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
        FlushCamera();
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
        _allowHeldGearOnClose = false;
        _feedback.SetEditing(false);
        if (_focused) PublishDriving();
        else PublishNeutral();
        _presses.Clear();
        _loop?.SetPaused(false);
    }

    public string? Apply(ControlProfile draft)
    {
        FlushGain();
        FlushCamera();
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
        InputHudUpdated?.Invoke(0f, 0f, 0f, 0f, 0f, InputHudVisible);
        CameraSettingsChanged?.Invoke();
        _feedback.Configure(saved.Ffb);
        if (previous.Id != saved.Id || previous.Transmission != saved.Transmission ||
            !previous.Bindings.SequenceEqual(saved.Bindings))
        {
            IsGearConfirmationRequired = false;
            _allowHeldGearOnClose = false;
            _heldGearDevices.Clear();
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

    private void LoadVehicleSettings()
    {
        _vehicleStore = new(ProjectSettings.GlobalizePath("user://"));
        var loaded = _vehicleStore.Load();
        if (loaded.Warning is not null) ProfileNotice ??= loaded.Warning;
        if (loaded.Library is { } library)
        {
            _vehicleSettings = library;
            return;
        }
        _vehicleSettings = new();
    }

    /// <summary>Applies a copy of the active profile under another name, for GDScript checks. Returns an error message or null.</summary>
    public string? DuplicateActiveProfileNamed(string name) => Apply(ActiveProfile.Duplicate(name));

    /// <summary>Flushes, then reloads the vehicle settings from disk, as after a restart.</summary>
    public void ReloadVehicleSettings()
    {
        FlushCamera();
        LoadVehicleSettings();
        CameraSettingsChanged?.Invoke();
    }

    /// <summary>Applies one cockpit step (ABS, TC, brake bias, engine map). Returns the announced message.</summary>
    internal string? AdjustCockpit(ControlActionKind kind)
    {
        if (_vehicleId.Length == 0) return null;
        VehicleUserSettings current = CurrentVehicleSettings;
        VehicleUserSettings updated = current;
        string message;
        switch (kind)
        {
            case ControlActionKind.AbsIncrease or ControlActionKind.AbsDecrease:
                if (_cockpit?.Abs is not { } abs) return Announce("ABS non réglable sur ce véhicule");
                int absLevel = abs.Clamp((current.AbsLevel ?? abs.DefaultLevel) + (kind == ControlActionKind.AbsIncrease ? 1 : -1));
                updated = current with { AbsLevel = absLevel == abs.DefaultLevel ? null : absLevel };
                message = absLevel == 0 ? "ABS coupé" : $"ABS {absLevel}";
                break;
            case ControlActionKind.TcIncrease or ControlActionKind.TcDecrease:
                if (_cockpit?.TractionControl is not { } tc) return Announce("Antipatinage non réglable sur ce véhicule");
                int tcLevel = tc.Clamp((current.TcLevel ?? tc.DefaultLevel) + (kind == ControlActionKind.TcIncrease ? 1 : -1));
                updated = current with { TcLevel = tcLevel == tc.DefaultLevel ? null : tcLevel };
                message = tcLevel == 0 ? "Antipatinage coupé" : $"Antipatinage {tcLevel}";
                break;
            case ControlActionKind.BrakeBiasForward or ControlActionKind.BrakeBiasRearward:
                if (_cockpit?.BrakeBias is not { } bias) return Announce("Répartition de freinage non réglable sur ce véhicule");
                float step = bias.StepPercent;
                float offset = (current.BrakeBiasOffsetPercent ?? 0f) + (kind == ControlActionKind.BrakeBiasForward ? step : -step);
                // Rounding to the step keeps repeated presses from drifting.
                offset = bias.Clamp(MathF.Round(offset / step) * step);
                updated = current with { BrakeBiasOffsetPercent = MathF.Abs(offset) < 1e-4f ? null : offset };
                message = $"Répartition {_defaultFrontBrakePercent + offset:0.0} % AV";
                break;
            case ControlActionKind.ThrottleShapeIncrease or ControlActionKind.ThrottleShapeDecrease:
                if (_cockpit?.ThrottleShape is not { } shape) return Announce("Cartographie de pédale non réglable sur ce véhicule");
                int throttleLevel = shape.Clamp((current.ThrottleLevel ?? shape.DefaultLevel) + (kind == ControlActionKind.ThrottleShapeIncrease ? 1 : -1));
                updated = current with { ThrottleLevel = throttleLevel == shape.DefaultLevel ? null : throttleLevel };
                message = $"Pédale THR {throttleLevel}";
                break;
            default:
                if (_cockpit?.EngineMaps is not { Length: > 1 } maps) return Announce("Cartographie moteur non réglable sur ce véhicule");
                int index = Math.Clamp(current.EngineMap ?? _cockpit.DefaultEngineMap, 0, maps.Length - 1);
                index = (index + (kind == ControlActionKind.EngineMapNext ? 1 : maps.Length - 1)) % maps.Length;
                updated = current with { EngineMap = index == _cockpit.DefaultEngineMap ? null : index };
                message = maps[index].Name.Length > 0 ? $"Cartographie {index + 1} · {maps[index].Name}" : $"Cartographie {index + 1}";
                break;
        }
        _vehicleSettings.Set(_vehicleId, updated.Normalized());
        MarkCameraDirty();
        CockpitChanged?.Invoke(message);
        return Announce(message);

        string Announce(string text)
        {
            CameraFeedback?.Invoke(text);
            return text;
        }
    }

    /// <summary>Selection sent to the solver, for GDScript checks: -1 (or NaN for the bias) means the vehicle's default.</summary>
    public Godot.Collections.Dictionary DescribeCockpit()
    {
        CockpitSelection selection = CurrentCockpitSelection;
        return new()
        {
            ["abs"] = selection.AbsLevel ?? -1, ["tc"] = selection.TcLevel ?? -1,
            ["bias"] = selection.BrakeBiasOffsetPercent ?? float.NaN, ["map"] = selection.EngineMap ?? -1,
            ["throttle"] = selection.ThrottleLevel ?? -1
        };
    }

    /// <summary>Applies a cockpit action by its <see cref="ControlActionKind"/> name, for GDScript checks.</summary>
    public string AdjustCockpitNamed(string action) => AdjustCockpit(Enum.Parse<ControlActionKind>(action)) ?? "";

    internal void AdjustFov(float deltaDegrees) => SetInteriorFov(CurrentVehicleSettings.InteriorFovDegrees + deltaDegrees);

    internal void SetInteriorFov(float degrees)
    {
        if (_vehicleId.Length == 0) return;
        var settings = (CurrentVehicleSettings with { InteriorFovDegrees = degrees }).Normalized();
        CommitCameraChange(settings, $"FOV {settings.InteriorFovDegrees:0}°");
    }

    internal void ResetFov()
    {
        if (_vehicleId.Length == 0) return;
        CommitCameraChange(CurrentVehicleSettings with { InteriorFovDegrees = VehicleUserSettings.DefaultInteriorFovDegrees },
            $"FOV {VehicleUserSettings.DefaultInteriorFovDegrees:0}°");
    }

    internal void SetViewMotion(float percent)
    {
        if (_vehicleId.Length == 0) return;
        var settings = (CurrentVehicleSettings with { ViewMotionPercent = percent }).Normalized();
        CommitCameraChange(settings, $"Mouvements de vue {settings.ViewMotionPercent:0} %");
    }

    /// <summary>True when the loaded vehicle has a central mirror drawn as a reflection, the only central mirror the user can aim.</summary>
    public bool CenterMirrorAdjustable { get; set; }

    private static string MirrorLabel(MirrorId mirror) => mirror switch
    {
        MirrorId.Left => "gauche", MirrorId.Right => "droit", _ => "central"
    };

    /// <summary>Sets the turn of a mirror from its default aim (degrees of glass, bounded by <see cref="MirrorAdjustment.MaxDegrees"/>). The mode is unchanged.</summary>
    internal void SetMirror(MirrorId mirror, float yawDegrees, float pitchDegrees)
    {
        if (_vehicleId.Length == 0) return;
        MirrorAdjustment adjustment = new MirrorAdjustment(yawDegrees, pitchDegrees).Clamped();
        VehicleUserSettings current = CurrentVehicleSettings;
        CommitCameraChange(mirror switch
        {
            MirrorId.Left => current with { MirrorLeft = adjustment },
            MirrorId.Right => current with { MirrorRight = adjustment },
            _ => current with { MirrorCenter = adjustment }
        }, $"Rétroviseur {MirrorLabel(mirror)}  {adjustment.YawDegrees:+0.0;-0.0;0.0}° / {adjustment.PitchDegrees:+0.0;-0.0;0.0}°");
    }

    /// <summary>Switches a mirror between its default aim (false) and the user's turn (true); the stored turn is kept either way.</summary>
    internal void SetMirrorCustom(MirrorId mirror, bool custom)
    {
        if (_vehicleId.Length == 0) return;
        VehicleUserSettings current = CurrentVehicleSettings;
        CommitCameraChange(mirror switch
        {
            MirrorId.Left => current with { MirrorLeftCustom = custom },
            MirrorId.Right => current with { MirrorRightCustom = custom },
            _ => current with { MirrorCenterCustom = custom }
        }, $"Rétroviseur {MirrorLabel(mirror)}  {(custom ? "réglé" : "par défaut")}");
    }

    /// <summary>The three mirrors back to their default aim, with their turns at zero.</summary>
    internal void ResetMirrors() => CommitCameraChange(CurrentVehicleSettings with
    {
        MirrorLeft = default, MirrorRight = default, MirrorCenter = default,
        MirrorLeftCustom = false, MirrorRightCustom = false, MirrorCenterCustom = false
    }, "Rétroviseurs réinitialisés");

    /// <summary>Public entry of <see cref="SetMirror"/>, for GDScript checks (0 left, 1 right, 2 centre).</summary>
    public void SetMirrorNamed(int mirror, float yawDegrees, float pitchDegrees) =>
        SetMirror((MirrorId)Math.Clamp(mirror, 0, 2), yawDegrees, pitchDegrees);

    internal void AdjustSeat(ControlActionKind kind)
    {
        if (_vehicleId.Length == 0) return;
        VehicleUserSettings current = CurrentVehicleSettings;
        SeatAdjustment seat = current.Seat;
        string message;
        switch (kind)
        {
            case ControlActionKind.SeatForward or ControlActionKind.SeatBackward:
                seat = seat with { ForwardMeters = seat.ForwardMeters
                    + (kind == ControlActionKind.SeatForward ? 1 : -1) * SeatAdjustment.ForwardStepMeters };
                seat = seat.Clamped();
                message = $"Siège  {seat.ForwardMeters * 100f:+0.0;-0.0;0.0} cm";
                break;
            case ControlActionKind.SeatUp or ControlActionKind.SeatDown:
                seat = seat with { UpMeters = seat.UpMeters
                    + (kind == ControlActionKind.SeatUp ? 1 : -1) * SeatAdjustment.UpStepMeters };
                seat = seat.Clamped();
                message = $"Hauteur  {seat.UpMeters * 100f:+0.0;-0.0;0.0} cm";
                break;
            case ControlActionKind.SeatPitchUp or ControlActionKind.SeatPitchDown:
                seat = seat with { PitchDegrees = seat.PitchDegrees
                    + (kind == ControlActionKind.SeatPitchUp ? 1 : -1) * SeatAdjustment.PitchStepDegrees };
                seat = seat.Clamped();
                message = $"Regard  {seat.PitchDegrees:+0.0;-0.0;0.0}°";
                break;
            default:
                seat = default;
                message = "Siège réinitialisé";
                break;
        }
        // Rounding keeps repeated half-centimetre steps from drifting away from zero.
        seat = new(MathF.Round(seat.ForwardMeters, 4), MathF.Round(seat.UpMeters, 4), MathF.Round(seat.PitchDegrees, 3));
        CommitCameraChange(current with { Seat = seat }, message);
    }

    /// <summary>Applies a seat action by its <see cref="ControlActionKind"/> name, for GDScript checks.</summary>
    public void AdjustSeatNamed(string action) => AdjustSeat(Enum.Parse<ControlActionKind>(action));

    /// <summary>Resets the current vehicle's seat offset, used by the options screen.</summary>
    internal void ResetSeat() => AdjustSeat(ControlActionKind.SeatReset);

    private void CommitCameraChange(VehicleUserSettings settings, string message)
    {
        _vehicleSettings.Set(_vehicleId, settings);
        MarkCameraDirty();
        CameraSettingsChanged?.Invoke();
        CameraFeedback?.Invoke(message);
    }

    private void MarkCameraDirty()
    {
        _cameraDirty = true;
        _cameraSaveRemaining = 0.5;
    }

    private void FlushCamera()
    {
        if (!_cameraDirty) return;
        _cameraDirty = false;
        try
        {
            _vehicleStore.Save(_vehicleSettings);
        }
        catch (Exception ex) when (IsProfileError(ex))
        {
            ProfileNotice = $"Réglage du véhicule non sauvegardé. {ex.Message}";
        }
    }

    public string? StartFeedbackTest(ControlProfile draft) => _feedback.StartTest(draft.Ffb);
    public void StopFeedbackTest() => _feedback.StopTest();

    public string GetFeedbackStatus(ControlProfile draft)
    {
        var ffb = draft.Ffb;
        if (_feedback.DisplaysTestStatus(ffb)) return FeedbackStatus;
        if (!_focused) return "Placez la fenêtre du jeu au premier plan.";
        if (ffb.Mode == FfbMode.Disabled) return "FFB désactivé.";
        if (ffb.Mode == FfbMode.Simulated) return "Sortie simulée. Prête pour un essai.";
        if (!_feedback.HasDirectInput) return "DirectInput indisponible dans ce mode.";
        if (ffb.Device is null) return "Sélectionnez une sortie FFB.";
        var match = DeviceMatcher.Resolve(ffb.Device, Devices);
        if (match.Status == DeviceMatchStatus.NeedsConfirmation) return "Confirmez l’identité de la sortie FFB.";
        if (match.Device is not { IsAvailable: true } device) return "Sortie FFB indisponible.";
        if (ffb.ActuatorCode is { } code ? !device.Actuators.Any(actuator => actuator.Code == code) : device.Actuators.Count != 1)
            return "Sélectionnez un actionneur de force constante.";
        return "Sortie détectée. Lancez un essai pour vérifier l’acquisition exclusive.";
    }

    public void ConfirmGearPosition()
    {
        if (!IsGearConfirmationRequired || !_focused) return;
        var resolved = BindingResolver.Resolve(ActiveProfile, Samples);
        ControlAction[] gates = HeldGateActions(ActiveProfile).ToArray();
        var connected = ConnectedGearDevices(resolved, gates);
        if (connected.Count == 0 || HeldGears(resolved, gates, requireReleased: false).Length > 1) return;
        IsGearConfirmationRequired = false;
        // Confirmation arms a maintained gate even if it is already held while the screen closes.
        _allowHeldGearOnClose = _editing;
        _mustRelease.RemoveWhere(key => IsGateInput(ActiveProfile, key.Device, key.Input));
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
            _allowHeldGearOnClose = false;
        }
        // A first sample from a new acquisition is a level, not a new press.
        BlockHeld(current.Except(_available).ToHashSet());
        _available = current;
        Invalidate(releaseHeld: false);
    }

    // Some drivers report a stale mid-travel value for a pedal that has not moved since the device was
    // acquired. A pedal axis is held at its rest point until its raw value first differs from that
    // initial reading.
    private readonly Dictionary<(DeviceIdentity Device, int Code), (float Baseline, bool Armed)> _pedalState = [];

    private IReadOnlyList<DeviceSample> GatePedals(ControlProfile profile, IReadOnlyList<DeviceSample> samples)
    {
        var live = new HashSet<(DeviceIdentity, int)>();
        Dictionary<DeviceIdentity, DeviceSample>? replaced = null;
        foreach (ActionBindings binding in profile.Bindings)
        {
            if (binding.Axis is not { Calibration.Kind: AxisCalibrationKind.Pedal } axis) continue;
            DeviceSample? sample = DeviceMatcher.Resolve(axis.Device, samples.Select(s => s.Device).ToArray()).Device is { } match
                ? samples.First(s => ReferenceEquals(s.Device, match)) : null;
            if (sample is null || !sample.TryRead(InputKind.Axis, axis.Code, out float raw)) continue;
            var key = (sample.Device.Identity, axis.Code);
            live.Add(key);
            if (!_pedalState.TryGetValue(key, out var state)) state = (raw, false);
            if (!state.Armed && raw != state.Baseline) state = (state.Baseline, true);
            _pedalState[key] = state;
            if (state.Armed) continue;
            replaced ??= [];
            var values = replaced.TryGetValue(sample.Device.Identity, out var current)
                ? new Dictionary<InputElementId, float>(current.Values) : new Dictionary<InputElementId, float>(sample.Values);
            values[new InputElementId(InputKind.Axis, axis.Code)] = axis.Calibration.First;
            replaced[sample.Device.Identity] = sample with { Values = values };
        }
        foreach (var key in _pedalState.Keys.Where(k => !live.Contains(k)).ToArray()) _pedalState.Remove(key);
        return replaced is null ? samples
            : samples.Select(s => replaced.TryGetValue(s.Device.Identity, out var r) ? r : s).ToArray();
    }

    private void PublishDriving()
    {
        if (_loop is null) return;
        var available = Samples.Where(sample => sample.Device.IsAvailable).ToDictionary(sample => sample.Device.Identity);
        _mustRelease.RemoveWhere(entry => !available.TryGetValue(entry.Device, out var sample)
            || !sample.TryRead(entry.Input.Kind, entry.Input.Code, out float value) || value < 0.5f);
        var resolved = BindingResolver.Resolve(ActiveProfile, GatePedals(ActiveProfile, Samples));
        var profile = ActiveProfile;
        var settings = Settings(profile);
        var gates = profile.Transmission == CompositionMode.HPattern ? HeldGateActions(profile).ToArray() : [];
        _heldGearDevices = ConnectedGearDevices(resolved, gates);
        int[] heldGears = HeldGears(resolved, gates);
        HPatternStatus hStatus = IsGearConfirmationRequired ? HPatternStatus.AwaitingConfirmation
            : heldGears.Length > 1 ? HPatternStatus.Conflict : HPatternStatus.None;

        bool left = IsDown(resolved.Get(ControlActionKind.SteerLeft));
        bool right = IsDown(resolved.Get(ControlActionKind.SteerRight));
        float? steer = resolved.Axis(ControlActionKind.Steering);
        var throttle = Pedal(ControlActionKind.Throttle);
        var brake = Pedal(ControlActionKind.Brake);
        var clutch = Pedal(ControlActionKind.Clutch);
        var box = new NormalizedDrivingControls
        {
            Enabled = true,
            Steering = left || right ? (left ? 1f : 0f) - (right ? 1f : 0f) : steer.GetValueOrDefault(),
            Throttle = throttle.Value,
            Brake = brake.Value,
            Clutch = clutch.Value,
            Handbrake = Pedal(ControlActionKind.Handbrake).Value,
            ActiveAeroRequested = IsDown(resolved.Get(ControlActionKind.ActiveAero)),
            PitLimiter = _pitLimiter,
            Wipers = _wiperMode,
            DigitalSteering = left || right || steer is null,
            DigitalThrottle = throttle.Digital,
            DigitalBrake = brake.Digital,
            DigitalClutch = clutch.Digital,
            HeldGear = heldGears.Length == 1 && hStatus == HPatternStatus.None ? heldGears[0] : null,
            HStatus = hStatus
        };
        bool toggleInputHud = false;
        // Behind wins over the side looks; opposite side looks cancel out.
        LookDirection = IsDown(resolved.Get(ControlActionKind.LookBack)) ? 3
            : IsDown(resolved.Get(ControlActionKind.LookLeft)) == IsDown(resolved.Get(ControlActionKind.LookRight)) ? 0
            : IsDown(resolved.Get(ControlActionKind.LookLeft)) ? 1 : 2;

        List<GearRequest> requests = [];
        foreach (var press in _presses.OrderBy(press => press.Timestamp))
        {
            if (press.Timestamp < _ignorePressesBefore || !available.ContainsKey(press.Device) ||
                _mustRelease.Contains((press.Device, press.Input))) continue;
            foreach (var row in profile.Bindings)
            {
                if (!ControlCatalog.Get(row.Action).IsAvailable(profile.Transmission)) continue;
                var action = resolved.Get(row.Action);
                var binding = SlotMatches(action.Primary, press) ? action.Primary
                    : SlotMatches(action.Secondary, press) ? action.Secondary : null;
                if (binding is null) continue;
                switch (row.Action.Kind)
                {
                    case ControlActionKind.Reset:
                        _pitLimiter = false;
                        _reset?.Invoke();
                        _attempt = _loop.RequestedAttempt;
                        Invalidate(releaseHeld: true);
                        PublishNeutral();
                        return;
                    case ControlActionKind.Camera: _camera?.Invoke(); break;
                    case ControlActionKind.FreeCamera: _freeCamera?.Invoke(); break;
                    case ControlActionKind.Telemetry: _telemetry?.Invoke(); break;
                    case ControlActionKind.FfbSettings: _ffbSettings?.Invoke(); break;
                    case ControlActionKind.ToggleInputHud: toggleInputHud = true; break;
                    case ControlActionKind.FovIncrease: AdjustFov(1f); break;
                    case ControlActionKind.FovDecrease: AdjustFov(-1f); break;
                    case ControlActionKind.SeatForward or ControlActionKind.SeatBackward or ControlActionKind.SeatUp
                        or ControlActionKind.SeatDown or ControlActionKind.SeatPitchUp or ControlActionKind.SeatPitchDown
                        or ControlActionKind.SeatReset:
                        AdjustSeat(row.Action.Kind);
                        break;
                    case ControlActionKind.PitLimiter:
                        _pitLimiter = !_pitLimiter;
                        box = box with { PitLimiter = _pitLimiter };
                        CameraFeedback?.Invoke(_pitLimiter ? "Limiteur de stand activé" : "Limiteur de stand désactivé");
                        break;
                    case ControlActionKind.WiperModeNext or ControlActionKind.WiperModePrevious:
                        _wiperMode = (RacingGame.Physics.Presentation.WiperMode)Math.Clamp(
                            (int)_wiperMode + (row.Action.Kind == ControlActionKind.WiperModeNext ? 1 : -1), 0, 3);
                        box = box with { Wipers = _wiperMode };
                        CameraFeedback?.Invoke($"Essuie-glace : {WiperModeName(_wiperMode)}");
                        break;
                    case ControlActionKind.WiperSweep:
                        box = box with { WiperSweep = true };
                        CameraFeedback?.Invoke("Essuie-glace : un balayage");
                        break;
                    case ControlActionKind.AbsIncrease or ControlActionKind.AbsDecrease or ControlActionKind.TcIncrease
                        or ControlActionKind.TcDecrease or ControlActionKind.BrakeBiasForward or ControlActionKind.BrakeBiasRearward
                        or ControlActionKind.EngineMapNext or ControlActionKind.EngineMapPrevious
                        or ControlActionKind.ThrottleShapeIncrease or ControlActionKind.ThrottleShapeDecrease:
                        AdjustCockpit(row.Action.Kind);
                        break;
                    case ControlActionKind.DashboardPageNext: DashboardPageRequested?.Invoke(1); break;
                    case ControlActionKind.DashboardPagePrevious: DashboardPageRequested?.Invoke(-1); break;
                    case ControlActionKind.StartEngine: box = box with { RestartEngine = true }; break;
                    case ControlActionKind.ShiftUp: requests.Add(new(GearRequestKind.ShiftUp)); break;
                    case ControlActionKind.ShiftDown: requests.Add(new(GearRequestKind.ShiftDown)); break;
                    case ControlActionKind.Neutral: requests.Add(new(GearRequestKind.Neutral)); break;
                    case ControlActionKind.Reverse when profile.Transmission != CompositionMode.HPattern ||
                        binding.Binding.Behavior != DigitalBehavior.Held:
                        requests.Add(new(GearRequestKind.Reverse));
                        break;
                    case ControlActionKind.Gear when binding.Binding.Behavior != DigitalBehavior.Held:
                        requests.Add(new(GearRequestKind.SelectGear, row.Action.Gear));
                        break;
                }
            }
        }
        if (toggleInputHud) InputHudVisible = !InputHudVisible;
        box = box with { Cockpit = CurrentCockpitSelection };
        InputHudUpdated?.Invoke(box.Steering, box.Throttle, box.Brake, box.Clutch, box.Handbrake, InputHudVisible);
        _driver?.Capture(_attempt, _generation, in settings, in box,
            System.Runtime.InteropServices.CollectionsMarshal.AsSpan(requests));

        (float Value, bool Digital) Pedal(ControlAction action)
        {
            var resolvedAction = resolved.Get(action);
            if (IsDown(resolvedAction)) return (1f, true);
            return (resolvedAction.Axis.GetValueOrDefault(), resolvedAction.Axis is null);
        }
    }

    private void PublishNeutral()
    {
        LookDirection = 0;
        InputHudUpdated?.Invoke(0f, 0f, 0f, 0f, 0f, InputHudVisible);
        if (_driver is null) return;
        var settings = Settings(ActiveProfile);
        _driver.Capture(_attempt, _generation, in settings, new NormalizedDrivingControls { Cockpit = CurrentCockpitSelection });
    }

    private static string WiperModeName(RacingGame.Physics.Presentation.WiperMode mode) => mode switch
    {
        RacingGame.Physics.Presentation.WiperMode.Intermittent => "intermittent",
        RacingGame.Physics.Presentation.WiperMode.Low => "lent",
        RacingGame.Physics.Presentation.WiperMode.High => "rapide",
        _ => "arrêt"
    };

    private static DriverControlSettings Settings(ControlProfile profile) => new(profile.Transmission switch
    {
        CompositionMode.Sequential => SessionMode.Sequential,
        CompositionMode.HPattern => SessionMode.HPattern,
        _ => SessionMode.Automatic
    }, profile.Clutch == ClutchMode.Manual, profile.LegacyKeyboardReverse, profile.WheelRotationRangeDegrees);

    private static bool SlotMatches(ResolvedDigital? slot, DevicePress press) =>
        slot is { IsAvailable: true, Device: { } device } && device.Identity == press.Device &&
        slot.Binding.Code == press.Input.Code && slot.Binding.Kind == press.Input.Kind;

    private bool IsDown(ResolvedAction action) => IsDown(action.Primary) || IsDown(action.Secondary);
    private bool IsDown(ResolvedDigital? slot) => slot is { IsDown: true, Device: { } device } &&
        !_mustRelease.Contains((device.Identity, new(slot.Binding.Kind, slot.Binding.Code)));

    private int[] HeldGears(ResolvedControls resolved, ControlAction[] gates, bool requireReleased = true) => gates.Where(action =>
    {
        var row = resolved.Get(action);
        return IsHeldGate(row.Primary, requireReleased) || IsHeldGate(row.Secondary, requireReleased);
    }).Select(action => action.Kind == ControlActionKind.Reverse ? -1 : action.Gear).ToArray();

    private bool IsHeldGate(ResolvedDigital? slot, bool requireReleased = true) =>
        slot is { IsDown: true, Binding.Behavior: DigitalBehavior.Held } && (!requireReleased || IsDown(slot));

    private static IEnumerable<ControlAction> HeldGateActions(ControlProfile profile) => profile.Bindings
        .Where(row => row.Action.Kind is ControlActionKind.Gear or ControlActionKind.Reverse &&
            (row.Primary?.Behavior == DigitalBehavior.Held || row.Secondary?.Behavior == DigitalBehavior.Held))
        .Select(row => row.Action);

    private static HashSet<DeviceIdentity> ConnectedGearDevices(ResolvedControls resolved, ControlAction[] gates)
    {
        HashSet<DeviceIdentity> devices = [];
        foreach (ControlAction action in gates)
        {
            var row = resolved.Get(action);
            if (row.Primary is { IsAvailable: true, Binding.Behavior: DigitalBehavior.Held, Device: { } primary })
                devices.Add(primary.Identity);
            if (row.Secondary is { IsAvailable: true, Binding.Behavior: DigitalBehavior.Held, Device: { } secondary })
                devices.Add(secondary.Identity);
        }
        return devices;
    }

    private void Invalidate(bool releaseHeld)
    {
        _generation++;
        _ignorePressesBefore = Stopwatch.GetTimestamp();
        _presses.Clear();
        if (releaseHeld) BlockHeld();
    }

    private void BlockHeld(HashSet<DeviceIdentity>? filter = null)
    {
        foreach (DeviceSample sample in Samples)
        {
            if (!sample.Device.IsAvailable || filter is not null && !filter.Contains(sample.Device.Identity)) continue;
            foreach (var (input, value) in sample.Values)
            {
                if (input.Kind == InputKind.Axis || value < 0.5f) continue;
                var key = (sample.Device.Identity, input);
                if (_allowHeldGearOnClose && IsGateInput(ActiveProfile, key.Identity, input))
                    _mustRelease.Remove(key);
                else
                    _mustRelease.Add(key);
            }
        }
    }

    private bool IsGateInput(ControlProfile profile, DeviceIdentity identity, InputElementId input) =>
        HeldGateActions(profile).Select(profile.GetBindings)
            .Any(row => MatchesGate(row.Primary, identity, input) || MatchesGate(row.Secondary, identity, input));

    private bool MatchesGate(DigitalBinding? binding, DeviceIdentity identity, InputElementId input) =>
        binding is { Behavior: DigitalBehavior.Held } && binding.Code == input.Code && binding.Kind == input.Kind &&
        DeviceMatcher.Resolve(binding.Device, Devices).Device?.Identity == identity;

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
        _allowHeldGearOnClose = false;
        _feedback.SetFocused(false);
        Invalidate(releaseHeld: true);
        PublishNeutral();
    }

    private static bool IsEscape(DigitalBinding? binding) => binding is { Kind: InputKind.Key } && binding.Code == (int)Key.Escape;

    private static bool IsProfileError(Exception ex) =>
        ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException;
}
