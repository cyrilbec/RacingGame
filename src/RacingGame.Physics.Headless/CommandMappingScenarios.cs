using RacingGame.Controls;
using RacingGame.Physics.Contracts;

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
        string dir = Path.Combine(AppContext.BaseDirectory, "vehicle-session-test-" + Guid.NewGuid().ToString("N"));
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

    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }
}
