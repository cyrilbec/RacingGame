using Avalonia;
using Avalonia.Controls;
using RacingGame.Host;

namespace RacingGame.Launcher;

/// <summary>Volet « Périphériques » : inventaire, valeurs en direct, problèmes d'association.</summary>
internal sealed class ControlsDevices : UserControl
{
    private readonly IHostControls _controls;
    private readonly Action<HostControlsResult> _report;
    private readonly StackPanel _body = new() { Spacing = 4, Margin = new Thickness(12) };
    private readonly List<(string Id, IReadOnlyList<ProgressBar> Bars)> _live = [];
    private long _revision = -1;

    public ControlsDevices(IHostControls controls, Action<HostControlsResult> report)
    {
        _controls = controls;
        _report = report;
        Content = new ScrollViewer { Content = _body };
    }

    public void Tick()
    {
        if (_controls.Revision != _revision)
        {
            _revision = _controls.Revision;
            Rebuild();
        }
        foreach ((string id, IReadOnlyList<ProgressBar> bars) in _live)
        {
            ReadOnlyMemory<float> values = _controls.GetSample(id).Values;
            for (int i = 0; i < bars.Count && i < values.Length; i++) bars[i].Value = values.Span[i];
        }
    }

    private void Rebuild()
    {
        _body.Children.Clear();
        _live.Clear();
        if (_controls.IsSuspended)
        {
            _body.Children.Add(new TextBlock { Text = "Périphériques rendus au jeu." });
            return;
        }
        if (_controls.InputStatus is { Length: > 0 } status) _body.Children.Add(new TextBlock { Text = status, Opacity = 0.7 });
        IReadOnlyList<HostDeviceIssue> issues = _controls.Issues;
        if (issues.Count > 0) _body.Children.Add(ControlsUi.Title("Problèmes d'association"));
        for (int i = 0; i < issues.Count; i++) AddIssue(i, issues[i]);
        _body.Children.Add(ControlsUi.Title("Périphériques"));
        foreach (HostDevice device in _controls.Devices) AddDevice(device);
    }

    private void AddIssue(int index, HostDeviceIssue issue)
    {
        _body.Children.Add(new TextBlock { Text = issue.ProfileDeviceName + " : " + issue.Message, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        StackPanel row = ControlsUi.Row(ControlsUi.Btn("Identifier", () => _controls.BeginIdentification(index)));
        foreach (string id in issue.CandidateDeviceIds)
        {
            string name = _controls.Devices.FirstOrDefault(d => d.Id == id)?.Name ?? id;
            row.Children.Add(ControlsUi.Btn("Transférer vers " + name, () => _report(_controls.TransferDevice(index, id))));
        }
        _body.Children.Add(row);
    }

    private void AddDevice(HostDevice device)
    {
        string suffix = (device.IsAvailable ? "" : " (indisponible)") + (device.HasForceFeedback ? " — retour de force" : "");
        _body.Children.Add(new TextBlock { Text = device.Name + suffix, FontWeight = Avalonia.Media.FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
        List<ProgressBar> bars = [];
        foreach (HostInputInfo input in device.Inputs)
        {
            ProgressBar bar = new() { Minimum = 0, Maximum = 1, Width = 200 };
            bars.Add(bar);
            _body.Children.Add(ControlsUi.Row(ControlsUi.Label(input.Name + (input.IsAxis ? " (axe)" : ""), 220), bar));
        }
        _live.Add((device.Id, bars));
    }
}
