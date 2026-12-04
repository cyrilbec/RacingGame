using System.Diagnostics;
using Godot;
using RacingGame.Controls;
using RacingGame.ForceFeedback;
using RacingGame.Host;

namespace RacingGame.Client.Controls;

/// <summary>
/// Autoload Godot de la commande : relaie focus, touches, souris et image vers le <see cref="ControlsService"/> composé par
/// <c>GameHost</c> (profils, périphériques, retour de force, pilotage). Le client n'en crée plus. Raccord temporaire : les membres
/// ci-dessous servent encore l'interface (écran des commandes, panneau FFB) et les scripts de vérification.
/// </summary>
public partial class ControlsHost : Node
{
    /// <summary>Partie en cours : touches et focus passent par elle ; sans partie, directement par le service.</summary>
    internal GameHost? Game { get; set; }

    /// <summary>Vrai quand un panneau d'interface du client a le focus : la souris n'est alors pas transmise (les boutons sont relâchés).</summary>
    internal Func<bool>? PointerBlocked { get; set; }

    public static ControlsHost Get(Node context) => context.GetNode<ControlsHost>("/root/ControlsHost");

    /// <summary>Service de la partie en cours (celui que <c>GameHost</c> compose) ; lève une exception sans partie composée.</summary>
    internal ControlsService Service => Game?.Controls ?? throw new InvalidOperationException("Aucune partie en cours.");

    /// <summary>Per-vehicle cockpit, seat, FOV and mirror settings.</summary>
    public VehicleSettingsSession Cockpit => Service.Cockpit;
    public ProfileLibrary Library => Service.Library;
    public ControlProfile ActiveProfile => Service.ActiveProfile;
    public IReadOnlyList<DeviceSample> Samples => Service.Samples;
    public IReadOnlyList<ControlDevice> Devices => Service.Devices;
    public int SimulationHz => Service.SimulationRate.FrequencyHz;
    public int FeedbackHz => Service.ForceFeedbackRate.FrequencyHz;
    public int EffectiveFeedbackHz => Service.ForceFeedbackRate.EffectiveFrequencyHz(Service.SimulationRate);
    public string FeedbackStatus => Service.FeedbackStatus;
    public string? InputStatus => Service.InputStatus;
    public bool IsFeedbackTestRunning => Service.IsFeedbackTestRunning;
    public bool IsFocused => Service.IsFocused;
    public bool IsGearConfirmationRequired => Service.IsGearConfirmationRequired;
    public int? EngagedGear => Service.EngagedGear;
    public int? RequestedGear => Service.RequestedGear;
    public string? ProfileNotice => Service.ProfileNotice;
    public string? GearDiagnostic => Service.GearDiagnostic;
    internal ForceFeedbackRuntime Feedback => Service.Feedback;
    internal bool IsEditing => Service.IsEditing;

    internal Error SetSimulationRate(int frequencyHz) => Service.SetSimulationRate(frequencyHz) ? Error.Ok : Error.Failed;
    internal Error SetForceFeedbackRate(int frequencyHz) => Service.SetForceFeedbackRate(frequencyHz) ? Error.Ok : Error.Failed;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Window window = GetWindow();
        window.FocusEntered += OnFocusEntered;
        window.FocusExited += OnFocusExited;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) Game?.Controls.Flush();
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

    private void ForwardPointer(GameHost host, InputEvent @event)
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

    public override void _Process(double delta) => Game?.Controls.Update(delta);

    private void OnFocusEntered() => SetFocused(true);
    private void OnFocusExited() => SetFocused(false);

    private void SetFocused(bool focused) => Game?.SetFocused(focused);

    public void BeginEditing() => Service.BeginEditing();
    public void EndEditing() => Service.EndEditing();
    public string? Apply(ControlProfile draft) => Service.Apply(draft);
    internal void SetGain(int gain) => Service.SetGain(gain);
    internal void SetFeedbackSettings(Func<ForceFeedbackSettings, ForceFeedbackSettings> edit) => Service.SetFeedbackSettings(edit);
    internal void SetFeedbackProcessor(string id) => Service.SetFeedbackProcessor(id);
    internal IReadOnlyList<(string Id, string DisplayName, bool UsesMixSettings)> FeedbackProcessors => Service.FeedbackProcessors;
    public string? StartFeedbackTest(ControlProfile draft) => Service.StartFeedbackTest(draft);
    public void StopFeedbackTest() => Service.StopFeedbackTest();
    public void ConfirmGearPosition() => Service.ConfirmGearPosition();
    public string GetFeedbackStatus(ControlProfile draft) => Service.GetFeedbackStatus(draft);

    /// <summary>Applies a copy of the active profile under another name, for GDScript checks. Returns an error message or null.</summary>
    public string? DuplicateActiveProfileNamed(string name) => Service.DuplicateActiveProfileNamed(name);

    /// <summary>Flushes, then reloads the vehicle settings from disk, as after a restart.</summary>
    public void ReloadVehicleSettings() => Service.ReloadVehicleSettings();

    /// <summary>Selection sent to the solver, for GDScript checks: -1 (or NaN for the bias) means the vehicle's default.</summary>
    public Godot.Collections.Dictionary DescribeCockpit()
    {
        var selection = Cockpit.Selection;
        return new()
        {
            ["abs"] = selection.AbsLevel ?? -1, ["tc"] = selection.TcLevel ?? -1,
            ["bias"] = selection.BrakeBiasOffsetPercent ?? float.NaN, ["map"] = selection.EngineMap ?? -1,
            ["throttle"] = selection.ThrottleLevel ?? -1
        };
    }

    /// <summary>Applies a cockpit action by its <see cref="ControlActionKind"/> name, for GDScript checks.</summary>
    public string AdjustCockpitNamed(string action) => Cockpit.AdjustCockpit(Enum.Parse<ControlActionKind>(action)) ?? "";

    /// <summary>Applies a seat action by its <see cref="ControlActionKind"/> name, for GDScript checks.</summary>
    public void AdjustSeatNamed(string action) => Cockpit.AdjustSeat(Enum.Parse<ControlActionKind>(action));

    /// <summary>Sets a mirror's turn, for GDScript checks (0 left, 1 right, 2 centre).</summary>
    public void SetMirrorNamed(int mirror, float yawDegrees, float pitchDegrees) =>
        Cockpit.SetMirror((MirrorId)Math.Clamp(mirror, 0, 2), yawDegrees, pitchDegrees);
}
