
namespace RacingGame.Controls.Tests;

using RacingGame.Controls;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Session.Driving;
using TransmissionMode = RacingGame.Controls.TransmissionMode;

/// <summary>Cockpit and seat rules, and the per-vehicle settings session, without Godot.</summary>
internal static class CommandMappingScenarios
{
    private static readonly CockpitSpecs Full = new()
    {
        Abs = new(), TractionControl = new(), BrakeBias = new(), ThrottleShape = new(),
        EngineMaps = [new() { Name = "Course" }, new() { Name = "" }, new() { Name = "Pluie" }],
        DefaultEngineMap = 0
    };

    public static void VehicleSettings()
    {
        AbsAndTc();
        BrakeBias();
        EngineMap();
        MissingSetting();
        Seat();
        SelectionBounds();
        Session();
    }

    private static CockpitStep Step(VehicleUserSettings current, ControlActionKind kind) =>
        CockpitAdjustments.Adjust(Full, current, kind, 56f);

    private static void AbsAndTc()
    {
        var up = Step(new(), ControlActionKind.AbsIncrease);
        Require(up.Changed && up.Settings.AbsLevel == 7 && up.Message == "ABS 7", "ABS +1 depuis le défaut (6) doit donner 7");
        Require(Step(up.Settings, ControlActionKind.AbsDecrease).Settings.AbsLevel is null, "ABS revenu au niveau par défaut doit être stocké null");
        Require(Step(new() { AbsLevel = 12 }, ControlActionKind.AbsIncrease).Settings.AbsLevel == 12, "ABS borné à 12 (borne haute)");
        var low = Step(new() { AbsLevel = 0 }, ControlActionKind.AbsDecrease);
        Require(low.Settings.AbsLevel == 0 && low.Message == "ABS coupé", "ABS borné à 0, message « ABS coupé »");
        Require(Step(new() { AbsLevel = 1 }, ControlActionKind.AbsDecrease).Message == "ABS coupé", "ABS niveau 0 atteint : « ABS coupé »");
        var tc = Step(new() { TcLevel = 1 }, ControlActionKind.TcDecrease);
        Require(tc.Settings.TcLevel == 0 && tc.Message == "Antipatinage coupé", "TC niveau 0 : « Antipatinage coupé »");
        Require(Step(new() { TcLevel = 12 }, ControlActionKind.TcIncrease).Settings.TcLevel == 12, "TC borné à 12");
        Require(Step(new() { TcLevel = 7 }, ControlActionKind.TcDecrease).Settings.TcLevel is null, "TC de retour au défaut : null");
        var pedal = Step(new(), ControlActionKind.ThrottleShapeIncrease);
        Require(pedal.Settings.ThrottleLevel == 1 && pedal.Message == "Pédale THR 1", "cartographie de pédale +1");
    }

    private static void BrakeBias()
    {
        VehicleUserSettings settings = new();
        for (int i = 0; i < 7; i++) settings = Step(settings, ControlActionKind.BrakeBiasForward).Settings;
        Require(settings.BrakeBiasOffsetPercent == 3.5f, "7 pas de 0,5 doivent donner exactement +3,5 sans dérive");
        for (int i = 0; i < 7; i++) settings = Step(settings, ControlActionKind.BrakeBiasRearward).Settings;
        Require(settings.BrakeBiasOffsetPercent is null, "retour à zéro de la répartition : null");
        for (int i = 0; i < 30; i++) settings = Step(settings, ControlActionKind.BrakeBiasForward).Settings;
        Require(settings.BrakeBiasOffsetPercent == 6f, "répartition bornée à +6");
        Require(Step(settings, ControlActionKind.BrakeBiasForward).Message.StartsWith("Répartition 62") &&
            Step(settings, ControlActionKind.BrakeBiasForward).Message.EndsWith(" % AV"), "message de répartition : défaut + décalage");
        for (int i = 0; i < 40; i++) settings = Step(settings, ControlActionKind.BrakeBiasRearward).Settings;
        Require(settings.BrakeBiasOffsetPercent == -6f, "répartition bornée à -6");
    }

    private static void EngineMap()
    {
        VehicleUserSettings settings = Step(new(), ControlActionKind.EngineMapPrevious).Settings;
        Require(settings.EngineMap == 2, "cartographie précédente depuis la 1re : bouclage vers la dernière");
        Require(Step(settings, ControlActionKind.EngineMapNext).Settings.EngineMap is null, "cartographie suivante depuis la dernière : bouclage vers le défaut (null)");
        var second = Step(new(), ControlActionKind.EngineMapNext);
        Require(second.Settings.EngineMap == 1 && second.Message == "Cartographie 2", "carte sans nom : « Cartographie 2 »");
        Require(Step(new(), ControlActionKind.EngineMapPrevious).Message == "Cartographie 3 · Pluie", "carte nommée : numéro et nom");
    }

    private static void MissingSetting()
    {
        CockpitSpecs none = new();
        foreach (var (kind, text) in new[]
        {
            (ControlActionKind.AbsIncrease, "ABS"), (ControlActionKind.TcDecrease, "Antipatinage"),
            (ControlActionKind.BrakeBiasForward, "Répartition de freinage"), (ControlActionKind.ThrottleShapeIncrease, "Cartographie de pédale"),
            (ControlActionKind.EngineMapNext, "Cartographie moteur")
        })
        {
            VehicleUserSettings current = new() { AbsLevel = 3 };
            var step = CockpitAdjustments.Adjust(none, current, kind, 50f);
            Require(!step.Changed && step.Settings == current && step.Message == text + " non réglable sur ce véhicule",
                $"{kind} sans réglage : Changed faux, réglages inchangés, « non réglable »");
        }
        Require(!CockpitAdjustments.Adjust(null, new(), ControlActionKind.AbsIncrease, 50f).Changed, "sans section cockpit : non réglable");
        CockpitSpecs oneMap = new() { EngineMaps = [new()] };
        Require(!CockpitAdjustments.Adjust(oneMap, new(), ControlActionKind.EngineMapNext, 50f).Changed, "une seule cartographie : non réglable");
    }

    private static void Seat()
    {
        var (forward, message) = CockpitAdjustments.AdjustSeat(default, ControlActionKind.SeatForward);
        Require(forward.ForwardMeters == 0.01f && message.StartsWith("Siège  +1") && message.EndsWith(" cm"), "siège avancé d'un pas de 1 cm");
        SeatAdjustment seat = default;
        for (int i = 0; i < 40; i++) seat = CockpitAdjustments.AdjustSeat(seat, ControlActionKind.SeatForward).Seat;
        Require(seat.ForwardMeters == 0.20f, "siège borné à +0,20 m");
        for (int i = 0; i < 7; i++) seat = CockpitAdjustments.AdjustSeat(seat, ControlActionKind.SeatUp).Seat;
        for (int i = 0; i < 7; i++) seat = CockpitAdjustments.AdjustSeat(seat, ControlActionKind.SeatDown).Seat;
        Require(seat.UpMeters == 0f, "7 pas de 5 mm vers le haut puis vers le bas : retour exact à 0 (arrondi)");
        for (int i = 0; i < 30; i++) seat = CockpitAdjustments.AdjustSeat(seat, ControlActionKind.SeatPitchDown).Seat;
        Require(seat.PitchDegrees == -10f, "regard borné à -10°");
        var reset = CockpitAdjustments.AdjustSeat(seat, ControlActionKind.SeatReset);
        Require(reset.Seat == default && reset.Message == "Siège réinitialisé", "réinitialisation du siège");
    }

    private static void SelectionBounds()
    {
        VehicleUserSettings stored = new() { AbsLevel = 99, TcLevel = 3, BrakeBiasOffsetPercent = -40f, ThrottleLevel = 50, EngineMap = 9 };
        CockpitSelection selection = CockpitAdjustments.Selection(Full, stored);
        Require(selection.AbsLevel == 12 && selection.TcLevel == 3 && selection.BrakeBiasOffsetPercent == -6f &&
            selection.ThrottleLevel == 10 && selection.EngineMap == 2, "la sélection doit borner les valeurs stockées aux limites du véhicule");
        CockpitSelection none = CockpitAdjustments.Selection(null, stored);
        Require(none.AbsLevel is null && none.EngineMap is null, "sans cockpit, aucune sélection");
        Require(CockpitAdjustments.Selection(Full, new()).AbsLevel is null, "valeurs non stockées : sélection vide");
    }

    private static void Session()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, HeadlessEnvironment.UniqueName("vehicle-session-test-"));
        Directory.CreateDirectory(dir);
        try
        {
            List<string> problems = [];
            VehicleSettingsSession session = new(problems.Add);
            Require(session.Load(dir) is null, "dossier vide : aucun avertissement");
            session.ConfigureCockpit(Full, 56f);
            Require(session.AdjustCockpit(ControlActionKind.AbsIncrease) is null, "sans véhicule : aucune action");
            session.VehicleId = "a";
            List<string> announced = [];
            session.CameraFeedback += announced.Add;
            Require(session.AdjustCockpit(ControlActionKind.AbsIncrease) == "ABS 7" && announced.Count == 1, "ABS annoncé une fois");
            string file = Path.Combine(dir, "vehicle-settings.json");
            session.Tick(0.3);
            Require(!File.Exists(file), "pas de sauvegarde avant 0,5 s cumulées");
            session.Tick(0.3);
            Require(File.Exists(file), "sauvegarde après 0,6 s cumulées");
            session.AdjustSeat(ControlActionKind.SeatForward);
            session.VehicleId = "b";
            VehicleSettingsSession reread = new(problems.Add);
            reread.Load(dir);
            reread.VehicleId = "a";
            Require(reread.Current.AbsLevel == 7 && reread.Current.Seat.ForwardMeters == 0.01f,
                "le changement de VehicleId doit écrire (Flush) et Load relire les mêmes valeurs");
            Require(reread.Selection.AbsLevel is null, "sans ConfigureCockpit, la sélection reste vide");
            Require(problems.Count == 0, "aucun problème de sauvegarde attendu");
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    private static readonly DeviceIdentity Pad = new(SimulatedControlBackend.BackendId, "pad-1", "pad", "Manette");
    private static readonly DeviceIdentity Gone = new(SimulatedControlBackend.BackendId, "gone-1", "gone", "Absent");
    private static readonly DeviceIdentity Keyboard = ControlDefaults.KeyboardDevice;
    private const int Steer = 0;

    public static void DrivingCommand()
    {
        Steering();
        Pedals();
        HPattern();
        PressFiltering();
        PressOrder();
        PitLimiterAndWipers();
        RainLightToggle();
        ResetPress();
        ModeSettings();
    }

    private static ControlDevice Device(DeviceIdentity identity, bool available = true)
    {
        InputKind kind = identity == Keyboard ? InputKind.Key : InputKind.Button;
        List<InputElement> inputs = [new(InputKind.Axis, Steer, "Axe", 0, 1000)];
        for (int code = 1; code <= 20; code++) inputs.Add(new(kind, code, "Entrée " + code, 0, 1));
        return new(identity, inputs, [], available);
    }

    private static DeviceSample Sample(DeviceIdentity identity, float? axis = null, bool available = true, params int[] down)
    {
        ControlDevice device = Device(identity, available);
        Dictionary<InputElementId, float> values = device.Inputs.ToDictionary(input => input.Id, _ => 0f);
        InputKind kind = identity == Keyboard ? InputKind.Key : InputKind.Button;
        foreach (int code in down) values[new(kind, code)] = 1f;
        if (axis is { } raw) values[new(InputKind.Axis, Steer)] = raw;
        return new(device, values);
    }

    private static ControlProfile Profile(TransmissionMode mode, DeviceIdentity device, params (ControlAction Action, int Code)[] keys)
    {
        ControlProfile profile = ControlDefaults.Hardware("Test");
        profile.Transmission = mode;
        foreach (var (action, code) in keys)
            profile.SetBindings(new(action, Primary: new DigitalBinding(device, code)));
        return profile;
    }

    private static DevicePress Press(DeviceIdentity device, int code, long timestamp) =>
        new(device, new(device == Keyboard ? InputKind.Key : InputKind.Button, code), timestamp);

    private static DrivingFrame Map(DrivingCommandMapper mapper, ControlProfile profile, DeviceSample[] samples,
        DevicePress[]? presses = null, long ignoreBefore = 0, bool confirmation = false) =>
        mapper.Map(new DrivingFrameInput(profile, samples, presses ?? [], ignoreBefore, confirmation));

    private static void Steering()
    {
        ControlProfile keys = Profile(TransmissionMode.Automatic, Keyboard,
            (ControlActionKind.SteerLeft, 1), (ControlActionKind.SteerRight, 2));
        DrivingCommandMapper mapper = new(new CommandGates());
        var both = Map(mapper, keys, [Sample(Keyboard, down: [1, 2])]).Controls;
        Require(both.Steering == 0f && both.DigitalSteering, "gauche + droite au clavier : braquage 0, numérique");
        Require(Map(mapper, keys, [Sample(Keyboard, down: [1])]).Controls.Steering == 1f, "gauche seule : braquage +1");
        Require(Map(mapper, keys, [Sample(Keyboard, down: [2])]).Controls.Steering == -1f, "droite seule : braquage -1");

        ControlProfile wheel = ControlDefaults.Hardware("Volant");
        wheel.SetBindings(new(ControlActionKind.Steering, Axis: new AxisBinding(Pad, Steer, AxisCalibration.Steering(0, 500, 1000))));
        var absent = Map(mapper, wheel, [Sample(Keyboard)]).Controls;
        Require(absent.DigitalSteering && absent.Steering == 0f, "axe absent : braquage numérique à 0");
        var present = Map(mapper, wheel, [Sample(Pad, axis: 1000f)]).Controls;
        Require(!present.DigitalSteering && present.Steering != 0f, "axe présent : braquage analogique");
    }

    private static void Pedals()
    {
        ControlProfile keys = Profile(TransmissionMode.Automatic, Keyboard,
            (ControlActionKind.Throttle, 3), (ControlActionKind.Brake, 4), (ControlActionKind.Handbrake, 5));
        var controls = Map(new(new CommandGates()), keys, [Sample(Keyboard, down: [3, 5])]).Controls;
        Require(controls.Throttle == 1f && controls.DigitalThrottle, "pédale numérique enfoncée : valeur 1, numérique");
        Require(controls.Brake == 0f && controls.DigitalBrake && controls.Handbrake == 1f, "frein relâché à 0 ; frein à main à 1");
        Require(controls.Enabled && controls.Cockpit.Equals(default(CockpitSelection)), "commande activée, Cockpit laissé à l’hôte");
    }

    private static void HPattern()
    {
        ControlProfile box = ControlDefaults.Hardware("H");
        box.Transmission = TransmissionMode.HPattern;
        box.SetBindings(new(ControlAction.ForGear(1), Primary: new DigitalBinding(Pad, 1, DigitalBehavior.Held)));
        box.SetBindings(new(ControlAction.ForGear(2), Primary: new DigitalBinding(Pad, 2, DigitalBehavior.Held)));
        DrivingCommandMapper mapper = new(new CommandGates());
        var one = Map(mapper, box, [Sample(Pad, down: [1])]);
        Require(one.Controls.HeldGear == 1 && one.Controls.HStatus == HPatternStatus.None, "un cran tenu : rapport tenu, sans état");
        Require(one.HeldGearDevices.Count == 1 && one.HeldGearDevices.Contains(Pad), "le périphérique de la boîte est signalé");
        var conflict = Map(mapper, box, [Sample(Pad, down: [1, 2])]);
        Require(conflict.Controls.HStatus == HPatternStatus.Conflict && conflict.Controls.HeldGear is null,
            "deux crans tenus : Conflict et pas de rapport tenu");
        var waiting = Map(mapper, box, [Sample(Pad, down: [1])], confirmation: true);
        Require(waiting.Controls.HStatus == HPatternStatus.AwaitingConfirmation && waiting.Controls.HeldGear is null,
            "confirmation attendue : AwaitingConfirmation et pas de rapport tenu");
        Require(Map(mapper, box, [Sample(Pad)]).Controls.HeldGear is null, "aucun cran tenu : pas de rapport tenu");
    }

    private static void PressFiltering()
    {
        ControlProfile profile = Profile(TransmissionMode.Automatic, Pad, (ControlActionKind.Camera, 7));
        DrivingCommandMapper mapper = new(new CommandGates());
        DeviceSample[] samples = [Sample(Pad)];
        var kept = Map(mapper, profile, samples, [Press(Pad, 7, 100)], ignoreBefore: 100);
        Require(kept.SideActions.Count == 1 && kept.SideActions[0].Kind == ControlActionKind.Camera && kept.SideActions[0].Notice is null,
            "un appui à IgnorePressesBefore est traité, sans notice");
        Require(Map(mapper, profile, samples, [Press(Pad, 7, 99)], ignoreBefore: 100).SideActions.Count == 0,
            "un appui antérieur à IgnorePressesBefore est ignoré");
        Require(Map(mapper, profile, [Sample(Pad, available: false)], [Press(Pad, 7, 200)]).SideActions.Count == 0,
            "un appui d’un périphérique indisponible est ignoré");
        Require(Map(mapper, profile, samples, [Press(Pad, 8, 200)]).SideActions.Count == 0, "un appui non affecté est ignoré");
        Require(Map(mapper, profile, samples, [Press(Gone, 7, 200)]).SideActions.Count == 0, "un appui d’un périphérique inconnu est ignoré");
        var next = Map(mapper, profile, samples);
        Require(next.SideActions.Count == 0 && next.GearRequests.Count == 0 && !next.ResetRequested && !next.ToggleInputHud,
            "les listes réutilisées sont vidées à chaque image");
    }

    private static void PressOrder()
    {
        ControlProfile profile = Profile(TransmissionMode.Sequential, Pad,
            (ControlActionKind.ShiftUp, 1), (ControlActionKind.ShiftDown, 2), (ControlActionKind.Neutral, 3),
            (ControlActionKind.Camera, 4), (ControlActionKind.Telemetry, 5), (ControlActionKind.ToggleInputHud, 6));
        DrivingCommandMapper mapper = new(new CommandGates());
        var frame = Map(mapper, profile, [Sample(Pad)], [Press(Pad, 1, 30), Press(Pad, 2, 10), Press(Pad, 3, 20)]);
        Require(frame.GearRequests.Select(request => request.Kind).SequenceEqual(
            [GearRequestKind.ShiftDown, GearRequestKind.Neutral, GearRequestKind.ShiftUp]), "appuis non triés : traités par horodatage");
        var ties = Map(mapper, profile, [Sample(Pad)], [Press(Pad, 5, 10), Press(Pad, 4, 10), Press(Pad, 6, 5)]);
        Require(ties.SideActions.Select(action => action.Kind).SequenceEqual([ControlActionKind.Telemetry, ControlActionKind.Camera]),
            "horodatages égaux : ordre d’arrivée conservé (tri stable)");
        Require(ties.ToggleInputHud, "l’appui du HUD d’entrées fixe ToggleInputHud sans action annexe");
    }

    private static void PitLimiterAndWipers()
    {
        ControlProfile profile = Profile(TransmissionMode.Automatic, Pad,
            (ControlActionKind.PitLimiter, 1), (ControlActionKind.WiperModeCycle, 2), (ControlActionKind.WiperSweep, 3),
            (ControlActionKind.StartEngine, 4));
        DrivingCommandMapper mapper = new(new CommandGates());
        DeviceSample[] samples = [Sample(Pad)];
        var on = Map(mapper, profile, samples, [Press(Pad, 1, 1)]);
        Require(mapper.PitLimiter && on.Controls.PitLimiter && on.SideActions.Single().Notice == "Limiteur de stand activé",
            "le limiteur s’active et annonce son état");
        Require(Map(mapper, profile, samples).Controls.PitLimiter, "le limiteur reste actif d’une image à l’autre");
        var off = Map(mapper, profile, samples, [Press(Pad, 1, 2)]);
        Require(!mapper.PitLimiter && !off.Controls.PitLimiter && off.SideActions.Single().Notice == "Limiteur de stand désactivé",
            "le limiteur se coupe et annonce son état");

        string[] names = ["intermittent", "lent", "rapide", "arrêt"];
        WiperMode[] modes = [WiperMode.Intermittent, WiperMode.Low, WiperMode.High, WiperMode.Off];
        for (int i = 0; i < 4; i++)
        {
            var step = Map(mapper, profile, samples, [Press(Pad, 2, 10 + i)]);
            Require(mapper.Wipers == modes[i] && step.Controls.Wipers == modes[i] && step.SideActions.Single().Notice == "Essuie-glace : " + names[i],
                $"essuie-glace, cran {i + 1} sur 4 : {names[i]}");
        }
        var sweep = Map(mapper, profile, samples, [Press(Pad, 3, 20), Press(Pad, 4, 21)]);
        Require(sweep.Controls.WiperSweep && sweep.Controls.RestartEngine && sweep.SideActions.Single().Notice == "Essuie-glace : un balayage",
            "un balayage et un démarrage du moteur sont portés par la commande");
        var after = Map(mapper, profile, samples);
        Require(!after.Controls.WiperSweep && !after.Controls.RestartEngine, "balayage et démarrage ne durent qu’une image");
    }

    private static void RainLightToggle()
    {
        ControlProfile profile = Profile(TransmissionMode.Automatic, Pad,
            (ControlActionKind.RainLightToggle, 1), (ControlActionKind.Reset, 2));
        DrivingCommandMapper mapper = new(new CommandGates());
        DeviceSample[] samples = [Sample(Pad)];
        var on = Map(mapper, profile, samples, [Press(Pad, 1, 1)]);
        Require(mapper.RainLight && on.Controls.RainLight && on.SideActions.Single().Notice == "Feu de pluie allumé",
            "le feu de pluie s’allume et annonce son état");
        Require(Map(mapper, profile, samples).Controls.RainLight, "le feu de pluie reste allumé d’une image à l’autre");
        var off = Map(mapper, profile, samples, [Press(Pad, 1, 2)]);
        Require(!mapper.RainLight && !off.Controls.RainLight && off.SideActions.Single().Notice == "Feu de pluie éteint",
            "le feu de pluie s’éteint et annonce son état");
        Map(mapper, profile, samples, [Press(Pad, 1, 3)]);
        var reset = Map(mapper, profile, samples, [Press(Pad, 2, 4)]);
        Require(reset.ResetRequested && mapper.RainLight && reset.Controls.RainLight,
            "Reset conserve le feu de pluie, comme l’essuie-glace");
    }

    private static void ResetPress()
    {
        ControlProfile profile = Profile(TransmissionMode.Sequential, Pad,
            (ControlActionKind.Camera, 1), (ControlActionKind.PitLimiter, 2), (ControlActionKind.Reset, 3),
            (ControlActionKind.ShiftUp, 4), (ControlActionKind.WiperModeCycle, 5), (ControlActionKind.Telemetry, 6));
        DrivingCommandMapper mapper = new(new CommandGates());
        DeviceSample[] samples = [Sample(Pad)];
        Map(mapper, profile, samples, [Press(Pad, 5, 1)]);
        var frame = Map(mapper, profile, samples, [Press(Pad, 1, 10), Press(Pad, 2, 11), Press(Pad, 3, 12), Press(Pad, 6, 13), Press(Pad, 4, 14)]);
        Require(frame.ResetRequested, "l’appui Reset demande la réinitialisation");
        Require(!mapper.PitLimiter && !frame.Controls.PitLimiter, "Reset coupe le limiteur");
        Require(mapper.Wipers == WiperMode.Intermittent && frame.Controls.Wipers == WiperMode.Intermittent, "Reset conserve l’essuie-glace");
        Require(frame.SideActions.Select(action => action.Kind).SequenceEqual([ControlActionKind.Camera, ControlActionKind.PitLimiter]),
            "Reset conserve les actions des appuis précédents et ignore les suivants");
        Require(frame.GearRequests.Count == 0, "aucun rapport demandé après Reset");
        Require(!Map(mapper, profile, samples).ResetRequested, "Reset ne dure qu’une image");
    }

    private static void ModeSettings()
    {
        foreach (var (mode, expected) in new[]
        {
            (TransmissionMode.Automatic, RacingGame.Session.Driving.TransmissionMode.Automatic),
            (TransmissionMode.Sequential, RacingGame.Session.Driving.TransmissionMode.Sequential),
            (TransmissionMode.HPattern, RacingGame.Session.Driving.TransmissionMode.HPattern)
        })
        {
            ControlProfile profile = ControlDefaults.Hardware("Réglages");
            profile.Transmission = mode;
            Require(DrivingCommandMapper.Settings(profile).Mode == expected, $"boîte {mode} : mode de session correspondant");
        }
        ControlProfile manual = ControlDefaults.Hardware("Manuel");
        manual.Clutch = ClutchMode.Manual;
        manual.LegacyKeyboardReverse = true;
        manual.WheelRotationRangeDegrees = 540f;
        var settings = DrivingCommandMapper.Settings(manual);
        Require(settings.ManualClutch && settings.LegacyKeyboardReverse && settings.WheelRotationRangeDegrees == 540f,
            "embrayage manuel, marche arrière clavier et débattement repris du profil");
        Require(!DrivingCommandMapper.Settings(ControlDefaults.Hardware("Défaut")).ManualClutch, "embrayage assisté par défaut");
    }

    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }
}
