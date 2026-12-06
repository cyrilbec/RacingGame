using System.Diagnostics;
using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Controls;

/// <summary>
/// Autoload Godot : transmet à l'hôte la fenêtre (focus), les touches, la souris et la mise à jour des commandes.
/// Aucune règle ni réglage : l'hôte décide de tout. Les méthodes de vérification (scripts) passent par l'API de <see cref="IGameSession"/>.
/// </summary>
public partial class ControlsHost : Node
{
    /// <summary>Partie en cours : touches, focus et souris passent par elle.</summary>
    internal IGameSession? Game { get; set; }

    /// <summary>Vrai quand un panneau d'interface du client a le focus : la souris n'est alors pas transmise (les boutons sont relâchés).</summary>
    internal Func<bool>? PointerBlocked { get; set; }

    public static ControlsHost Get(Node context) => context.GetNode<ControlsHost>("/root/ControlsHost");

    /// <summary>État brut d'une touche physique, transmis à l'hôte (seul endroit du client qui lit le clavier).</summary>
    internal static bool IsKeyDown(int physicalKeycode) => Input.IsPhysicalKeyPressed((Key)physicalKeycode);

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Window window = GetWindow();
        window.FocusEntered += OnFocusEntered;
        window.FocusExited += OnFocusExited;
        if (DisplayServer.GetName() == "headless" && OS.GetCmdlineUserArgs().Contains("--controls-simulator", StringComparer.Ordinal))
            AddChild(new ControlsSimulation { Name = "ControlsSimulation" });
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) Game?.FlushControls();
    }

    public override void _ExitTree()
    {
        GetWindow().FocusEntered -= OnFocusEntered;
        GetWindow().FocusExited -= OnFocusExited;
    }

    public override void _Input(InputEvent @event)
    {
        if (Game is not { } host) return;
        if (@event is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: not Key.None } key)
            host.NotifyKeyPress((int)key.PhysicalKeycode, Stopwatch.GetTimestamp());
        else ForwardPointer(host, @event);
    }

    private void ForwardPointer(IGameSession host, InputEvent @event)
    {
        if (PointerBlocked?.Invoke() == true)
        {
            host.NotifyPointer(HostPointerEvent.SecondaryUp, 0f, 0f);
            host.NotifyPointer(HostPointerEvent.MiddleUp, 0f, 0f);
            return;
        }
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } right:
                host.NotifyPointer(right.Pressed ? HostPointerEvent.SecondaryDown : HostPointerEvent.SecondaryUp, 0f, 0f);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Middle } middle:
                host.NotifyPointer(middle.Pressed ? HostPointerEvent.MiddleDown : HostPointerEvent.MiddleUp, 0f, 0f);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel:
                host.NotifyPointer(HostPointerEvent.Wheel, 0f, (wheel.ButtonIndex == MouseButton.WheelUp ? 1f : -1f) * Math.Max(1f, wheel.Factor));
                break;
            case InputEventMouseMotion motion:
                host.NotifyPointer(HostPointerEvent.Move, motion.Relative.X, motion.Relative.Y);
                break;
        }
    }

    public override void _Process(double delta) => Game?.UpdateControls(delta);

    private void OnFocusEntered() => SetFocused(true);
    private void OnFocusExited() => SetFocused(false);

    private void SetFocused(bool focused) => Game?.SetFocused(focused);

    /// <summary>Applies a copy of the active profile under another name, for GDScript checks. Returns an error message or null.</summary>
    public string? DuplicateActiveProfileNamed(string name) => Game?.DuplicateActiveProfileNamed(name);

    /// <summary>Flushes, then reloads the vehicle settings from disk, as after a restart.</summary>
    public void ReloadVehicleSettings()
    {
        Game?.FlushControls();
        Game?.Settings.ReloadVehicleSettings();
    }

    /// <summary>Selection sent to the solver, for GDScript checks: -1 (or NaN for the bias) means the vehicle's default.</summary>
    public global::Godot.Collections.Dictionary DescribeCockpit()
    {
        UserSettingsView selection = Game!.Settings.Vehicle;
        return new()
        {
            ["abs"] = selection.AbsLevel ?? -1, ["tc"] = selection.TcLevel ?? -1,
            ["bias"] = selection.BrakeBiasOffsetPercent ?? float.NaN, ["map"] = selection.EngineMap ?? -1,
            ["throttle"] = selection.ThrottleLevel ?? -1
        };
    }

    /// <summary>Applies a cockpit action by its control-action name, for GDScript checks.</summary>
    public string AdjustCockpitNamed(string action) => Game!.AdjustCockpitNamed(action);

    /// <summary>Applies a seat action by its control-action name, for GDScript checks.</summary>
    public void AdjustSeatNamed(string action) => Game!.AdjustSeatNamed(action);

    /// <summary>Sets a mirror's turn, for GDScript checks (0 left, 1 right, 2 centre).</summary>
    public void SetMirrorNamed(int mirror, float yawDegrees, float pitchDegrees) =>
        Game!.Settings.SetMirror((HostMirror)Math.Clamp(mirror, 0, 2), yawDegrees, pitchDegrees);
}
