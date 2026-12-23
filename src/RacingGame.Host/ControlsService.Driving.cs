using RacingGame.Controls;
using RacingGame.ForceFeedback;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Driving;

namespace RacingGame.Host;

// Driving command: turns the resolved bindings and key presses into one captured command per frame.
internal sealed partial class ControlsService
{
    public string? GearDiagnostic => RefusalText(_driver?.Transmission.Refusal);

    /// <summary>Motif affiché d'un refus de rapport ; null sans refus.</summary>
    internal static string? RefusalText(ShiftRefusal? refusal) => refusal switch
    {
        ShiftRefusal.UnavailableGear => "Rapport indisponible sur ce véhicule.",
        ShiftRefusal.ShiftCooldown => "Boîte encore en cours de changement.",
        ShiftRefusal.ReverseSpeed => "Ralentissez avant de demander la marche arrière.",
        ShiftRefusal.ReverseThrottle => "Relâchez l’accélérateur avant de demander la marche arrière.",
        ShiftRefusal.ConflictingGates => "Plusieurs crans détectés. Point mort engagé.",
        ShiftRefusal.AwaitingConfirmation => "Confirmez la position de la boîte en H dans Options → Commandes.",
        ShiftRefusal.InputOverflow => "Trop de demandes de rapport. Réessayez.",
        ShiftRefusal.Overrev => "Ce rapport imposerait un surrégime.",
        ShiftRefusal.ClutchOrRevMatch => "Débrayez ou accordez le régime avant d’engager ce rapport.",
        _ => null
    };

    public string GetFeedbackStatus(ControlProfile draft)
    {
        var ffb = draft.Ffb;
        if (_feedback.DisplaysTestStatus(ffb)) return FeedbackStatus;
        if (!_focused) return "Placez la fenêtre du jeu au premier plan.";
        if (ffb.Mode == FfbMode.Disabled) return "FFB désactivé.";
        if (ffb.Mode == FfbMode.Simulated) return "Sortie simulée. Prête pour un essai.";
        if (!_feedback.HasHardware) return "DirectInput indisponible dans ce mode.";
        if (ffb.Device is null) return "Sélectionnez une sortie FFB.";
        var match = DeviceMatcher.Resolve(ffb.Device, Devices);
        if (match.Status == DeviceMatchStatus.NeedsConfirmation) return "Confirmez l’identité de la sortie FFB.";
        if (match.Device is not { IsAvailable: true } device) return "Sortie FFB indisponible.";
        if (ffb.ActuatorCode is { } code ? !device.Actuators.Any(actuator => actuator.Code == code) : device.Actuators.Count != 1)
            return "Sélectionnez un actionneur de force constante.";
        return "Sortie détectée. Lancez un essai pour vérifier l’acquisition exclusive.";
    }

    private void PublishDriving()
    {
        if (_loop is null) return;
        var profile = ActiveProfile;
        var settings = DrivingCommandMapper.Settings(profile);
        var frame = _mapper.Map(new DrivingFrameInput(profile, Samples, _presses, _ignorePressesBefore, IsGearConfirmationRequired));
        _heldGearDevices = frame.HeldGearDevices;
        LookDirection = _mapper.LookDirection;
        foreach (var action in frame.SideActions) RunSideAction(action);
        if (frame.ResetRequested)
        {
            _reset?.Invoke();
            _attempt = _loop.RequestedAttempt;
            Invalidate(releaseHeld: true);
            PublishNeutral();
            return;
        }
        if (frame.ToggleInputHud) InputHudVisible = !InputHudVisible;
        var box = frame.Controls with { Cockpit = Cockpit.Selection };
        InputHud = new(box.Steering, box.Throttle, box.Brake, box.Clutch, box.Handbrake, InputHudVisible);
        _driver?.Capture(_attempt, _generation, in settings, in box, frame.GearRequestSpan);
    }

    /// <summary>
    /// Angle du volant à afficher : la dernière lecture du volant physique (canal des axes rapides) quand le volant est analogique et la lecture
    /// fraîche, sinon <paramref name="physicsAngleRad"/> ; transition douce. L'affichage seul change, jamais la physique.
    /// </summary>
    public float DisplayedWheelAngle(float physicsAngleRad, float lockRad, float deltaSeconds)
    {
        TimeProvider clock = _loop?.Clock ?? _clock ?? TimeProvider.System;
        return _liveWheel.Resolve(_fastAxes, _generation, _driver is { IsAnalogSteering: true }, physicsAngleRad,
            ActiveProfile.WheelRotationRangeDegrees, lockRad, clock.GetTimestamp(), clock.TimestampFrequency, deltaSeconds);
    }

    /// <summary>Affiche ou masque le HUD des entrées (action « ToggleInputHud »).</summary>
    public void ToggleInputHud() => InputHudVisible = !InputHudVisible;

    /// <summary>Shows or hides the suspension hub and remembers the choice in the active profile.</summary>
    public void ToggleSuspensionHub()
    {
        SuspensionHubVisible = !SuspensionHubVisible;
        ActiveProfile.SuspensionHubEnabled = SuspensionHubVisible;
        try { _store.Save(Library); }
        catch (Exception ex) when (IsProfileError(ex)) { ProfileNotice = $"Réglage du hub non mémorisé. {ex.Message}"; }
    }

    private void RunSideAction(DrivingSideAction action)
    {
        switch (action.Kind)
        {
            case ControlActionKind.Camera or ControlActionKind.FreeCamera or ControlActionKind.Telemetry
                or ControlActionKind.FfbSettings or ControlActionKind.DashboardPageNext or ControlActionKind.DashboardPagePrevious
                or ControlActionKind.FfbTuneNext or ControlActionKind.FfbTunePrevious
                or ControlActionKind.FfbTuneIncrease or ControlActionKind.FfbTuneDecrease
                or ControlActionKind.FreeCameraFly or ControlActionKind.FreeCameraToggleMode
                or ControlActionKind.FreeCameraToggleFrame or ControlActionKind.FreeCameraRecenter
                or ControlActionKind.PhotoMode or ControlActionKind.PhotoCapture
                or ControlActionKind.PhotoFocalDecrease or ControlActionKind.PhotoFocalIncrease
                or ControlActionKind.PhotoApertureDecrease or ControlActionKind.PhotoApertureIncrease
                or ControlActionKind.PhotoExposureDecrease or ControlActionKind.PhotoExposureIncrease:
                SideActionRequested?.Invoke(action.Kind);
                break;
            case ControlActionKind.SuspensionHub: ToggleSuspensionHub(); break;
            case ControlActionKind.HeadTrackRecenter:
                ViewFeel.RequestRecenter();
                Cockpit.Announce("Suivi de tête recentré");
                break;
            case ControlActionKind.FovIncrease: Cockpit.AdjustFov(1f); break;
            case ControlActionKind.FovDecrease: Cockpit.AdjustFov(-1f); break;
            case ControlActionKind.SeatForward or ControlActionKind.SeatBackward or ControlActionKind.SeatUp
                or ControlActionKind.SeatDown or ControlActionKind.SeatPitchUp or ControlActionKind.SeatPitchDown
                or ControlActionKind.SeatReset:
                Cockpit.AdjustSeat(action.Kind);
                break;
            case ControlActionKind.PitLimiter or ControlActionKind.WiperModeCycle or ControlActionKind.WiperSweep or ControlActionKind.RainLightToggle:
                Cockpit.Announce(action.Notice!);
                break;
            case ControlActionKind.AbsIncrease or ControlActionKind.AbsDecrease or ControlActionKind.TcIncrease
                or ControlActionKind.TcDecrease or ControlActionKind.BrakeBiasForward or ControlActionKind.BrakeBiasRearward
                or ControlActionKind.EngineMapNext or ControlActionKind.EngineMapPrevious
                or ControlActionKind.ThrottleShapeIncrease or ControlActionKind.ThrottleShapeDecrease:
                Cockpit.AdjustCockpit(action.Kind);
                break;
        }
    }

    private void PublishNeutral()
    {
        LookDirection = 0;
        InputHud = new(0f, 0f, 0f, 0f, 0f, InputHudVisible);
        if (_driver is null) return;
        var settings = DrivingCommandMapper.Settings(ActiveProfile);
        _driver.Capture(_attempt, _generation, in settings, new NormalizedDrivingControls { Cockpit = Cockpit.Selection });
    }
}
