using Godot;

namespace RacingGame.Client.Godot.Controls;

/// <summary>Relais des scripts de vérification vers les périphériques simulés de l'hôte (<c>IGameSession.SetSimulated*</c>).</summary>
public partial class ControlsSimulation : Node
{
    private RacingGame.Host.IGameSession? Game => GetParent<ControlsHost>().Game;

    public void SetConnected(string instance, bool connected) => Game?.SetSimulatedConnected(instance, connected);

    public void SetAxis(string instance, int code, double value) => Game?.SetSimulatedAxis(instance, code, (float)value);

    public void SetButton(string instance, int code, bool pressed) => Game?.SetSimulatedButton(instance, code, pressed);
}
