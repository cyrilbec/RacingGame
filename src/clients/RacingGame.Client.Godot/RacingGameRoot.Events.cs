using Godot;
using RacingGame.Client.Godot.Gameplay;
using RacingGame.Client.Godot.Vehicle;
using RacingGame.Host;

namespace RacingGame.Client.Godot;

// Events of the host: notices, cockpit messages, simulation fault, quit and report captures.
public partial class RacingGameRoot
{
    private ReportCapture? _reportCapture;

    private void RunEvent(in HostEvent e, VehicleView car)
    {
        switch ((HostEventKind)e.Kind)
        {
            case HostEventKind.QuitRequested: GetTree().Quit(); break;
            case HostEventKind.Notice: _hud?.ShowNotice(e.Text.Text()); break;
            case HostEventKind.ReportCapture: CaptureReport((int)e.Value); break;
            case HostEventKind.Cockpit: OnCockpitMessage(e.Text.Text()); break;
            case HostEventKind.SimulationFault: _hud?.ShowFault(e.Text.Text(), _view.Health.FaultTick); break;
            case HostEventKind.Action:
                // Le panneau de télémétrie suit FrameView.TelemetryPanelVisible : l'événement ne sert pas à l'affichage.
                break;
        }
    }

    private void OnCockpitMessage(string message) => _car?.NotifyDisplay(message, Time.GetTicksUsec() / 1e6);

    private void CaptureReport(int serial)
    {
        if (_host?.Info.ReportDirectory is not { } reports) return;
        if (_reportCapture is null) AddChild(_reportCapture = new ReportCapture { Name = "ReportCapture" });
        _ = _reportCapture.CaptureAsync(reports, serial);
    }
}
