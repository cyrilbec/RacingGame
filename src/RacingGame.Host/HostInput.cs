namespace RacingGame.Host;

/// <summary>Périphériques simulés pilotables par une vérification (fixtures : base, rim, pedals, handbrake, shifter).</summary>
public sealed class HostSimulatedControls : IHostSimulatedControls
{
    private static readonly (string Id, string Name, RacingGame.Controls.InputElement[] Inputs)[] Fixtures =
    [
        ("base", "Base de direction simulée", [Axis(0, "Direction", -32768, 32767)]),
        ("rim", "Palettes et boutons simulés", [Button(0, "Palette +"), Button(1, "Palette −"), Button(2, "Bouton"), Button(3, "Démarreur")]),
        ("pedals", "Pédalier simulé", [Axis(0, "Accélérateur"), Axis(1, "Frein"), Axis(2, "Embrayage")]),
        ("handbrake", "Frein à main simulé", [Axis(0, "Force")]),
        ("shifter", "Boîte en H simulée", Enumerable.Range(1, 7)
            .Select(gear => Button(gear, gear == 7 ? "Marche arrière" : $"Rapport {gear}")).ToArray())
    ];

    private readonly HashSet<string> _connected = [];

    internal HostSimulatedControls()
    {
        foreach (var fixture in Fixtures) SetConnected(fixture.Id, true);
    }

    internal RacingGame.Controls.SimulatedControlBackend Backend { get; } = new();

    public void SetConnected(string fixture, bool connected)
    {
        var item = Fixtures.First(f => f.Id == fixture);
        if (connected && _connected.Add(fixture))
        {
            Backend.Connect(new RacingGame.Controls.ControlDevice(
                new(RacingGame.Controls.SimulatedControlBackend.BackendId, item.Id, item.Id, item.Name), item.Inputs,
                fixture == "base" ? [new RacingGame.Controls.FfbActuator(0, "Direction")] : []));
            if (fixture == "base") SetAxis(fixture, 0, 0);
        }
        else if (!connected && _connected.Remove(fixture))
            Backend.Disconnect(fixture);
    }

    public void SetAxis(string fixture, int code, float value) =>
        Backend.SetInput(fixture, RacingGame.Controls.InputKind.Axis, code, value);

    public void SetButton(string fixture, int code, bool down) =>
        Backend.SetInput(fixture, RacingGame.Controls.InputKind.Button, code, down ? 1f : 0f);

    private static RacingGame.Controls.InputElement Axis(int code, string name, float min = 0, float max = 65535) =>
        new(RacingGame.Controls.InputKind.Axis, code, name, min, max);

    private static RacingGame.Controls.InputElement Button(int code, string name) =>
        new(RacingGame.Controls.InputKind.Button, code, name, 0, 1);
}
