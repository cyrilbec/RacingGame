using Avalonia;
using Avalonia.Controls;
using RacingGame.Host;

namespace RacingGame.Launcher;

/// <summary>Volet « Aperçu » : direction, pédales, boîte en H, rapports, diagnostic, confirmation de position.</summary>
internal sealed class ControlsPreview : UserControl
{
    private readonly IHostControls _controls;
    private readonly ProgressBar _steering = new() { Minimum = -1, Maximum = 1, Width = 300 };
    private readonly ProgressBar _throttle = Bar(), _brake = Bar(), _clutch = Bar(), _handbrake = Bar();
    private readonly TextBlock _position = new(), _gears = new(), _diagnostic = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly Button _confirm;

    public ControlsPreview(IHostControls controls)
    {
        _controls = controls;
        _confirm = ControlsUi.Btn("Confirmer la position", _controls.ConfirmGearPosition);
        StackPanel root = new() { Spacing = 6, Margin = new Thickness(12) };
        root.Children.Add(ControlsUi.Row(ControlsUi.Label("Direction", 120), _steering));
        root.Children.Add(ControlsUi.Row(ControlsUi.Label("Accélérateur", 120), _throttle));
        root.Children.Add(ControlsUi.Row(ControlsUi.Label("Frein", 120), _brake));
        root.Children.Add(ControlsUi.Row(ControlsUi.Label("Embrayage", 120), _clutch));
        root.Children.Add(ControlsUi.Row(ControlsUi.Label("Frein à main", 120), _handbrake));
        root.Children.Add(ControlsUi.Title("Boîte"));
        root.Children.Add(_position);
        root.Children.Add(_gears);
        root.Children.Add(_diagnostic);
        root.Children.Add(_confirm);
        Content = new ScrollViewer { Content = root };
    }

    private static ProgressBar Bar() => new() { Minimum = 0, Maximum = 1, Width = 300 };

    public void Tick()
    {
        HostDrivingPreview p = _controls.Preview;
        _steering.Value = p.Steering;
        _throttle.Value = p.Throttle;
        _brake.Value = p.Brake;
        _clutch.Value = p.Clutch;
        _handbrake.Value = p.Handbrake;
        _position.Text = p.HPatternPosition is int pos ? $"Position de la boîte en H : {pos}" : "";
        _gears.Text = $"Rapport demandé : {Show(p.RequestedGear)} — rapport engagé : {Show(p.EngagedGear)}";
        _diagnostic.Text = p.GearDiagnostic ?? "";
        _confirm.IsVisible = p.GearConfirmationRequired;
    }

    private static string Show(int? gear) => gear?.ToString() ?? "—";
}
