using Godot;

namespace RacingGame.Client.Godot.Controls;

/// <summary>Relais des scripts de vérification vers les périphériques simulés de l'hôte (<c>IGameSession.SimulatedControls</c>).</summary>
public partial class ControlsSimulation : Node
{
    private RacingGame.Host.IHostSimulatedControls? Simulated => GetParent<ControlsHost>().Game?.SimulatedControls;

    public void SetConnected(string instance, bool connected) => Simulated?.SetConnected(instance, connected);

    public void SetAxis(string instance, int code, double value) => Simulated?.SetAxis(instance, code, (float)value);

    public void SetButton(string instance, int code, bool pressed) => Simulated?.SetButton(instance, code, pressed);
}
