using System.Runtime.InteropServices;
using RacingGame.Physics.Presentation;
using RacingGame.Session.Driving;
using SessionMode = RacingGame.Session.Driving.TransmissionMode;

namespace RacingGame.Controls;

public readonly record struct DrivingFrameInput(
    ControlProfile Profile,
    IReadOnlyList<DeviceSample> Samples,
    IReadOnlyList<DevicePress> Presses,
    long IgnorePressesBefore,
    bool GearConfirmationRequired);

/// <summary>An effect requested by a press; <paramref name="Notice"/> is the text to announce (pit limiter, wipers), else null.</summary>
public readonly record struct DrivingSideAction(ControlActionKind Kind, string? Notice = null);

/// <summary>One frame of driving command. Reused by the mapper: valid until the next <see cref="DrivingCommandMapper.Map"/>.</summary>
public sealed class DrivingFrame
{
    private readonly List<GearRequest> _gearRequests;

    internal DrivingFrame(List<GearRequest> gearRequests, List<DrivingSideAction> sideActions)
    {
        _gearRequests = gearRequests;
        GearRequests = gearRequests;
        SideActions = sideActions;
    }

    /// <summary>The host fills <c>Cockpit</c>; the mapper leaves it at its default.</summary>
    public NormalizedDrivingControls Controls { get; internal set; }
    public IReadOnlyList<GearRequest> GearRequests { get; }
    public ReadOnlySpan<GearRequest> GearRequestSpan => CollectionsMarshal.AsSpan(_gearRequests);
    /// <summary>In the order of the presses.</summary>
    public IReadOnlyList<DrivingSideAction> SideActions { get; }
    public IReadOnlyCollection<DeviceIdentity> HeldGearDevices { get; internal set; } = [];
    /// <summary>Set by a Reset press: the host resets and ignores gear requests and the input HUD toggle.</summary>
    public bool ResetRequested { get; internal set; }
    public bool ToggleInputHud { get; internal set; }
}

/// <summary>
/// Turns device samples and presses into the driving command, without Godot. Holds the pit limiter and wiper stalk,
/// which outlive a frame. The host reads the devices, calls <see cref="Map"/> and runs the effects.
/// </summary>
public sealed class DrivingCommandMapper
{
    private readonly CommandGates _gates;
    private readonly Dictionary<DeviceIdentity, DeviceSample> _available = [];
    private readonly List<DevicePress> _sorted = [];
    private readonly List<GearRequest> _gearRequests = [];
    private readonly List<DrivingSideAction> _sideActions = [];
    private readonly DrivingFrame _frame;
    // Tampons conservés d'une image à l'autre : Map n'alloue rien en régime établi.
    private readonly ResolvedControls _resolved = new();
    private readonly List<ControlAction> _gates2 = [];
    private readonly List<int> _heldGears = [];
    private readonly HashSet<DeviceIdentity> _heldGearDevices = [];
    private static readonly string[] WiperNotices =
        [.. Enum.GetValues<WiperMode>().Select(mode => $"Essuie-glace : {WiperModeName(mode)}")];

    public DrivingCommandMapper(CommandGates gates)
    {
        _gates = gates;
        _frame = new(_gearRequests, _sideActions);
    }

    /// <summary>Cut by a Reset press.</summary>
    public bool PitLimiter { get; private set; }
    /// <summary>Wiper stalk: kept across a reset (the driver leaves the wipers on); only the blades go back to rest.</summary>
    public WiperMode Wipers { get; private set; }
    /// <summary>Rear rain light: a toggle kept across a reset, like the wiper stalk.</summary>
    public bool RainLight { get; private set; }
    /// <summary>Held look command: 0 none, 1 left, 2 right, 3 behind.</summary>
    public int LookDirection { get; private set; }

    public DrivingFrame Map(in DrivingFrameInput input)
    {
        var profile = input.Profile;
        _available.Clear();
        IReadOnlyList<DeviceSample> samples = input.Samples;
        for (int i = 0; i < samples.Count; i++)
        {
            DeviceSample sample = samples[i];
            if (sample.Device.IsAvailable) _available[sample.Device.Identity] = sample;
        }
        _gates.ReleaseUnheld(_available);
        var resolved = BindingResolver.Resolve(profile, _gates.GatePedals(profile, samples), _resolved);
        if (profile.Transmission == TransmissionMode.HPattern) CommandGates.HeldGateActions(profile, _gates2);
        else _gates2.Clear();
        CommandGates.ConnectedGearDevices(resolved, _gates2, _heldGearDevices);
        _gates.HeldGears(resolved, _gates2, _heldGears);
        List<int> heldGears = _heldGears;
        HPatternStatus hStatus = input.GearConfirmationRequired ? HPatternStatus.AwaitingConfirmation
            : heldGears.Count > 1 ? HPatternStatus.Conflict : HPatternStatus.None;

        bool left = _gates.IsDown(resolved.Get(ControlActionKind.SteerLeft));
        bool right = _gates.IsDown(resolved.Get(ControlActionKind.SteerRight));
        float? steer = resolved.Axis(ControlActionKind.Steering);
        var throttle = Pedal(ControlActionKind.Throttle);
        var brake = Pedal(ControlActionKind.Brake);
        var clutch = Pedal(ControlActionKind.Clutch);
        var handbrake = Pedal(ControlActionKind.Handbrake);
        bool activeAero = _gates.IsDown(resolved.Get(ControlActionKind.ActiveAero));
        bool pushToPass = _gates.IsDown(resolved.Get(ControlActionKind.PushToPass));
        bool hybridDeploy = _gates.IsDown(resolved.Get(ControlActionKind.HybridDeploy));
        var hybridRegen = Pedal(ControlActionKind.HybridRegen);
        bool toggleInputHud = false, resetRequested = false, restartEngine = false, wiperSweep = false;
        // Behind wins over the side looks; opposite side looks cancel out.
        LookDirection = _gates.IsDown(resolved.Get(ControlActionKind.LookBack)) ? 3
            : _gates.IsDown(resolved.Get(ControlActionKind.LookLeft)) == _gates.IsDown(resolved.Get(ControlActionKind.LookRight)) ? 0
            : _gates.IsDown(resolved.Get(ControlActionKind.LookLeft)) ? 1 : 2;

        _gearRequests.Clear();
        _sideActions.Clear();
        SortPresses(input.Presses);
        foreach (var press in _sorted)
        {
            if (press.Timestamp < input.IgnorePressesBefore || !_available.ContainsKey(press.Device) ||
                _gates.IsBlocked(press.Device, press.Input)) continue;
            foreach (var row in profile.Bindings)
            {
                if (!ControlCatalog.IsAvailable(row.Action, profile.Transmission)) continue;
                var action = resolved.Get(row.Action);
                var binding = CommandGates.SlotMatches(action.Primary, press.Device, press.Input) ? action.Primary
                    : CommandGates.SlotMatches(action.Secondary, press.Device, press.Input) ? action.Secondary : null;
                if (binding is null) continue;
                switch (row.Action.Kind)
                {
                    case ControlActionKind.Reset:
                        PitLimiter = false;
                        resetRequested = true;
                        break;
                    case ControlActionKind.Camera or ControlActionKind.FreeCamera or ControlActionKind.Telemetry
                        or ControlActionKind.FfbSettings or ControlActionKind.SuspensionHub or ControlActionKind.FovIncrease or ControlActionKind.FovDecrease
                        or ControlActionKind.SeatForward or ControlActionKind.SeatBackward or ControlActionKind.SeatUp
                        or ControlActionKind.SeatDown or ControlActionKind.SeatPitchUp or ControlActionKind.SeatPitchDown
                        or ControlActionKind.SeatReset or ControlActionKind.HeadTrackRecenter
                        or ControlActionKind.AbsIncrease or ControlActionKind.AbsDecrease or ControlActionKind.TcIncrease
                        or ControlActionKind.TcDecrease or ControlActionKind.BrakeBiasForward or ControlActionKind.BrakeBiasRearward
                        or ControlActionKind.EngineMapNext or ControlActionKind.EngineMapPrevious
                        or ControlActionKind.ThrottleShapeIncrease or ControlActionKind.ThrottleShapeDecrease
                        or ControlActionKind.DashboardPageNext or ControlActionKind.DashboardPagePrevious
                        or ControlActionKind.FfbTuneNext or ControlActionKind.FfbTunePrevious
                        or ControlActionKind.FfbTuneIncrease or ControlActionKind.FfbTuneDecrease
                        or ControlActionKind.FreeCameraFly or ControlActionKind.FreeCameraToggleMode
                        or ControlActionKind.FreeCameraToggleFrame or ControlActionKind.FreeCameraRecenter
                        or ControlActionKind.PhotoMode or ControlActionKind.PhotoCapture
                        or ControlActionKind.PhotoFocalDecrease or ControlActionKind.PhotoFocalIncrease
                        or ControlActionKind.PhotoApertureDecrease or ControlActionKind.PhotoApertureIncrease
                        or ControlActionKind.PhotoExposureDecrease or ControlActionKind.PhotoExposureIncrease:
                        _sideActions.Add(new(row.Action.Kind));
                        break;
                    case ControlActionKind.ToggleInputHud: toggleInputHud = true; break;
                    case ControlActionKind.PitLimiter:
                        PitLimiter = !PitLimiter;
                        _sideActions.Add(new(row.Action.Kind, PitLimiter ? "Limiteur de stand activé" : "Limiteur de stand désactivé"));
                        break;
                    case ControlActionKind.WiperModeCycle:
                        // Off → Intermittent → Low → High → Off (bouclage).
                        Wipers = (WiperMode)(((int)Wipers + 1) % 4);
                        _sideActions.Add(new(row.Action.Kind, WiperNotices[(int)Wipers]));
                        break;
                    case ControlActionKind.WiperSweep:
                        wiperSweep = true;
                        _sideActions.Add(new(row.Action.Kind, "Essuie-glace : un balayage"));
                        break;
                    case ControlActionKind.RainLightToggle:
                        RainLight = !RainLight;
                        _sideActions.Add(new(row.Action.Kind, RainLight ? "Feu de pluie allumé" : "Feu de pluie éteint"));
                        break;
                    // A click shorter than a frame is still seen once: the powertrain reads the rising edge.
                    case ControlActionKind.PushToPass: pushToPass = true; break;
                    case ControlActionKind.StartEngine: restartEngine = true; break;
                    case ControlActionKind.ShiftUp: _gearRequests.Add(new(GearRequestKind.ShiftUp)); break;
                    case ControlActionKind.ShiftDown: _gearRequests.Add(new(GearRequestKind.ShiftDown)); break;
                    case ControlActionKind.Neutral: _gearRequests.Add(new(GearRequestKind.Neutral)); break;
                    case ControlActionKind.Reverse when profile.Transmission != TransmissionMode.HPattern ||
                        binding.Binding.Behavior != DigitalBehavior.Held:
                        _gearRequests.Add(new(GearRequestKind.Reverse));
                        break;
                    case ControlActionKind.Gear when binding.Binding.Behavior != DigitalBehavior.Held:
                        _gearRequests.Add(new(GearRequestKind.SelectGear, row.Action.Gear));
                        break;
                }
                if (resetRequested) break;
            }
            if (resetRequested) break;
        }

        _frame.Controls = new NormalizedDrivingControls
        {
            Enabled = true,
            Steering = left || right ? (left ? 1f : 0f) - (right ? 1f : 0f) : steer.GetValueOrDefault(),
            Throttle = throttle.Value,
            Brake = brake.Value,
            Clutch = clutch.Value,
            Handbrake = handbrake.Value,
            RestartEngine = restartEngine,
            ActiveAeroRequested = activeAero,
            PitLimiter = PitLimiter,
            Wipers = Wipers,
            WiperSweep = wiperSweep,
            RainLight = RainLight,
            PushToPass = pushToPass,
            HybridDeploy = hybridDeploy,
            HybridRegen = hybridRegen.Value,
            DigitalSteering = left || right || steer is null,
            DigitalThrottle = throttle.Digital,
            DigitalBrake = brake.Digital,
            DigitalClutch = clutch.Digital,
            HeldGear = heldGears.Count == 1 && hStatus == HPatternStatus.None ? heldGears[0] : null,
            HStatus = hStatus
        };
        _frame.HeldGearDevices = _heldGearDevices;
        _frame.ResetRequested = resetRequested;
        _frame.ToggleInputHud = toggleInputHud;
        return _frame;

        (float Value, bool Digital) Pedal(ControlAction action)
        {
            var resolvedAction = resolved.Get(action);
            if (_gates.IsDown(resolvedAction)) return (1f, true);
            return (resolvedAction.Axis.GetValueOrDefault(), resolvedAction.Axis is null);
        }
    }

    public static DriverControlSettings Settings(ControlProfile profile) => new(profile.Transmission switch
    {
        TransmissionMode.Sequential => SessionMode.Sequential,
        TransmissionMode.HPattern => SessionMode.HPattern,
        _ => SessionMode.Automatic
    }, profile.Clutch == ClutchMode.Manual, profile.LegacyKeyboardReverse, profile.WheelRotationRangeDegrees);

    private static string WiperModeName(WiperMode mode) => mode switch
    {
        WiperMode.Intermittent => "intermittent",
        WiperMode.Low => "lent",
        WiperMode.High => "rapide",
        _ => "arrêt"
    };

    // Stable insertion sort by timestamp: the list is short and already ordered in practice.
    private void SortPresses(IReadOnlyList<DevicePress> presses)
    {
        _sorted.Clear();
        for (int i = 0; i < presses.Count; i++)
        {
            DevicePress press = presses[i];
            int index = _sorted.Count;
            while (index > 0 && _sorted[index - 1].Timestamp > press.Timestamp) index--;
            _sorted.Insert(index, press);
        }
    }
}
