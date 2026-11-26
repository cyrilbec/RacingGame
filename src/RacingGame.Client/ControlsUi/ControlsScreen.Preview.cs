using Godot;
using RacingGame.Controls;

namespace RacingGame.Client.ControlsUi;

internal sealed partial class ControlsScreen
{
    private static readonly ControlActionKind[] PreviewActions =
    [
        ControlActionKind.Steering, ControlActionKind.Throttle, ControlActionKind.Brake,
        ControlActionKind.Clutch, ControlActionKind.Handbrake
    ];

    private sealed record DriveMeter(Label Value, ProgressBar Positive, ProgressBar? Negative)
    {
        public void Present(ControlAction action, float value)
        {
            Value.Text = FormatValue(action, value);
            Positive.Value = Math.Max(0, value);
            if (Negative is not null) Negative.Value = Math.Max(0, -value);
        }
    }

    private readonly Dictionary<ControlAction, DriveMeter> _previewMeters = [];
    private readonly HashSet<(ControlAction Action, BindingSlot Slot)> _previewPressed = [];
    private Label _previewPosition = null!;
    private Label _previewRequest = null!;
    private Label _previewEngaged = null!;
    private Label _previewDiagnostic = null!;
    private Button _confirmPosition = null!;
    private bool _previewInitialized;
    private int _previewGear;
    private string? _previewRefusal;

    private void BuildPreview(VBoxContainer tab)
    {
        Text(tab, "Essai des commandes à l’arrêt", 20);
        VBoxContainer body = ScrollingColumn(tab, 12);
        foreach (ControlActionKind action in PreviewActions)
        {
            HBoxContainer row = Row(body, 10);
            Label name = Text(row, ControlCatalog.Get(action).Label);
            name.CustomMinimumSize = new(135, 0);
            _previewMeters[action] = AddDriveMeter(row, action == ControlActionKind.Steering);
        }
        body.AddChild(new HSeparator());
        _previewPosition = Text(body, "", 15);
        _previewPosition.Name = "PreviewGate";
        _previewRequest = Text(body, "", 15);
        _previewRequest.Name = "PreviewRequestedGear";
        _previewEngaged = Text(body, "", 15);
        _previewEngaged.Name = "PreviewEngagedGear";
        _previewDiagnostic = Text(body, "", 14, Warning, wrap: true);
        _confirmPosition = ActionButton(body, "Confirmer la position de la boîte en H", _host.ConfirmGearPosition);
        _confirmPosition.Hide();
    }

    private void ResetPreview()
    {
        _previewPressed.Clear();
        _previewInitialized = false;
        _previewGear = _draft.Transmission == TransmissionMode.Automatic ? 1 : 0;
        _previewRefusal = null;
    }

    private void UpdatePreview(ResolvedControls resolved)
    {
        if (_tabs.CurrentTab != PreviewTab) return;
        foreach ((ControlAction action, DriveMeter meter) in _previewMeters)
            meter.Present(action, PreviewValue(resolved, action));

        var previous = _previewPressed.ToHashSet();
        _previewPressed.Clear();
        List<int> heldGears = [];
        List<int> momentaryGears = [];
        foreach (ControlActionDefinition definition in _definitions)
        {
            ControlAction action = definition.Action;
            if (!definition.IsAvailable(_draft.Transmission)) continue;
            ResolvedAction value = resolved.Get(action);
            Track(value.Primary, BindingSlot.Primary);
            Track(value.Secondary, BindingSlot.Secondary);

            void Track(ResolvedDigital? state, BindingSlot slot)
            {
                if (state?.IsDown != true) return;
                var key = (action, slot);
                _previewPressed.Add(key);
                if (!CanBeHeld(action)) return;
                int gear = action.Kind == ControlActionKind.Reverse ? -1 : action.Gear;
                if (state.Binding.Behavior == DigitalBehavior.Held && _draft.Transmission == TransmissionMode.HPattern)
                    heldGears.Add(gear);
                else if (_previewInitialized && !previous.Contains(key))
                    momentaryGears.Add(gear);
            }
        }

        int[] held = heldGears.Distinct().ToArray();
        bool neutral = Pressed(ControlActionKind.Neutral);
        if (neutral || held.Length > 1)
        {
            SetGear(0);
            if (held.Length > 1) _previewRefusal = "Plusieurs crans signalés. Demande de point mort.";
        }
        else if (held.Length == 1)
            SetGear(held[0]);
        else if (HadHeldGear(previous))
            SetGear(0);
        else if (_draft.Transmission == TransmissionMode.HPattern && momentaryGears.Count > 0)
            SetGear(momentaryGears[0]);
        else if (Pressed(ControlActionKind.Reverse))
            SetGear(_draft.Transmission == TransmissionMode.Automatic && _previewGear < 0 ? 1 : -1);
        else if (_draft.Transmission == TransmissionMode.Sequential)
        {
            if (Pressed(ControlActionKind.ShiftUp)) SetGear(Math.Max(1, _previewGear + 1));
            else if (Pressed(ControlActionKind.ShiftDown) && _previewGear > 0) SetGear(_previewGear - 1);
        }
        _previewInitialized = true;

        _previewPosition.Visible = _draft.Transmission == TransmissionMode.HPattern;
        _previewPosition.Text = $"Position détectée · {(held.Length > 1 ? "Plusieurs crans" : FormatGear(held.FirstOrDefault()))}";
        _previewRequest.Text = $"Rapport demandé dans l’aperçu · {FormatGear(_previewGear)}";
        _previewEngaged.Text = _host.EngagedGear is { } engaged ? $"Rapport engagé en spéciale · {FormatGear(engaged)}"
            : "Rapport engagé en spéciale · —";
        _previewDiagnostic.Text = _previewRefusal ?? _host.GearDiagnostic ?? "";
        _confirmPosition.Visible = _host.IsGearConfirmationRequired;

        bool Pressed(ControlAction action) => _previewInitialized &&
            _previewPressed.Any(key => key.Action == action && !previous.Contains(key));

        void SetGear(int gear)
        {
            _previewRefusal = gear > (_forwardGearCount ?? int.MaxValue)
                ? $"Rapport {gear} indisponible sur ce véhicule." : null;
            _previewGear = gear;
        }
    }

    private bool HadHeldGear(HashSet<(ControlAction Action, BindingSlot Slot)> previous)
    {
        if (_draft.Transmission != TransmissionMode.HPattern) return false;
        foreach (var key in previous)
        {
            if (!CanBeHeld(key.Action)) continue;
            ActionBindings bindings = _draft.GetBindings(key.Action);
            DigitalBinding? digital = key.Slot == BindingSlot.Primary ? bindings.Primary : bindings.Secondary;
            if (digital?.Behavior == DigitalBehavior.Held) return true;
        }
        return false;
    }

    private static float PreviewValue(ResolvedControls resolved, ControlAction action) => action.Kind switch
    {
        ControlActionKind.Steering => resolved.Steering(),
        ControlActionKind.Throttle or ControlActionKind.Brake or ControlActionKind.Clutch or ControlActionKind.Handbrake =>
            resolved.Pedal(action),
        _ => resolved.IsDown(action) ? 1f : 0f
    };

    private static DriveMeter AddDriveMeter(Node row, bool centered)
    {
        Label value = Text(row, "", 15, Accent);
        value.CustomMinimumSize = new(62, 0);
        if (!centered) return new(value, Meter(row), null);
        HBoxContainer gauge = Row(row, 2);
        gauge.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        ProgressBar left = Meter(gauge);
        left.FillMode = (int)ProgressBar.FillModeEnum.EndToBegin;
        return new(value, left, Meter(gauge));
    }

    private static string FormatGear(int gear) => gear switch { -1 => "R", 0 => "N", _ => gear.ToString() };
}
