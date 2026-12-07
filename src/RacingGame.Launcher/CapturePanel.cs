using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using RacingGame.Host;

namespace RacingGame.Launcher;

/// <summary>Fenêtre de capture : affiche <see cref="HostCaptureState"/> (consigne, candidats, mesure, conflit). Aucune minuterie.</summary>
internal sealed class CapturePanel : UserControl
{
    private readonly IHostControls _controls;
    private readonly Action<HostControlsResult> _report;
    private readonly StackPanel _body = new() { Spacing = 6 };
    private readonly List<ProgressBar> _levels = [];
    private (HostCapturePhase, string, int, int, string?) _key;

    public CapturePanel(IHostControls controls, Action<HostControlsResult> report)
    {
        _controls = controls;
        _report = report;
        Content = new Border
        {
            BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
            Margin = new Thickness(12, 4), Padding = new Thickness(10), Child = _body,
        };
        IsVisible = false;
    }

    public void Tick()
    {
        HostCaptureState state = _controls.Capture;
        IsVisible = state.Phase != HostCapturePhase.Idle;
        if (!IsVisible) { _key = default; return; }
        var key = (state.Phase, state.Prompt, state.Candidates.Count, state.MeasureStep, state.ConflictActionId);
        if (key != _key) { _key = key; Rebuild(state); }
        for (int i = 0; i < _levels.Count && i < state.Candidates.Count; i++) _levels[i].Value = state.Candidates[i].Level;
    }

    private void Rebuild(HostCaptureState state)
    {
        _body.Children.Clear();
        _levels.Clear();
        _body.Children.Add(new TextBlock { Text = state.Prompt, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        if (state.Phase == HostCapturePhase.Choose)
        {
            for (int i = 0; i < state.Candidates.Count; i++)
            {
                int index = i;
                HostCaptureCandidate c = state.Candidates[i];
                StackPanel row = new() { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8 };
                row.Children.Add(new TextBlock { Text = c.Label, Width = 220, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
                ProgressBar bar = new() { Minimum = 0, Maximum = 1, Width = 160, Value = c.Level };
                _levels.Add(bar);
                row.Children.Add(bar);
                row.Children.Add(ControlsUi.Btn("Choisir", () => _controls.ChooseCandidate(index, false)));
                if (c.CanHold) row.Children.Add(ControlsUi.Btn("Choisir (cran maintenu)", () => _controls.ChooseCandidate(index, true)));
                _body.Children.Add(row);
            }
        }
        if (state.Phase == HostCapturePhase.Measure)
        {
            _body.Children.Add(new TextBlock { Text = $"Point {state.MeasureStep} sur {state.MeasureSteps}" });
            _body.Children.Add(ControlsUi.Btn("Valider ce point", _controls.ConfirmMeasure));
        }
        if (state.Phase == HostCapturePhase.Conflict)
        {
            _body.Children.Add(new TextBlock { Text = $"Déjà utilisé par : {state.ConflictActionId}" });
            StackPanel row = new() { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8 };
            row.Children.Add(ControlsUi.Btn("Remplacer", () => _report(_controls.ResolveConflict(true))));
            row.Children.Add(ControlsUi.Btn("Abandonner", () => _report(_controls.ResolveConflict(false))));
            _body.Children.Add(row);
        }
        else _body.Children.Add(ControlsUi.Btn("Annuler", _controls.CancelCapture));
    }
}
