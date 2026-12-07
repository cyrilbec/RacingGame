using Avalonia;
using Avalonia.Controls;
using RacingGame.Host;

namespace RacingGame.Launcher;

/// <summary>Volet « Affectations » : groupe <c>controls</c>, assistant, actions, détail d'une action.</summary>
internal sealed class ControlsAssignments : UserControl
{
    private readonly IHostControls _controls;
    private readonly Action<HostControlsResult> _report;
    private readonly OptionReader _options;
    private readonly ListBox _list = new() { MaxHeight = 260 };
    private readonly StackPanel _detail = new() { Spacing = 6 };
    private IReadOnlyList<HostActionInfo> _actions = [];
    private long _revision = -1;
    private bool _updating;

    public ControlsAssignments(IHostControls controls, IOptionCatalog catalog, Action<HostControlsResult> report)
    {
        _controls = controls;
        _report = report;
        _options = new OptionReader(catalog, ["controls"]);
        _list.SelectionChanged += (_, _) => { if (!_updating) RebuildDetail(); };
        StackPanel root = new() { Spacing = 6, Margin = new Thickness(12) };
        root.Children.Add(_options);
        root.Children.Add(ControlsUi.Btn("Assistant de configuration", _controls.StartWizard));
        root.Children.Add(ControlsUi.Title("Actions"));
        root.Children.Add(_list);
        root.Children.Add(_detail);
        Content = new ScrollViewer { Content = root };
    }

    public void Tick()
    {
        _options.Tick();
        if (_controls.Revision == _revision) return;
        _revision = _controls.Revision;
        _updating = true;
        string? selected = Selected?.Id;
        _actions = _controls.Actions;
        _list.ItemsSource = _actions.Select(a => a.Group + " — " + a.Label).ToArray();
        int index = selected is null ? -1 : _actions.ToList().FindIndex(a => a.Id == selected);
        _list.SelectedIndex = index;
        _updating = false;
        RebuildDetail();
    }

    private HostActionInfo? Selected => _list.SelectedIndex >= 0 && _list.SelectedIndex < _actions.Count ? _actions[_list.SelectedIndex] : null;

    private void RebuildDetail()
    {
        _detail.Children.Clear();
        HostActionInfo? action = Selected;
        if (action is null) return;
        HostActionBindings b = _controls.GetBindings(action.Id);
        _detail.Children.Add(ControlsUi.Title(action.Label));
        if (action.IsAxis) _detail.Children.Add(SlotRow(action, HostBindingSlot.Axis, "Axe", b.Axis, false));
        _detail.Children.Add(SlotRow(action, HostBindingSlot.Primary, "Principale", b.Primary, action.CanHold));
        _detail.Children.Add(SlotRow(action, HostBindingSlot.Secondary, "Secondaire", b.Secondary, action.CanHold));
        if (action.IsAxis) AddAxisTuning(action, b);
        _detail.Children.Add(ControlsUi.Btn("Restaurer cette commande", () => _report(_controls.RestoreAction(action.Id))));
    }

    private Control SlotRow(HostActionInfo action, HostBindingSlot slot, string name, HostBindingView? view, bool canHold)
    {
        StackPanel row = ControlsUi.Row(
            ControlsUi.Label(name, 100),
            ControlsUi.Label(view?.Label ?? "—", 260),
            ControlsUi.Btn("Capturer", () => _controls.BeginCapture(action.Id, slot)),
            ControlsUi.Btn("Effacer", () => _report(_controls.ClearBinding(action.Id, slot))));
        if (view is not null && canHold)
        {
            CheckBox held = new() { Content = "Cran maintenu", IsChecked = view.Held };
            held.IsCheckedChanged += (_, _) => _report(_controls.SetBindingBehavior(action.Id, slot, held.IsChecked == true));
            row.Children.Add(held);
        }
        return row;
    }

    private void AddAxisTuning(HostActionInfo action, HostActionBindings b)
    {
        NumericUpDown start = new() { Value = (decimal)b.StartDeadzone, Increment = 0.01m, Width = 130, FormatString = "0.##" };
        NumericUpDown end = new() { Value = (decimal)b.EndDeadzone, Increment = 0.01m, Width = 130, FormatString = "0.##" };
        CheckBox inverted = new() { Content = "Inverser", IsChecked = b.Inverted };
        void Apply() => _report(_controls.SetAxisTuning(action.Id, (float)(start.Value ?? 0), (float)(end.Value ?? 0), inverted.IsChecked == true));
        start.ValueChanged += (_, _) => Apply();
        end.ValueChanged += (_, _) => Apply();
        inverted.IsCheckedChanged += (_, _) => Apply();
        _detail.Children.Add(ControlsUi.Row(ControlsUi.Label("Zone morte début", 140), start, ControlsUi.Label("fin", 30), end, inverted));
        _detail.Children.Add(ControlsUi.Btn("Recalibrer", () => _controls.BeginCalibration(action.Id)));
    }
}
