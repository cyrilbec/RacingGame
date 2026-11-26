using Godot;
using RacingGame.Controls;

namespace RacingGame.Client.ControlsUi;

internal sealed partial class ControlsScreen
{
    private enum BindingSlot { Axis, Primary, Secondary }

    private OptionButton _transmission = null!;
    private OptionButton _clutch = null!;
    private ItemList _actions = null!;
    private Label _actionTitle = null!;
    private Label _actionHint = null!;
    private Control _actionReadout = null!;
    private DriveMeter _actionMeter = null!;
    private VBoxContainer _actionSlots = null!;
    private Label _wizardStatus = null!;
    private Button _wizardSkip = null!;
    private Button _wizardStop = null!;
    private ControlActionDefinition[] _definitions = [];
    private ControlAction _selectedAction = ControlActionKind.Steering;
    private readonly Queue<ControlAction> _wizard = new();
    private int _wizardTotal;

    private void BuildBindings(VBoxContainer tab)
    {
        HBoxContainer modes = Row(tab, 10);
        Text(modes, "Transmission");
        _transmission = Choices(modes, "Automatique", "Séquentielle", "Boîte en H");
        _transmission.Name = "TransmissionMode";
        _transmission.ItemSelected += index =>
        {
            if (_updating) return;
            _draft.Transmission = (TransmissionMode)index;
            if (_wizard.Count != 0) StartWizard();
            else RefreshBindingEditor();
            ResetPreview();
            ShowValidation();
        };
        Text(modes, "Embrayage");
        _clutch = Choices(modes, "Assisté", "Manuel");
        _clutch.Name = "ClutchMode";
        _clutch.ItemSelected += index =>
        {
            if (_updating) return;
            _draft.Clutch = (ClutchMode)index;
            ShowValidation();
        };

        HBoxContainer wizard = Row(tab);
        _wizardStatus = Text(wizard, "", 15, Accent, wrap: true);
        _wizardStatus.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _wizardSkip = ActionButton(wizard, "Passer l’étape", NextWizardStep);
        _wizardStop = ActionButton(wizard, "Quitter l’assistant", StopWizard);
        StopWizard();

        HBoxContainer layout = Row(tab, 15);
        layout.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        _actions = new ItemList
        {
            Name = "ControlActions",
            CustomMinimumSize = new(250, 0),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SameColumnWidth = true
        };
        _actions.AddThemeStyleboxOverride("panel", Box(Panel, 6));
        _actions.AddThemeConstantOverride("v_separation", 8);
        _actions.ItemSelected += index =>
        {
            if (index < 0 || index >= _definitions.Length) return;
            if (_wizard.Count != 0 && _wizard.Peek() != _definitions[index].Action) StopWizard();
            _selectedAction = _definitions[index].Action;
            RefreshBindingEditor();
        };
        layout.AddChild(_actions);
        VBoxContainer detail = ScrollingColumn(layout, 10);
        _actionTitle = Text(detail, "", 23);
        _actionHint = Text(detail, "", 14, Muted, wrap: true);
        _actionReadout = Row(detail);
        _actionSlots = Column(detail, 10);
        ActionButton(detail, "Restaurer cette commande", RestoreAction);
    }

    private void RefreshBindings()
    {
        _transmission.Select((int)_draft.Transmission);
        _clutch.Select((int)_draft.Clutch);
        int gears = _forwardGearCount ?? 6;
        IEnumerable<ControlActionDefinition> higherSavedGears = _draft.Bindings.Select(binding => binding.Action)
            .Where(action => action.Kind == ControlActionKind.Gear && action.Gear > gears)
            .Distinct().OrderBy(action => action.Gear).Select(ControlCatalog.Get);
        _definitions = ControlCatalog.ForVehicle(gears).Concat(higherSavedGears).ToArray();
        _actions.Clear();
        foreach (ControlActionDefinition definition in _definitions)
            _actions.AddItem(definition.Label);
        if (!_definitions.Any(item => item.Action == _selectedAction))
            _selectedAction = ControlActionKind.Steering;
        SelectAction(_selectedAction);
    }

    private void SelectAction(ControlAction action)
    {
        int index = Array.FindIndex(_definitions, definition => definition.Action == action);
        if (index < 0) return;
        _selectedAction = action;
        _actions.Select(index);
        _actions.EnsureCurrentIsVisible();
        RefreshBindingEditor();
    }

    private void RefreshBindingEditor()
    {
        ControlActionDefinition definition = ControlCatalog.Get(_selectedAction);
        ActionBindings bindings = _draft.GetBindings(_selectedAction);
        _actionTitle.Text = definition.Label;
        _actionHint.Text = ActionHint(_selectedAction);
        _actionHint.Visible = _actionHint.Text.Length != 0;
        Clear(_actionReadout);
        _actionMeter = AddDriveMeter(_actionReadout, _selectedAction.Kind == ControlActionKind.Steering);
        Clear(_actionSlots);
        if (definition.AcceptsAxis)
            BuildAxisBinding(bindings.Axis);
        if (definition.AcceptsDigital)
        {
            BuildDigitalBinding("Principale", bindings.Primary, BindingSlot.Primary);
            BuildDigitalBinding("Secondaire", bindings.Secondary, BindingSlot.Secondary);
        }
        RefreshBindingValues(BindingResolver.Resolve(_draft, _host.Samples));
    }

    private void BuildAxisBinding(AxisBinding? axis)
    {
        HBoxContainer slot = Row(_actionSlots);
        Label value = BindingLabel(slot, "Axe", axis is null ? "Non affecté" : InputName(axis.Device, InputKind.Axis, axis.Code));
        ActionButton(slot, axis is null ? "Affecter" : "Remplacer", () => BeginBinding(BindingSlot.Axis)).Name = "BindAxis";
        if (axis is null) return;
        ActionButton(slot, "Recalibrer", () => Recalibrate(axis));
        ActionButton(slot, "Effacer", () => SetBinding(_draft.GetBindings(_selectedAction) with { Axis = null }));
        value.TooltipText = "Les valeurs ci-dessous s’appliquent à cet axe.";

        AxisCalibration calibration = axis.Calibration;
        HBoxContainer zones = Row(_actionSlots);
        Text(zones, _selectedAction.Kind == ControlActionKind.Steering ? "Zone au centre (%)" : "Zone au repos (%)");
        Number(zones, calibration.StartDeadzone * 100, 0, 49, 0.5,
            amount => UpdateAxis(axis, current => current with { StartDeadzone = (float)amount / 100 }));
        Text(zones, "Fin de course (%)");
        Number(zones, calibration.EndDeadzone * 100, 0, 49, 0.5,
            amount => UpdateAxis(axis, current => current with { EndDeadzone = (float)amount / 100 }));
        if (_selectedAction.Kind == ControlActionKind.Steering)
        {
            CheckButton invert = new() { Text = "Inverser", ButtonPressed = calibration.Inverted };
            invert.Toggled += value => UpdateAxis(axis, current => current with { Inverted = value });
            zones.AddChild(invert);
        }
    }

    private void UpdateAxis(AxisBinding axis, Func<AxisCalibration, AxisCalibration> update)
    {
        ActionBindings bindings = _draft.GetBindings(_selectedAction);
        if (bindings.Axis is not { } current) return;
        _draft.SetBindings(bindings with { Axis = axis with { Calibration = update(current.Calibration) } });
        ShowValidation();
    }

    private void BuildDigitalBinding(string title, DigitalBinding? binding, BindingSlot slot)
    {
        HBoxContainer row = Row(_actionSlots);
        BindingLabel(row, title, binding is null ? "Non affectée" : DigitalName(binding));
        ActionButton(row, binding is null ? "Affecter" : "Remplacer", () => BeginBinding(slot)).Name =
            slot == BindingSlot.Primary ? "BindPrimary" : "BindSecondary";
        if (binding is null) return;
        if (CanBeHeld(_selectedAction) && !IsKeyboard(binding.Device))
        {
            OptionButton behavior = Choices(row, "Momentané", "Cran maintenu");
            behavior.Select((int)binding.Behavior);
            behavior.ItemSelected += value => SetDigitalBinding(slot, binding with { Behavior = (DigitalBehavior)value });
        }
        ActionButton(row, "Effacer", () => SetDigitalBinding(slot, null));
    }

    private static Label BindingLabel(Node row, string title, string description)
    {
        VBoxContainer labels = Column(row, 2);
        labels.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        Text(labels, title, 14, Muted);
        Label value = Text(labels, description, 14, wrap: true);
        return value;
    }

    private void SetDigitalBinding(BindingSlot slot, DigitalBinding? binding, bool refreshEditor = true)
    {
        ActionBindings current = _draft.GetBindings(_selectedAction);
        SetBinding(slot == BindingSlot.Primary ? current with { Primary = binding } : current with { Secondary = binding }, refreshEditor);
    }

    private void SetBinding(ActionBindings bindings, bool refreshEditor = true)
    {
        _draft.SetBindings(bindings);
        ResetPreview();
        if (refreshEditor) RefreshBindingEditor();
        ShowValidation();
    }

    private void RestoreAction() => SetBinding(DefaultsForDraft().GetBindings(_selectedAction));

    private void RefreshBindingValues(ResolvedControls resolved)
    {
        if (_actionMeter is null) return;
        for (int i = 0; i < _definitions.Length; i++)
        {
            ControlActionDefinition definition = _definitions[i];
            float value = PreviewValue(resolved, definition.Action);
            ActionBindings bindings = _draft.GetBindings(definition.Action);
            bool bound = bindings.Axis is not null || bindings.Primary is not null || bindings.Secondary is not null;
            string display = bound ? $"   {FormatValue(definition.Action, value)}" : "";
            string name = definition.Label + display;
            if (name != _actions.GetItemText(i)) _actions.SetItemText(i, name);
        }
        _actionMeter.Present(_selectedAction, PreviewValue(resolved, _selectedAction));
    }

    private string ActionHint(ControlAction action) => action.Kind switch
    {
        ControlActionKind.Steering when _wizard.Count != 0 =>
            "Réglez la plage de rotation d’une base MOZA dans MOZA Pit House, puis mesurez les deux butées et le centre.",
        ControlActionKind.Steering => "Braquez à gauche, centrez le volant puis braquez à droite dans sa plage de rotation active.",
        ControlActionKind.Handbrake => "Choisissez un effort confortable pour le maximum en jeu.",
        ControlActionKind.Gear when _forwardGearCount is { } count && action.Gear > count =>
            "Affectation conservée dans le profil. Ce rapport est indisponible sur le véhicule actuel.",
        ControlActionKind.Gear => "Placez le levier dans le rapport indiqué. Une touche ou un bouton momentané sélectionne ce rapport à l’appui.",
        ControlActionKind.ShiftUp or ControlActionKind.ShiftDown => "Utilisé en séquentiel. Une palette maintenue ne produit qu’une demande.",
        ControlActionKind.Reverse => "En boîte en H, indiquez si le bouton du levier reste actif dans le cran.",
        ControlActionKind.Neutral => "Affectez une touche ou un bouton dédié pour mettre au point mort.",
        ControlActionKind.Throttle or ControlActionKind.Brake or ControlActionKind.Clutch => "Relâchez la pédale avant de mesurer son maximum.",
        _ => ""
    };

    private void StartWizard()
    {
        _tabs.CurrentTab = BindingsTab;
        StopWizard();
        ControlActionKind[] driving =
        [
            ControlActionKind.Steering, ControlActionKind.SteerLeft, ControlActionKind.SteerRight,
            ControlActionKind.Throttle, ControlActionKind.Brake, ControlActionKind.Clutch, ControlActionKind.Handbrake
        ];
        foreach (ControlActionKind kind in driving) _wizard.Enqueue(kind);
        if (_draft.Transmission == TransmissionMode.Sequential)
        {
            _wizard.Enqueue(ControlActionKind.ShiftUp);
            _wizard.Enqueue(ControlActionKind.ShiftDown);
        }
        if (_draft.Transmission == TransmissionMode.HPattern)
            foreach (ControlActionDefinition definition in _definitions.Where(item =>
                item.Action.Kind == ControlActionKind.Gear && item.Action.Gear <= (_forwardGearCount ?? int.MaxValue)))
                _wizard.Enqueue(definition.Action);
        _wizard.Enqueue(ControlActionKind.Reverse);
        if (_draft.Transmission != TransmissionMode.Automatic) _wizard.Enqueue(ControlActionKind.Neutral);
        foreach (ControlActionKind kind in new[] { ControlActionKind.Reset, ControlActionKind.Camera,
            ControlActionKind.Telemetry, ControlActionKind.FfbSettings })
            _wizard.Enqueue(kind);
        _wizardTotal = _wizard.Count;
        ShowWizardStep();
    }

    private void NextWizardStep()
    {
        if (_wizard.Count == 0) return;
        _wizard.Dequeue();
        if (_wizard.Count != 0)
        {
            ShowWizardStep();
            return;
        }
        StopWizard();
        _tabs.CurrentTab = FeedbackTab;
        _wizardFeedbackContinue.Show();
        _ffbMode.GrabFocus();
    }

    private void ShowWizardStep()
    {
        ControlAction action = _wizard.Peek();
        SelectAction(action);
        _wizardStatus.Text = $"Étape {_wizardTotal - _wizard.Count + 1}/{_wizardTotal} · {ControlCatalog.Get(action).Label}";
        _wizardStatus.Show();
        _wizardSkip.Show();
        _wizardStop.Show();
        _actionSlots.GetChildren().OfType<Control>()
            .SelectMany(row => row.GetChildren().OfType<Button>())
            .FirstOrDefault()?.GrabFocus();
    }

    private void StopWizard()
    {
        _wizard.Clear();
        _wizardStatus.Hide();
        _wizardSkip.Hide();
        _wizardStop.Hide();
        _wizardFeedbackContinue?.Hide();
    }

    private static bool CanBeHeld(ControlAction action) =>
        action.Kind is ControlActionKind.Gear or ControlActionKind.Reverse;

    private static bool IsKeyboard(DeviceIdentity device) =>
        device.Backend == ControlDefaults.KeyboardDevice.Backend;

    private string DigitalName(DigitalBinding binding) =>
        InputName(binding.Device, IsKeyboard(binding.Device) ? InputKind.Key : InputKind.Button, binding.Code);

    private string InputName(DeviceIdentity identity, InputKind kind, int code)
    {
        ControlDevice? device = DeviceMatcher.Resolve(identity, _host.Devices).Device;
        InputElement? element = device?.Inputs.FirstOrDefault(input => input.Kind == kind && input.Code == code);
        string fallback = kind switch
        {
            InputKind.Key => OS.GetKeycodeString((Key)code),
            InputKind.Axis => $"Axe {code}",
            _ => $"Bouton {code}"
        };
        return $"{device?.Identity.Name ?? identity.Name} · {element?.Name ?? fallback}";
    }

    private static OptionButton Choices(Node parent, params string[] choices)
    {
        OptionButton options = new();
        foreach (string choice in choices) options.AddItem(choice);
        parent.AddChild(options);
        return options;
    }

    private static SpinBox Number(Node parent, double value, double min, double max, double step, Action<double> change)
    {
        SpinBox number = new() { MinValue = min, MaxValue = max, Step = step, Value = value };
        number.ValueChanged += amount => change(amount);
        parent.AddChild(number);
        return number;
    }

    private static ProgressBar Meter(Node parent, double min = 0)
    {
        ProgressBar bar = new()
        {
            MinValue = min, MaxValue = 1, Step = 0.001, ShowPercentage = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new(64, 11)
        };
        bar.AddThemeStyleboxOverride("fill", Box(Accent, 0));
        bar.AddThemeStyleboxOverride("background", Box(Panel, 0));
        parent.AddChild(bar);
        return bar;
    }

    private static string FormatValue(ControlAction action, float value) => action.Kind == ControlActionKind.Steering
        ? $"{value * 100:+0;-0;0} %"
        : $"{value * 100:0} %";
}
