using System.Diagnostics;
using Godot;
using RacingGame.Controls;
using RacingGame.ForceFeedback;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Driving;
using CompositionMode = RacingGame.Controls.TransmissionMode;
using SessionMode = RacingGame.Session.Driving.TransmissionMode;

namespace RacingGame.Client.Controls;

// Driving command: turns the resolved bindings and key presses into one captured command per frame.
public partial class ControlsHost
{
    public string? GearDiagnostic => _driver?.Transmission.Refusal switch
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
        if (!_feedback.HasDirectInput) return "DirectInput indisponible dans ce mode.";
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
        var available = Samples.Where(sample => sample.Device.IsAvailable).ToDictionary(sample => sample.Device.Identity);
        _gates.ReleaseUnheld(available);
        var resolved = BindingResolver.Resolve(ActiveProfile, _gates.GatePedals(ActiveProfile, Samples));
        var profile = ActiveProfile;
        var settings = Settings(profile);
        var gates = profile.Transmission == CompositionMode.HPattern ? CommandGates.HeldGateActions(profile).ToArray() : [];
        _heldGearDevices = CommandGates.ConnectedGearDevices(resolved, gates);
        int[] heldGears = _gates.HeldGears(resolved, gates);
        HPatternStatus hStatus = IsGearConfirmationRequired ? HPatternStatus.AwaitingConfirmation
            : heldGears.Length > 1 ? HPatternStatus.Conflict : HPatternStatus.None;

        bool left = _gates.IsDown(resolved.Get(ControlActionKind.SteerLeft));
        bool right = _gates.IsDown(resolved.Get(ControlActionKind.SteerRight));
        float? steer = resolved.Axis(ControlActionKind.Steering);
        var throttle = Pedal(ControlActionKind.Throttle);
        var brake = Pedal(ControlActionKind.Brake);
        var clutch = Pedal(ControlActionKind.Clutch);
        var box = new NormalizedDrivingControls
        {
            Enabled = true,
            Steering = left || right ? (left ? 1f : 0f) - (right ? 1f : 0f) : steer.GetValueOrDefault(),
            Throttle = throttle.Value,
            Brake = brake.Value,
            Clutch = clutch.Value,
            Handbrake = Pedal(ControlActionKind.Handbrake).Value,
            ActiveAeroRequested = _gates.IsDown(resolved.Get(ControlActionKind.ActiveAero)),
            PitLimiter = _pitLimiter,
            Wipers = _wiperMode,
            DigitalSteering = left || right || steer is null,
            DigitalThrottle = throttle.Digital,
            DigitalBrake = brake.Digital,
            DigitalClutch = clutch.Digital,
            HeldGear = heldGears.Length == 1 && hStatus == HPatternStatus.None ? heldGears[0] : null,
            HStatus = hStatus
        };
        bool toggleInputHud = false;
        // Behind wins over the side looks; opposite side looks cancel out.
        LookDirection = _gates.IsDown(resolved.Get(ControlActionKind.LookBack)) ? 3
            : _gates.IsDown(resolved.Get(ControlActionKind.LookLeft)) == _gates.IsDown(resolved.Get(ControlActionKind.LookRight)) ? 0
            : _gates.IsDown(resolved.Get(ControlActionKind.LookLeft)) ? 1 : 2;

        List<GearRequest> requests = [];
        foreach (var press in _presses.OrderBy(press => press.Timestamp))
        {
            if (press.Timestamp < _ignorePressesBefore || !available.ContainsKey(press.Device) ||
                _gates.IsBlocked(press.Device, press.Input)) continue;
            foreach (var row in profile.Bindings)
            {
                if (!ControlCatalog.Get(row.Action).IsAvailable(profile.Transmission)) continue;
                var action = resolved.Get(row.Action);
                var binding = CommandGates.SlotMatches(action.Primary, press.Device, press.Input) ? action.Primary
                    : CommandGates.SlotMatches(action.Secondary, press.Device, press.Input) ? action.Secondary : null;
                if (binding is null) continue;
                switch (row.Action.Kind)
                {
                    case ControlActionKind.Reset:
                        _pitLimiter = false;
                        _reset?.Invoke();
                        _attempt = _loop.RequestedAttempt;
                        Invalidate(releaseHeld: true);
                        PublishNeutral();
                        return;
                    case ControlActionKind.Camera: _camera?.Invoke(); break;
                    case ControlActionKind.FreeCamera: _freeCamera?.Invoke(); break;
                    case ControlActionKind.Telemetry: _telemetry?.Invoke(); break;
                    case ControlActionKind.FfbSettings: _ffbSettings?.Invoke(); break;
                    case ControlActionKind.ToggleInputHud: toggleInputHud = true; break;
                    case ControlActionKind.FovIncrease: Cockpit.AdjustFov(1f); break;
                    case ControlActionKind.FovDecrease: Cockpit.AdjustFov(-1f); break;
                    case ControlActionKind.SeatForward or ControlActionKind.SeatBackward or ControlActionKind.SeatUp
                        or ControlActionKind.SeatDown or ControlActionKind.SeatPitchUp or ControlActionKind.SeatPitchDown
                        or ControlActionKind.SeatReset:
                        Cockpit.AdjustSeat(row.Action.Kind);
                        break;
                    case ControlActionKind.PitLimiter:
                        _pitLimiter = !_pitLimiter;
                        box = box with { PitLimiter = _pitLimiter };
                        Cockpit.Announce(_pitLimiter ? "Limiteur de stand activé" : "Limiteur de stand désactivé");
                        break;
                    case ControlActionKind.WiperModeCycle:
                        // Off → Intermittent → Low → High → Off (bouclage).
                        _wiperMode = (RacingGame.Physics.Presentation.WiperMode)(((int)_wiperMode + 1) % 4);
                        box = box with { Wipers = _wiperMode };
                        Cockpit.Announce($"Essuie-glace : {WiperModeName(_wiperMode)}");
                        break;
                    case ControlActionKind.WiperSweep:
                        box = box with { WiperSweep = true };
                        Cockpit.Announce("Essuie-glace : un balayage");
                        break;
                    case ControlActionKind.AbsIncrease or ControlActionKind.AbsDecrease or ControlActionKind.TcIncrease
                        or ControlActionKind.TcDecrease or ControlActionKind.BrakeBiasForward or ControlActionKind.BrakeBiasRearward
                        or ControlActionKind.EngineMapNext or ControlActionKind.EngineMapPrevious
                        or ControlActionKind.ThrottleShapeIncrease or ControlActionKind.ThrottleShapeDecrease:
                        Cockpit.AdjustCockpit(row.Action.Kind);
                        break;
                    case ControlActionKind.DashboardPageNext: DashboardPageRequested?.Invoke(1); break;
                    case ControlActionKind.DashboardPagePrevious: DashboardPageRequested?.Invoke(-1); break;
                    case ControlActionKind.StartEngine: box = box with { RestartEngine = true }; break;
                    case ControlActionKind.ShiftUp: requests.Add(new(GearRequestKind.ShiftUp)); break;
                    case ControlActionKind.ShiftDown: requests.Add(new(GearRequestKind.ShiftDown)); break;
                    case ControlActionKind.Neutral: requests.Add(new(GearRequestKind.Neutral)); break;
                    case ControlActionKind.Reverse when profile.Transmission != CompositionMode.HPattern ||
                        binding.Binding.Behavior != DigitalBehavior.Held:
                        requests.Add(new(GearRequestKind.Reverse));
                        break;
                    case ControlActionKind.Gear when binding.Binding.Behavior != DigitalBehavior.Held:
                        requests.Add(new(GearRequestKind.SelectGear, row.Action.Gear));
                        break;
                }
            }
        }
        if (toggleInputHud) InputHudVisible = !InputHudVisible;
        box = box with { Cockpit = Cockpit.Selection };
        InputHudUpdated?.Invoke(box.Steering, box.Throttle, box.Brake, box.Clutch, box.Handbrake, InputHudVisible);
        _driver?.Capture(_attempt, _generation, in settings, in box,
            System.Runtime.InteropServices.CollectionsMarshal.AsSpan(requests));

        (float Value, bool Digital) Pedal(ControlAction action)
        {
            var resolvedAction = resolved.Get(action);
            if (_gates.IsDown(resolvedAction)) return (1f, true);
            return (resolvedAction.Axis.GetValueOrDefault(), resolvedAction.Axis is null);
        }
    }

    private void PublishNeutral()
    {
        LookDirection = 0;
        InputHudUpdated?.Invoke(0f, 0f, 0f, 0f, 0f, InputHudVisible);
        if (_driver is null) return;
        var settings = Settings(ActiveProfile);
        _driver.Capture(_attempt, _generation, in settings, new NormalizedDrivingControls { Cockpit = Cockpit.Selection });
    }

    private static string WiperModeName(RacingGame.Physics.Presentation.WiperMode mode) => mode switch
    {
        RacingGame.Physics.Presentation.WiperMode.Intermittent => "intermittent",
        RacingGame.Physics.Presentation.WiperMode.Low => "lent",
        RacingGame.Physics.Presentation.WiperMode.High => "rapide",
        _ => "arrêt"
    };

    private static DriverControlSettings Settings(ControlProfile profile) => new(profile.Transmission switch
    {
        CompositionMode.Sequential => SessionMode.Sequential,
        CompositionMode.HPattern => SessionMode.HPattern,
        _ => SessionMode.Automatic
    }, profile.Clutch == ClutchMode.Manual, profile.LegacyKeyboardReverse, profile.WheelRotationRangeDegrees);
}
