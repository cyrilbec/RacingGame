using Godot;
using RacingGame.Controls;

namespace RacingGame.Client.Controls;

/// <summary>Scriptable devices for the headless Godot command-screen scenarios.</summary>
public partial class ControlsSimulation : Node
{
    internal SimulatedControlBackend Backend { get; } = new();

    private static readonly (string Id, string Name, InputElement[] Inputs)[] Fixtures =
    [
        ("base", "Base de direction simulée", [Axis(0, "Direction", -32768, 32767)]),
        ("rim", "Palettes et boutons simulés", [Button(0, "Palette +"), Button(1, "Palette −"), Button(2, "Bouton"), Button(3, "Démarreur")]),
        ("pedals", "Pédalier simulé", [Axis(0, "Accélérateur"), Axis(1, "Frein"), Axis(2, "Embrayage")]),
        ("handbrake", "Frein à main simulé", [Axis(0, "Force")]),
        ("shifter", "Boîte en H simulée", Enumerable.Range(1, 7)
            .Select(gear => Button(gear, gear == 7 ? "Marche arrière" : $"Rapport {gear}")).ToArray())
    ];

    private readonly HashSet<string> _connected = [];

    public override void _Ready()
    {
        foreach (var fixture in Fixtures) SetConnected(fixture.Id, true);
    }

    public void SetConnected(string instance, bool connected)
    {
        var fixture = Fixtures.First(item => item.Id == instance);
        if (connected && _connected.Add(instance))
        {
            var device = new ControlDevice(new(SimulatedControlBackend.BackendId, fixture.Id, fixture.Id, fixture.Name),
                fixture.Inputs, instance == "base" ? [new FfbActuator(0, "Direction")] : []);
            Backend.Connect(device);
            if (instance == "base") SetAxis(instance, 0, 0);
        }
        else if (!connected && _connected.Remove(instance))
            Backend.Disconnect(instance);
    }

    public void SetAxis(string instance, int code, double value) => Backend.SetInput(instance, InputKind.Axis, code, (float)value);

    public void SetButton(string instance, int code, bool pressed) =>
        Backend.SetInput(instance, InputKind.Button, code, pressed ? 1f : 0f);

    private static InputElement Axis(int code, string name, float min = 0, float max = 65535) =>
        new(InputKind.Axis, code, name, min, max);

    private static InputElement Button(int code, string name) => new(InputKind.Button, code, name, 0, 1);
}
