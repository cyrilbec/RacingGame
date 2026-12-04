namespace RacingGame.Controls;

public enum TransmissionMode { Automatic, Sequential, HPattern }
public enum ClutchMode { Assisted, Manual }

public enum ControlActionKind
{
    Steering, SteerLeft, SteerRight, Throttle, Brake, Clutch, Handbrake,
    Reverse, ShiftUp, ShiftDown, Neutral, Gear, Reset, Camera, Telemetry, FfbSettings, StartEngine, ToggleInputHud,
    ActiveAero, FovIncrease, FovDecrease,
    SeatForward, SeatBackward, SeatUp, SeatDown, SeatPitchUp, SeatPitchDown, SeatReset,
    PitLimiter,
    LookLeft, LookRight, LookBack,
    AbsIncrease, AbsDecrease, TcIncrease, TcDecrease, BrakeBiasForward, BrakeBiasRearward,
    EngineMapNext, EngineMapPrevious, DashboardPageNext, DashboardPagePrevious,
    ThrottleShapeIncrease, ThrottleShapeDecrease,
    FreeCamera,
    WiperModeCycle, WiperSweep, RainLightToggle,
    SuspensionHub,
    FfbTuneNext, FfbTunePrevious, FfbTuneIncrease, FfbTuneDecrease
}

public readonly record struct ControlAction(ControlActionKind Kind, int Gear = 0)
{
    public static ControlAction ForGear(int gear) => gear == -1
        ? new(ControlActionKind.Reverse)
        : new(ControlActionKind.Gear, gear);

    public static implicit operator ControlAction(ControlActionKind kind) => new(kind);
}

[Flags]
public enum ControlModes { Automatic = 1, Sequential = 2, HPattern = 4, All = 7 }

public sealed record ControlActionDefinition(
    ControlAction Action, string Label, bool AcceptsAxis, bool AcceptsDigital, ControlModes Modes)
{
    public bool IsAvailable(TransmissionMode mode) => mode switch
    {
        TransmissionMode.Automatic => Modes.HasFlag(ControlModes.Automatic),
        TransmissionMode.Sequential => Modes.HasFlag(ControlModes.Sequential),
        TransmissionMode.HPattern => Modes.HasFlag(ControlModes.HPattern),
        _ => false
    };
}

public static class ControlCatalog
{
    private static readonly ControlActionDefinition[] Actions =
    [
        new(ControlActionKind.Steering, "Direction", true, false, ControlModes.All),
        new(ControlActionKind.SteerLeft, "Braquer à gauche", false, true, ControlModes.All),
        new(ControlActionKind.SteerRight, "Braquer à droite", false, true, ControlModes.All),
        new(ControlActionKind.Throttle, "Accélérer", true, true, ControlModes.All),
        new(ControlActionKind.Brake, "Freiner", true, true, ControlModes.All),
        new(ControlActionKind.Clutch, "Embrayage", true, true, ControlModes.All),
        new(ControlActionKind.StartEngine, "Démarrer le moteur", false, true, ControlModes.All),
        new(ControlActionKind.ActiveAero, "Aéro active · maintenir", false, true, ControlModes.All),
        new(ControlActionKind.PitLimiter, "Limiteur de vitesse de stand · basculer", false, true, ControlModes.All),
        new(ControlActionKind.Handbrake, "Frein à main", true, true, ControlModes.All),
        new(ControlActionKind.Reverse, "Marche arrière", false, true, ControlModes.All),
        new(ControlActionKind.ShiftUp, "Monter un rapport", false, true, ControlModes.Sequential),
        new(ControlActionKind.ShiftDown, "Descendre un rapport", false, true, ControlModes.Sequential),
        new(ControlActionKind.Neutral, "Point mort", false, true, ControlModes.Sequential | ControlModes.HPattern),
        new(ControlActionKind.Reset, "Réinitialiser", false, true, ControlModes.All),
        new(ControlActionKind.Camera, "Changer de caméra", false, true, ControlModes.All),
        new(ControlActionKind.FreeCamera, "Caméra libre · basculer", false, true, ControlModes.All),
        new(ControlActionKind.Telemetry, "Panneau de télémétrie FFB", false, true, ControlModes.All),
        new(ControlActionKind.FfbSettings, "Panneau des réglages FFB", false, true, ControlModes.All),
        new(ControlActionKind.ToggleInputHud, "Afficher/masquer les commandes dans le HUD", false, true, ControlModes.All),
        new(ControlActionKind.SuspensionHub, "Hub de suspension · afficher/masquer", false, true, ControlModes.All),
        new(ControlActionKind.FovIncrease, "Augmenter le champ de vision", false, true, ControlModes.All),
        new(ControlActionKind.FovDecrease, "Réduire le champ de vision", false, true, ControlModes.All),
        new(ControlActionKind.SeatForward, "Siège : avancer", false, true, ControlModes.All),
        new(ControlActionKind.SeatBackward, "Siège : reculer", false, true, ControlModes.All),
        new(ControlActionKind.SeatUp, "Siège : monter", false, true, ControlModes.All),
        new(ControlActionKind.SeatDown, "Siège : descendre", false, true, ControlModes.All),
        new(ControlActionKind.SeatPitchUp, "Regard : lever", false, true, ControlModes.All),
        new(ControlActionKind.SeatPitchDown, "Regard : baisser", false, true, ControlModes.All),
        new(ControlActionKind.SeatReset, "Siège : réinitialiser", false, true, ControlModes.All),
        new(ControlActionKind.LookLeft, "Regarder à gauche · maintenir", false, true, ControlModes.All),
        new(ControlActionKind.LookRight, "Regarder à droite · maintenir", false, true, ControlModes.All),
        new(ControlActionKind.LookBack, "Regarder derrière · maintenir", false, true, ControlModes.All),
        new(ControlActionKind.AbsIncrease, "ABS : niveau suivant", false, true, ControlModes.All),
        new(ControlActionKind.AbsDecrease, "ABS : niveau précédent", false, true, ControlModes.All),
        new(ControlActionKind.TcIncrease, "Antipatinage (TC) : niveau suivant", false, true, ControlModes.All),
        new(ControlActionKind.TcDecrease, "Antipatinage (TC) : niveau précédent", false, true, ControlModes.All),
        new(ControlActionKind.BrakeBiasForward, "Répartition de freinage : vers l’avant", false, true, ControlModes.All),
        new(ControlActionKind.BrakeBiasRearward, "Répartition de freinage : vers l’arrière", false, true, ControlModes.All),
        new(ControlActionKind.EngineMapNext, "Cartographie moteur : suivante", false, true, ControlModes.All),
        new(ControlActionKind.EngineMapPrevious, "Cartographie moteur : précédente", false, true, ControlModes.All),
        new(ControlActionKind.DashboardPageNext, "Écran du tableau de bord : page suivante", false, true, ControlModes.All),
        new(ControlActionKind.DashboardPagePrevious, "Écran du tableau de bord : page précédente", false, true, ControlModes.All),
        new(ControlActionKind.ThrottleShapeIncrease, "Cartographie de pédale (THR) : niveau suivant", false, true, ControlModes.All),
        new(ControlActionKind.ThrottleShapeDecrease, "Cartographie de pédale (THR) : niveau précédent", false, true, ControlModes.All),
        new(ControlActionKind.WiperModeCycle, "Essuie-glace : changer de mode", false, true, ControlModes.All),
        new(ControlActionKind.WiperSweep, "Essuie-glace : un balayage", false, true, ControlModes.All),
        new(ControlActionKind.RainLightToggle, "Feu de pluie · basculer", false, true, ControlModes.All),
        new(ControlActionKind.FfbTuneNext, "Réglage FFB suivant", false, true, ControlModes.All),
        new(ControlActionKind.FfbTunePrevious, "Réglage FFB précédent", false, true, ControlModes.All),
        new(ControlActionKind.FfbTuneIncrease, "Réglage FFB +", false, true, ControlModes.All),
        new(ControlActionKind.FfbTuneDecrease, "Réglage FFB −", false, true, ControlModes.All)
    ];
    private static readonly Dictionary<ControlAction, ControlActionDefinition> ByAction =
        Actions.ToDictionary(definition => definition.Action);

    public static IReadOnlyList<ControlActionDefinition> ForVehicle(int forwardGears)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(forwardGears);
        return [.. Actions, .. Enumerable.Range(1, forwardGears).Select(GearDefinition)];
    }

    public static ControlActionDefinition Get(ControlAction action) => TryGet(action)
        ?? throw new ArgumentOutOfRangeException(nameof(action));

    internal static ControlActionDefinition? TryGet(ControlAction action) => action.Kind == ControlActionKind.Gear && action.Gear > 0
        ? GearDefinition(action.Gear)
        : ByAction.GetValueOrDefault(action);

    private static ControlActionDefinition GearDefinition(int gear) =>
        new(ControlAction.ForGear(gear), $"Rapport {gear}", false, true, ControlModes.HPattern);
}
