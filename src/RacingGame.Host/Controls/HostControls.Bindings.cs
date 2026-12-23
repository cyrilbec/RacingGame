using RacingGame.Controls;

namespace RacingGame.Host;

// Actions et liaisons (onglet « Affectations »). Identifiant d'action : nom de ControlActionKind ;
// un rapport est « Gear:<n> » (n > 0). Zones mortes en fractions de la course (0 à 0,49).
public sealed partial class HostControls
{
    private const int DefaultForwardGears = 6;
    private const float MaxDeadzone = 0.49f;

    private HostActionInfo[] _actions = [];
    private ControlActionDefinition[] _definitions = [];
    private readonly Dictionary<string, ControlAction> _actionById = [];

    public IReadOnlyList<HostActionInfo> Actions => _actions;

    private void RebuildActions()
    {
        IEnumerable<ControlActionDefinition> higherSaved = Active.Bindings.Select(b => b.Action)
            .Where(a => a.Kind == ControlActionKind.Gear && a.Gear > DefaultForwardGears)
            .Distinct().OrderBy(a => a.Gear).Select(ControlCatalog.Get);
        ControlActionDefinition[] definitions = ControlCatalog.ForVehicle(DefaultForwardGears).Concat(higherSaved).ToArray();
        _definitions = definitions;
        _actionById.Clear();
        _actions = definitions.Select(d =>
        {
            string id = ActionId(d.Action);
            _actionById[id] = d.Action;
            return new HostActionInfo(id, d.Label, GroupOf(d.Action.Kind), d.AcceptsAxis, CanBeHeld(d.Action));
        }).ToArray();
    }

    private static string ActionId(ControlAction action) =>
        action.Kind == ControlActionKind.Gear ? $"Gear:{action.Gear}" : action.Kind.ToString();

    private static bool CanBeHeld(ControlAction action) => action.Kind is ControlActionKind.Gear or ControlActionKind.Reverse;

    private static string GroupOf(ControlActionKind kind) => kind switch
    {
        ControlActionKind.Steering or ControlActionKind.SteerLeft or ControlActionKind.SteerRight or ControlActionKind.Throttle
            or ControlActionKind.Brake or ControlActionKind.Clutch or ControlActionKind.Handbrake or ControlActionKind.StartEngine
            or ControlActionKind.ActiveAero or ControlActionKind.PitLimiter or ControlActionKind.PushToPass
            or ControlActionKind.HybridDeploy or ControlActionKind.HybridRegen => "Conduite",
        ControlActionKind.Reverse or ControlActionKind.ShiftUp or ControlActionKind.ShiftDown or ControlActionKind.Neutral
            or ControlActionKind.Gear => "Boîte de vitesses",
        ControlActionKind.AbsIncrease or ControlActionKind.AbsDecrease or ControlActionKind.TcIncrease or ControlActionKind.TcDecrease
            or ControlActionKind.BrakeBiasForward or ControlActionKind.BrakeBiasRearward or ControlActionKind.EngineMapNext
            or ControlActionKind.EngineMapPrevious or ControlActionKind.ThrottleShapeIncrease or ControlActionKind.ThrottleShapeDecrease
            or ControlActionKind.DashboardPageNext or ControlActionKind.DashboardPagePrevious => "Réglages de la voiture",
        ControlActionKind.WiperModeCycle or ControlActionKind.WiperSweep or ControlActionKind.RainLightToggle => "Pluie",
        ControlActionKind.FreeCamera or (>= ControlActionKind.FreeCameraFly and <= ControlActionKind.FreeCameraFovModifier) => "Caméra libre",
        ControlActionKind.PhotoMode or (>= ControlActionKind.PhotoCapture and <= ControlActionKind.PhotoExposureIncrease) => "Mode photo",
        ControlActionKind.Camera or ControlActionKind.FovIncrease or ControlActionKind.FovDecrease
            or ControlActionKind.SeatForward or ControlActionKind.SeatBackward or ControlActionKind.SeatUp or ControlActionKind.SeatDown
            or ControlActionKind.SeatPitchUp or ControlActionKind.SeatPitchDown or ControlActionKind.SeatReset or ControlActionKind.HeadTrackRecenter
            or ControlActionKind.LookLeft or ControlActionKind.LookRight or ControlActionKind.LookBack => "Vue",
        _ => "Affichage",
    };

    private bool TryAction(string actionId, out ControlAction action)
    {
        if (_actionById.TryGetValue(actionId, out action)) return true;
        action = default;
        return false;
    }

    public HostActionBindings GetBindings(string actionId)
    {
        if (!TryAction(actionId, out ControlAction action)) throw new ArgumentException("Action inconnue.", nameof(actionId));
        ActionBindings bindings = Active.GetBindings(action);
        AxisCalibration? calibration = bindings.Axis?.Calibration;
        return new HostActionBindings(
            bindings.Axis is { } axis ? View(axis.Device, InputKind.Axis, axis.Code, false) : null,
            bindings.Primary is { } primary ? View(primary) : null,
            bindings.Secondary is { } secondary ? View(secondary) : null,
            calibration?.StartDeadzone ?? 0f, calibration?.EndDeadzone ?? 0f, calibration?.Inverted ?? false,
            action.Kind == ControlActionKind.Steering);
    }

    private HostBindingView View(DigitalBinding binding) =>
        View(binding.Device, IsKeyboard(binding.Device) ? InputKind.Key : InputKind.Button, binding.Code, binding.Behavior == DigitalBehavior.Held);

    private HostBindingView View(DeviceIdentity identity, InputKind kind, int code, bool held)
    {
        ControlDevice? device = DeviceMatcher.Resolve(identity, _listed).Device;
        InputElement? element = device?.Inputs.FirstOrDefault(input => input.Kind == kind && input.Code == code);
        string fallback = kind switch { InputKind.Key => $"Touche {code}", InputKind.Axis => $"Axe {code}", _ => $"Bouton {code}" };
        return new HostBindingView(DeviceId(device?.Identity ?? identity), $"{device?.Identity.Name ?? identity.Name} · {element?.Name ?? fallback}", held);
    }

    public HostControlsResult ClearBinding(string actionId, HostBindingSlot slot) => Edit(actionId, (_, b) => slot switch
    {
        HostBindingSlot.Axis => b with { Axis = null },
        HostBindingSlot.Primary => b with { Primary = null },
        _ => b with { Secondary = null },
    });

    public HostControlsResult SetBindingBehavior(string actionId, HostBindingSlot slot, bool held) => Edit(actionId, (action, b) =>
    {
        DigitalBinding? binding = slot == HostBindingSlot.Primary ? b.Primary : slot == HostBindingSlot.Secondary ? b.Secondary : null;
        if (binding is null) return null;
        if (held && (!CanBeHeld(action) || IsKeyboard(binding.Device))) return null;
        DigitalBinding changed = binding with { Behavior = held ? DigitalBehavior.Held : DigitalBehavior.Momentary };
        return slot == HostBindingSlot.Primary ? b with { Primary = changed } : b with { Secondary = changed };
    });

    public HostControlsResult SetAxisTuning(string actionId, float startDeadzone, float endDeadzone, bool inverted) => Edit(actionId, (_, b) =>
    {
        if (b.Axis is not { } axis || !float.IsFinite(startDeadzone) || !float.IsFinite(endDeadzone) ||
            startDeadzone < 0f || endDeadzone < 0f || startDeadzone > MaxDeadzone || endDeadzone > MaxDeadzone) return null;
        return b with { Axis = axis with { Calibration = axis.Calibration with
            { StartDeadzone = startDeadzone, EndDeadzone = endDeadzone, Inverted = inverted } } };
    });

    public HostControlsResult RestoreAction(string actionId) =>
        Edit(actionId, (action, _) => DefaultsForActive().GetBindings(action));

    /// <summary>Clone le profil actif, applique <paramref name="change"/> (nul = refus), puis écrit.</summary>
    private HostControlsResult Edit(string actionId, Func<ControlAction, ActionBindings, ActionBindings?> change)
    {
        if (_readOnly()) return HostControlsResult.ReadOnly;
        if (!TryAction(actionId, out ControlAction action)) return Reject("Action inconnue.");
        ControlProfile draft = Active.Clone();
        ActionBindings? changed = change(action, draft.GetBindings(action));
        if (changed is null) return Reject("Modification impossible pour cette commande.");
        draft.SetBindings(changed);
        return Write(draft);
    }
}
