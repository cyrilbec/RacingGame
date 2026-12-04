using RacingGame.Controls;

namespace RacingGame.Host;

// Aperçu à l'arrêt (ControlsScreen.Preview.cs) : valeurs résolues du profil actif et suivi du rapport demandé.
public sealed partial class HostControls
{
    private HashSet<(ControlAction Action, HostBindingSlot Slot)> _pressed = [], _previousPressed = [];
    private readonly List<int> _heldGears = [], _momentaryGears = [];
    private HostDrivingPreview _preview;
    private bool _previewInitialized;
    private int _previewGear;
    private string? _previewRefusal;

    public HostDrivingPreview Preview => _preview;

    public void ConfirmGearPosition() => _service.ConfirmGearPosition();

    private void ResetPreview()
    {
        _pressed.Clear();
        _previewInitialized = false;
        _previewGear = Active.Transmission == TransmissionMode.Automatic ? 1 : 0;
        _previewRefusal = null;
    }

    private void UpdatePreview()
    {
        ResolvedControls resolved = BindingResolver.Resolve(Active, _service.Samples);
        (_previousPressed, _pressed) = (_pressed, _previousPressed);
        _pressed.Clear();
        _heldGears.Clear();
        _momentaryGears.Clear();
        TransmissionMode transmission = Active.Transmission;
        foreach (ControlActionDefinition definition in _definitions)
        {
            ControlAction action = definition.Action;
            if (!definition.IsAvailable(transmission)) continue;
            ResolvedAction value = resolved.Get(action);
            Track(action, value.Primary, HostBindingSlot.Primary);
            Track(action, value.Secondary, HostBindingSlot.Secondary);
        }

        int held = 0, heldGear = 0;
        foreach (int gear in _heldGears)
            if (held == 0 || gear != heldGear) { held++; heldGear = gear; }
        bool neutral = Pressed(ControlActionKind.Neutral);
        if (neutral || held > 1)
        {
            SetGear(0);
            if (held > 1) _previewRefusal = "Plusieurs crans signalés. Demande de point mort.";
        }
        else if (held == 1) SetGear(heldGear);
        else if (HadHeldGear()) SetGear(0);
        else if (transmission == TransmissionMode.HPattern && _momentaryGears.Count > 0) SetGear(_momentaryGears[0]);
        else if (Pressed(ControlActionKind.Reverse)) SetGear(transmission == TransmissionMode.Automatic && _previewGear < 0 ? 1 : -1);
        else if (transmission == TransmissionMode.Sequential)
        {
            if (Pressed(ControlActionKind.ShiftUp)) SetGear(Math.Max(1, _previewGear + 1));
            else if (Pressed(ControlActionKind.ShiftDown) && _previewGear > 0) SetGear(_previewGear - 1);
        }
        _previewInitialized = true;

        _preview = new HostDrivingPreview(resolved.Steering(), resolved.Pedal(ControlActionKind.Throttle),
            resolved.Pedal(ControlActionKind.Brake), resolved.Pedal(ControlActionKind.Clutch), resolved.Pedal(ControlActionKind.Handbrake),
            transmission == TransmissionMode.HPattern ? (held > 1 ? null : held == 1 ? heldGear : 0) : null,
            _previewGear, _service.EngagedGear, _previewRefusal ?? _service.GearDiagnostic, _service.IsGearConfirmationRequired);

        void Track(ControlAction action, ResolvedDigital? state, HostBindingSlot slot)
        {
            if (state?.IsDown != true) return;
            _pressed.Add((action, slot));
            if (!CanBeHeld(action)) return;
            int gear = action.Kind == ControlActionKind.Reverse ? -1 : action.Gear;
            if (state.Binding.Behavior == DigitalBehavior.Held && transmission == TransmissionMode.HPattern) _heldGears.Add(gear);
            else if (_previewInitialized && !_previousPressed.Contains((action, slot))) _momentaryGears.Add(gear);
        }

        bool Pressed(ControlAction action)
        {
            if (!_previewInitialized) return false;
            foreach ((ControlAction Action, HostBindingSlot Slot) key in _pressed)
                if (key.Action == action && !_previousPressed.Contains(key)) return true;
            return false;
        }

        void SetGear(int gear)
        {
            _previewRefusal = null;
            _previewGear = gear;
        }
    }

    private bool HadHeldGear()
    {
        if (Active.Transmission != TransmissionMode.HPattern) return false;
        foreach ((ControlAction action, HostBindingSlot slot) in _previousPressed)
        {
            if (!CanBeHeld(action)) continue;
            ActionBindings bindings = Active.GetBindings(action);
            DigitalBinding? digital = slot == HostBindingSlot.Primary ? bindings.Primary : bindings.Secondary;
            if (digital?.Behavior == DigitalBehavior.Held) return true;
        }
        return false;
    }
}
