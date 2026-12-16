using RacingGame.Physics;
using System.Globalization;
using System.Numerics;
using RacingGame.Controls;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Driving;
using SessionMode = RacingGame.Session.Driving.TransmissionMode;

namespace RacingGame.Harness;

/// <summary>Cockpit settings (ABS and TC levels, brake bias, engine maps) and the dashboard screen configuration.</summary>
public static class CockpitScenarios
{
    private const float Dt = 1f / 400f;

    public static void Levels()
    {
        AidLevelSpecs levels = new();
        Require(levels.SlipScale(levels.DefaultLevel) == 1f && levels.RateScale(levels.DefaultLevel) == 1f,
            "au niveau par défaut, l’aide doit garder exactement son comportement configuré (échelle 1)");
        for (int level = 2; level <= levels.Levels; level++)
            Require(levels.SlipScale(level) < levels.SlipScale(level - 1) && levels.RateScale(level) > levels.RateScale(level - 1),
                $"un niveau plus haut doit tolérer moins de glissement et intervenir plus vite (niveau {level})");
        Require(levels.SlipScale(1) == levels.SlipScaleAtLowest && levels.SlipScale(12) == levels.SlipScaleAtHighest &&
            levels.Clamp(99) == 12 && levels.Clamp(-3) == 0,
            "les échelles aux bornes valent la configuration et le niveau est borné à 0–Levels");
        AidLevelSpecs first = new() { DefaultLevel = 1 }, last = new() { DefaultLevel = 12 };
        Require(first.SlipScale(1) == 1f && first.SlipScale(12) == first.SlipScaleAtHighest &&
            last.SlipScale(12) == 1f && last.SlipScale(1) == last.SlipScaleAtLowest,
            "un niveau par défaut en butée basse ou haute doit rester à l’échelle 1");

        BrakeBiasSpecs bias = new();
        Require(bias.Clamp(99f) == 6f && bias.Clamp(-99f) == -6f && bias.Clamp(float.NaN) == 0f && bias.Clamp(1.5f) == 1.5f,
            "le décalage de répartition est borné à ±6 points et NaN revient à 0");

        Require(DashboardSignal.Count <= 32 && DashboardSignal.All.Distinct().Count() == DashboardSignal.Count &&
            DashboardSignal.All.Count == DashboardSignal.Count,
            "les signaux du tableau de bord doivent tenir dans le masque 32 bits, sans doublon");
        Console.WriteLine("  niveaux : échelle 1 au niveau par défaut, monotonie, bornes, signaux ≤ 32");
    }

    public static void PorscheConfiguration(string packagePath)
    {
        VehiclePackageDefinition package = VehicleConfigLoader.LoadPackage(packagePath);
        VehicleSpecs specs = package.Physics.ToVehicleSpecs();
        CockpitSpecs cockpit = specs.Cockpit ?? throw new InvalidOperationException("la Porsche doit déclarer une section cockpit");
        Require(cockpit.Abs is { Levels: 12, DefaultLevel: 8 } && cockpit.TractionControl is { Levels: 12 } && cockpit.BrakeBias is not null &&
            cockpit.ThrottleShape is { Levels: 10, DefaultLevel: 0 } && cockpit.EngineMaps is { Length: 1 } && cockpit.EngineMaps[0].TorqueScale == 1f,
            "la Porsche offre 12 niveaux d’ABS (8 par défaut, repère du manuel) et de TC, une répartition, 10 niveaux de pédale et une cartographie fixe");

        DashboardDisplayConfiguration display = package.DashboardDisplay
            ?? throw new InvalidOperationException("la Porsche doit déclarer un écran de tableau de bord");
        Require(display.Node.EndsWith("DISPLAY_243", StringComparison.Ordinal) && display.PageIds.SequenceEqual(["race1", "race2", "qual"])
            && display.FirstPage == "race1" && display.Layers is { Count: 3 } && display.Layers[2].HidesPage,
            "l’écran de la Porsche est DISPLAY_243, décrit en JSON avec les pages Race 1, Race 2 et Qual et les calques commun, carburant bas et limiteur");
        DashboardDisplayConfiguration timer = package.LapTimerDisplay
            ?? throw new InvalidOperationException("la Porsche doit déclarer l’afficheur de chrono (boîtier Racelogic)");
        Require(timer.Node.EndsWith("DISPALY_RACELOGIC_245", StringComparison.Ordinal) && timer.UvTransposed && timer.PageIds.SequenceEqual(["timer"])
            && timer.Pages[0].Elements.All(element => element.Font == "sevenSegment"),
            "l’afficheur de chrono de la Porsche est DISPALY_RACELOGIC_245, page timer en sept segments, UV transposées");

        DashboardPageConfiguration Page(string id, params DashboardScreenElementConfiguration[] elements) => new() { Id = id, Elements = [.. elements] };
        DashboardScreenElementConfiguration Text(string text) => new() { Type = "text", Text = text };
        ExpectInvalidDisplay(new() { Node = "", Pages = [Page("race")] }, "node");
        ExpectInvalidDisplay(new() { Node = "A" }, "pages");
        ExpectInvalidDisplay(new() { Node = "A", Pages = [Page("race"), Page("race")] }, "pages");
        ExpectInvalidDisplay(new() { Node = "A", Pages = [Page("race")], UvSize = [1f, 0f] }, "uvSize");
        ExpectInvalidDisplay(new() { Node = "A", Pages = [Page("race")], WidthPixels = 10 }, "widthPixels");
        ExpectInvalidDisplay(new() { Node = "A", FirstPage = "setup", Pages = [Page("race")] }, "firstPage");
        ExpectInvalidDisplay(new() { Node = "A", Pages = [Page("race", new DashboardScreenElementConfiguration { Type = "inconnu" })] }, "unknown element type");
        ExpectInvalidDisplay(new() { Node = "A", Pages = [Page("race", Text("{inconnue:0}"))] }, "source inconnue");
        ExpectInvalidDisplay(new() { Node = "A", Pages = [Page("race", Text("{rpm:0"))] }, "sans « } »");
        ExpectInvalidDisplay(new() { Node = "A", Pages = [Page("race", new DashboardScreenElementConfiguration { Type = "text", Text = "x", Color = "rouge" })] }, "is neither");
        ExpectInvalidDisplay(new() { Node = "A", Pages = [Page("race", new DashboardScreenElementConfiguration { Type = "bar", W = 10, H = 2 })] }, "needs value");
        ExpectInvalidDisplay(new() { Node = "A", Pages = [Page("race", new DashboardScreenElementConfiguration
            { Type = "text", Text = "x", When = new DashboardConditionConfiguration { Page = "absente" } })] }, "unknown page");
        new DashboardDisplayConfiguration { Node = "A", Pages = [Page("race", Text("{gear:gear} [{oilTempC:0}°]"))], Colors = new() { ["blanc"] = "#FFFFFF" } }.Validate();
        // Valeurs, interpolations et transformations : noms, expressions et courbes vérifiés au chargement.
        ExpectInvalidDisplay(new() { Node = "A", Pages = [Page("race")], Values = new() { ["x"] = "foo(rpm)" } }, "fonction inconnue");
        ExpectInvalidDisplay(new() { Node = "A", Pages = [Page("race")], Values = new() { ["rpm"] = "1" } }, "not a catalogue source");
        ExpectInvalidDisplay(new() { Node = "A", Pages = [Page("race")], Animations = new() { ["a"] = new() { Target = "rpm", Easing = "bounce" } } }, "easing");
        ExpectInvalidDisplay(new() { Node = "A", Pages = [Page("race", new DashboardScreenElementConfiguration { Type = "rect", ColorTo = "#FFFFFF" })] }, "go together");
        new DashboardDisplayConfiguration
        {
            Node = "A", Values = new() { ["k"] = "rpm / 1000" }, Animations = new() { ["g"] = new() { Target = "clamp(gear, 0, 8)" } },
            Pages = [Page("race", new DashboardScreenElementConfiguration { Type = "text", Text = "{k:0.0} {g:0}", Transform = new() { Scale = "1 + abs(gear - g)" } })],
        }.Validate();

        VehicleSpecs broken = specs;
        broken.Cockpit = new CockpitSpecs { Abs = new AidLevelSpecs { Levels = 12, DefaultLevel = 13 } };
        ExpectInvalidSpecs(broken, "un niveau par défaut au-dessus du maximum");
        broken.Cockpit = new CockpitSpecs { EngineMaps = [new EngineMapSpecs { Name = "X" }], DefaultEngineMap = 1 };
        ExpectInvalidSpecs(broken, "une cartographie par défaut inexistante");
        broken.Cockpit = new CockpitSpecs { EngineMaps = [new EngineMapSpecs { TorqueScale = 5f }] };
        ExpectInvalidSpecs(broken, "un couple hors plage");
        Console.WriteLine("  configuration : section cockpit et écran de la Porsche, refus des valeurs invalides");
    }

    /// <summary>Mercedes-AMG GT3 cockpit (estimated levels, see SPECIFICATIONS.md): 12 ABS and TC levels, bias, 10 pedal levels, three engine maps; Bosch display and lap timer.</summary>
    public static void AmgConfiguration(string packagePath)
    {
        VehiclePackageDefinition package = VehicleConfigLoader.LoadPackage(packagePath);
        CockpitSpecs cockpit = package.Physics.ToVehicleSpecs().Cockpit ?? throw new InvalidOperationException("l’AMG doit déclarer une section cockpit");
        Require(cockpit.Abs is { Levels: 12, DefaultLevel: 8 } && cockpit.TractionControl is { Levels: 12, DefaultLevel: 6 } && cockpit.BrakeBias is not null &&
            cockpit.ThrottleShape is { Levels: 10, DefaultLevel: 0 } && cockpit.EngineMaps is { Length: 3 } && cockpit.DefaultEngineMap == 0 &&
            cockpit.EngineMaps[0].TorqueScale == 1f && cockpit.EngineMaps.All(map => map.TorqueScale is > .5f and <= 1f && map.FuelFlowScale is > .5f and <= 1f),
            "l’AMG offre 12 niveaux d’ABS (8 par défaut) et de TC (6), une répartition, 10 niveaux de pédale et trois cartographies (RACE à pleine puissance)");
        Require(package.LapTimerDisplay is { } amgTimer && amgTimer.PageIds.SequenceEqual(["timer"])
            && package.DashboardDisplay is { } amgDisplay && amgDisplay.PageIds.SequenceEqual(["drive", "tyres", "timing"]),
            "l’AMG déclare l’écran Bosch (drive, tyres, timing) et l’afficheur de chrono");
        Console.WriteLine("  configuration : section cockpit de l’AMG");
    }

    /// <summary>Porsche 911 GT3 Cup (992) races without ABS or traction control: neither the fixed aids nor the cockpit settings may be created by default.</summary>
    public static void CupWithoutAids(string packagePath)
    {
        VehicleSpecs specs = VehicleConfigLoader.LoadPackage(packagePath).Physics.ToVehicleSpecs();
        Require(specs.Abs is null && specs.TractionControl is null, "la 992 Cup n’a ni ABS ni antipatinage fixes (aucune aide par défaut)");
        CockpitSpecs cockpit = specs.Cockpit ?? throw new InvalidOperationException("la 992 Cup doit déclarer une section cockpit (répartition, pédale, cartographie)");
        Require(cockpit.Abs is null && cockpit.TractionControl is null, "la 992 Cup n’offre aucun réglage d’ABS ni d’antipatinage au cockpit");
        Require(cockpit.BrakeBias is not null && cockpit.EngineMaps is { Length: 1 }, "la 992 Cup garde la répartition de freinage et une cartographie fixe");
        Console.WriteLine("  992 Cup sans ABS ni TC : specs et réglages cockpit absents");
    }

    /// <summary>The Porsche has a single fixed engine map; the tests of the selection mechanism give it three.</summary>
    private static VehicleSpecs WithThreeMaps(VehicleSpecs specs)
    {
        specs.Cockpit = specs.Cockpit! with
        {
            EngineMaps =
            [
                new EngineMapSpecs { Name = "RACE" },
                new EngineMapSpecs { Name = "WET", TorqueScale = 0.8f, ThrottleExponentScale = 1.4f, FuelFlowScale = 0.85f },
                new EngineMapSpecs { Name = "FUEL", TorqueScale = 0.94f, FuelFlowScale = 0.88f }
            ]
        };
        return specs;
    }

    public static void Signals(VehicleSpecs specs)
    {
        specs = WithThreeMaps(specs);
        float defaultFront = specs.DefaultFrontBrakeSharePercent;
        DashboardSignals defaults = Dashboard(specs, default);
        Require(Get(defaults, DashboardSignal.AbsLevel) == 8f && Get(defaults, DashboardSignal.TcLevel) == 6f &&
            Get(defaults, DashboardSignal.ThrottleShape) == 0f &&
            MathF.Abs(Get(defaults, DashboardSignal.BrakeBiasFrontPercent) - defaultFront) < 0.01f &&
            Get(defaults, DashboardSignal.EngineMap) == 1f,
            "sans choix du pilote, les signaux donnent les niveaux par défaut et la répartition de la voiture");

        DashboardSignals chosen = Dashboard(specs, new CockpitSelection
        {
            AbsLevel = 3, TcLevel = 0, BrakeBiasOffsetPercent = 2.5f, EngineMap = 2, ThrottleLevel = 4
        });
        Require(Get(chosen, DashboardSignal.AbsLevel) == 3f && Get(chosen, DashboardSignal.TcLevel) == 0f &&
            MathF.Abs(Get(chosen, DashboardSignal.BrakeBiasFrontPercent) - (defaultFront + 2.5f)) < 0.01f &&
            Get(chosen, DashboardSignal.EngineMap) == 3f && Get(chosen, DashboardSignal.ThrottleShape) == 4f,
            "le choix du pilote (ABS 3, TC coupé, +2,5 points, cartographie 3, pédale 4) doit être publié");

        DashboardSignals clamped = Dashboard(specs, new CockpitSelection
        {
            AbsLevel = 99, TcLevel = -4, BrakeBiasOffsetPercent = 50f, EngineMap = 9, ThrottleLevel = 99
        });
        Require(Get(clamped, DashboardSignal.AbsLevel) == 12f && Get(clamped, DashboardSignal.TcLevel) == 0f &&
            MathF.Abs(Get(clamped, DashboardSignal.BrakeBiasFrontPercent) - (defaultFront + 6f)) < 0.01f &&
            Get(clamped, DashboardSignal.EngineMap) == 3f && Get(clamped, DashboardSignal.ThrottleShape) == 10f,
            "un choix hors plage doit être borné par la voiture");

        VehicleSpecs fixedCar = specs;
        fixedCar.Cockpit = null;
        DashboardSignals fixedSignals = Dashboard(fixedCar, new CockpitSelection { AbsLevel = 1, TcLevel = 1, EngineMap = 2, BrakeBiasOffsetPercent = 3f });
        Require(!fixedSignals.IsAvailable(DashboardSignal.AbsLevel) && !fixedSignals.IsAvailable(DashboardSignal.TcLevel) &&
            !fixedSignals.IsAvailable(DashboardSignal.BrakeBiasFrontPercent) && !fixedSignals.IsAvailable(DashboardSignal.EngineMap) &&
            !fixedSignals.IsAvailable(DashboardSignal.ThrottleShape),
            "sans section cockpit, les réglages sont fixes : aucun signal et aucun effet du choix");
        VehicleSpecs noAbs = specs;
        noAbs.Abs = null;
        Require(!Dashboard(noAbs, default).IsAvailable(DashboardSignal.AbsLevel),
            "un niveau d’ABS n’a pas de sens sans ABS");
        Console.WriteLine("  signaux : niveaux par défaut, choix publiés, bornes, absence sans section cockpit");
    }

    public static void Aids(VehicleSpecs specs)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        const float Speed = 200f / 3.6f;

        float standard = CalibrationScenarios.Braking(specs, Speed, 1f, out float lockedStandard);
        float explicitDefault = CalibrationScenarios.Braking(specs, Speed, 1f, out _, new CockpitSelection { AbsLevel = 8, TcLevel = 6, EngineMap = 0, ThrottleLevel = 0, BrakeBiasOffsetPercent = 0f });
        Require(float.IsFinite(standard) && standard == explicitDefault,
            $"le niveau par défaut doit reproduire le freinage de la voiture sans choix ({standard:F2} contre {explicitDefault:F2} m)");

        float off = CalibrationScenarios.Braking(specs, Speed, 1f, out float lockedOff, new CockpitSelection { AbsLevel = 0 });
        float high = CalibrationScenarios.Braking(specs, Speed, 1f, out float lockedHigh, new CockpitSelection { AbsLevel = 12 });
        float low = CalibrationScenarios.Braking(specs, Speed, 1f, out float lockedLow, new CockpitSelection { AbsLevel = 1 });
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  ABS 200-0 km/h : coupé {off:F1} m (blocage {lockedOff:F2} s), 1 {low:F1} m ({lockedLow:F2} s), 6 {standard:F1} m ({lockedStandard:F2} s), 12 {high:F1} m ({lockedHigh:F2} s)"));
        Require(lockedOff > 0.2f && lockedStandard < 0.08f && lockedHigh < 0.08f,
            "ABS coupé : les roues bloquent ; ABS actif (6 ou 12) : elles ne bloquent pas");
        Require(float.IsFinite(high) && float.IsFinite(low) && (high != standard || low != standard),
            "changer de niveau d’ABS doit changer le freinage");

        (float slipDefault, float timeDefault) = CalibrationScenarios.WetLaunch(specs);
        (float slipOff, _) = CalibrationScenarios.WetLaunch(specs, new CockpitSelection { TcLevel = 0 });
        (float slipHigh, float timeHigh) = CalibrationScenarios.WetLaunch(specs, new CockpitSelection { TcLevel = 12 });
        (float slipLow, _) = CalibrationScenarios.WetLaunch(specs, new CockpitSelection { TcLevel = 1 });
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  TC sur sol mouillé : glissement coupé {slipOff:P0}, 1 {slipLow:P0}, 6 {slipDefault:P0} ({timeDefault:F2} s), 12 {slipHigh:P0} ({timeHigh:F2} s)"));
        Require(slipOff > slipDefault * 1.3f, "TC coupé : la voiture doit patiner nettement plus qu’au niveau par défaut");
        Require(slipLow > slipDefault && slipHigh < slipDefault,
            "un TC plus bas tolère plus de patinage, un TC plus haut en tolère moins");
        Console.WriteLine("  aides : ABS et TC changent réellement le freinage et la motricité");
    }

    public static void BrakeBias(VehicleSpecs specs)
    {
        // Without the ABS, the axle given more torque locks first: the slip of the two axles tells the balance.
        (float frontForward, float rearForward) = WorstAxleSlip(specs, 6f);
        (float frontRearward, float rearRearward) = WorstAxleSlip(specs, -6f);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  répartition +6 : glissement AV {frontForward:F2} AR {rearForward:F2} ; -6 : AV {frontRearward:F2} AR {rearRearward:F2}"));
        Require(frontForward - rearForward < frontRearward - rearRearward - 0.02f,
            "plus de frein à l’avant doit bloquer l’avant plus tôt que l’arrière, et inversement");
        Require(frontForward < frontRearward && rearForward > rearRearward,
            "la répartition déplace le couple de freinage entre les essieux");
    }

    private static (float Front, float Rear) WorstAxleSlip(VehicleSpecs specs, float offsetPercent)
    {
        VehicleSpecs noAbs = specs;
        noAbs.Abs = null;
        VehicleSimulator sim = Create(noAbs);
        CockpitSelection selection = new() { BrakeBiasOffsetPercent = offsetPercent };
        DriverInputs go = new() { RequestedGear = 3, Throttle = 1f, Cockpit = selection };
        for (int i = 0; i < 400 * 30 && sim.ReadSnapshot().LinearVelocityMps.Length() < 120f / 3.6f; i++) sim.Step(Dt, in go);
        DriverInputs stop = new() { RequestedGear = 0, Brake = 0.55f, Cockpit = selection };
        float front = 0f, rear = 0f;
        for (int i = 0; i < 400; i++)
        {
            sim.Step(Dt, in stop);
            PhysicsTelemetry t = sim.ReadTelemetry();
            front = MathF.Min(front, MathF.Min(t.FrontLeft.LongitudinalSlipRatio, t.FrontRight.LongitudinalSlipRatio));
            rear = MathF.Min(rear, MathF.Min(t.RearLeft.LongitudinalSlipRatio, t.RearRight.LongitudinalSlipRatio));
        }
        return (front, rear);
    }

    public static void ThrottleShape(VehicleSpecs specs)
    {
        ThrottleShapeSpecs shape = new();
        Require(shape.Shape(0.37f, 0) == 0.37f && shape.Shape(0f, 10) == 0f && shape.Shape(1f, 10) == 1f &&
            MathF.Abs(shape.Shape(0.5f, 10) - 0.5f) < 1e-6f && shape.Shape(0.25f, 10) < 0.25f && shape.Shape(0.75f, 10) > 0.75f &&
            shape.Shape(0.25f, 5) is > 0.125f and < 0.25f && shape.Shape(2f, 10) == 1f,
            "niveau 0 : pédale linéaire ; niveau 10 : courbe en S (moins de couple au début et à la fin, autant au milieu), niveaux intermédiaires entre les deux");

        float linear25 = TorqueAtRpm(specs, 0, 0.25f), shaped25 = TorqueAtRpm(specs, 0, 0.25f, throttleLevel: 10);
        float linear75 = TorqueAtRpm(specs, 0, 0.75f), shaped75 = TorqueAtRpm(specs, 0, 0.75f, throttleLevel: 10);
        float linear50 = TorqueAtRpm(specs, 0, 0.5f), shaped50 = TorqueAtRpm(specs, 0, 0.5f, throttleLevel: 10);
        float explicitLinear = TorqueAtRpm(specs, 0, 0.25f, throttleLevel: 0);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  pédale à 5 000 tr/min : 25 % {linear25:F0} → {shaped25:F0} N·m, 50 % {linear50:F0} → {shaped50:F0}, 75 % {linear75:F0} → {shaped75:F0}"));
        Require(linear25 == explicitLinear, "le niveau 0 doit reproduire la voiture sans réglage");
        Require(shaped25 < linear25 * 0.9f && shaped75 > linear75 * 1.02f && MathF.Abs(shaped50 / linear50 - 1f) < 0.03f,
            "au niveau 10, le couple baisse à 25 % de pédale, augmente à 75 % et reste égal à 50 %");
    }

    public static void EngineMaps(VehicleSpecs specs)
    {
        specs = WithThreeMaps(specs);
        float race = TorqueAtRpm(specs, 0, 1f), wet = TorqueAtRpm(specs, 1, 1f), eco = TorqueAtRpm(specs, 2, 1f);
        float wetHalf = TorqueAtRpm(specs, 1, 0.5f), raceHalf = TorqueAtRpm(specs, 0, 0.5f);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  cartographies à 5 000 tr/min, pleine charge : course {race:F0} N·m, pluie {wet:F0}, économie {eco:F0} ; mi-charge course {raceHalf:F0}, pluie {wetHalf:F0}"));
        Require(race > 300f && MathF.Abs(wet / race - 0.8f) < 0.04f && MathF.Abs(eco / race - 0.94f) < 0.04f,
            "le couple de chaque cartographie suit son échelle de couple (pluie 0,80, économie 0,94)");
        Require(wetHalf / raceHalf < wet / race - 0.05f,
            "la cartographie pluie adoucit la pédale : à mi-charge, l’écart de couple s’accentue");

        float raceFuel = FuelBurned(specs, 0), ecoFuel = FuelBurned(specs, 2);
        float ratio = ecoFuel / raceFuel;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  consommation sous limiteur : course {raceFuel * 1000f:F0} g, économie {ecoFuel * 1000f:F0} g (rapport {ratio:F2})"));
        Require(raceFuel > 0.02f && ratio is > 0.82f and < 0.92f,
            "la cartographie économie consomme moins (débit 0,88 ; le moteur reste au limiteur dans cet essai)");
    }

    private static float TorqueAtRpm(VehicleSpecs specs, int map, float throttle, int? throttleLevel = null)
    {
        VehicleSimulator sim = Create(specs);
        DriverInputs inputs = new() { RequestedGear = 0, Throttle = throttle, Cockpit = new CockpitSelection { EngineMap = map, ThrottleLevel = throttleLevel } };
        for (int i = 0; i < 400 * 5 && sim.ReadTelemetry().EngineRpm < 5000f; i++) sim.Step(Dt, in inputs);
        return sim.ReadTelemetry().Engine.AppliedCombustionTorqueNm;
    }

    private static float FuelBurned(VehicleSpecs specs, int map)
    {
        VehicleSimulator sim = Create(specs);
        DriverInputs inputs = new() { RequestedGear = 0, Throttle = 1f, Cockpit = new CockpitSelection { EngineMap = map } };
        for (int i = 0; i < 400 * 4; i++) sim.Step(Dt, in inputs);
        float start = Get(sim.ReadSnapshot().Dashboard, DashboardSignal.FuelKg);
        for (int i = 0; i < 400 * 4; i++) sim.Step(Dt, in inputs);
        return start - Get(sim.ReadSnapshot().Dashboard, DashboardSignal.FuelKg);
    }

    public static void ControlsAndSettings()
    {
        ControlActionKind[] actions =
        [
            ControlActionKind.AbsIncrease, ControlActionKind.AbsDecrease, ControlActionKind.TcIncrease, ControlActionKind.TcDecrease,
            ControlActionKind.BrakeBiasForward, ControlActionKind.BrakeBiasRearward, ControlActionKind.EngineMapNext,
            ControlActionKind.EngineMapPrevious, ControlActionKind.DashboardPageNext, ControlActionKind.DashboardPagePrevious,
            ControlActionKind.ThrottleShapeIncrease, ControlActionKind.ThrottleShapeDecrease
        ];
        ControlProfile keys = ControlDefaults.Keyboard("K", new KeyboardBindings(1, 2, 3, 4, 5, 6, 7, 8, 9));
        Require(actions.All(kind => ControlCatalog.ForVehicle(0).Any(d => d.Action.Kind == kind && d.AcceptsDigital && !d.AcceptsAxis)) &&
            actions.All(kind => keys.GetBindings(kind).IsEmpty),
            "les douze commandes de cockpit sont numériques et sans affectation par défaut");

        VehicleUserSettings bounds = new VehicleUserSettings
        {
            AbsLevel = 99, TcLevel = -3, BrakeBiasOffsetPercent = float.NaN, EngineMap = 77, ThrottleLevel = 50
        }.Normalized();
        Require(bounds.AbsLevel == 32 && bounds.TcLevel == 0 && bounds.BrakeBiasOffsetPercent is null && bounds.EngineMap == 32 && bounds.ThrottleLevel == 32,
            "les réglages de cockpit enregistrés sont bornés et NaN revient au défaut");
        Require(new VehicleUserSettings().IsDefault && new VehicleUserSettings { BrakeBiasOffsetPercent = 0f }.IsDefault &&
            !new VehicleUserSettings { AbsLevel = 0 }.IsDefault && !new VehicleUserSettings { EngineMap = 1 }.IsDefault &&
            !new VehicleUserSettings { ThrottleLevel = 0 }.IsDefault,
            "un réglage de cockpit modifié empêche la suppression de l’entrée, un décalage nul non");

        string directory = Path.Combine(AppContext.BaseDirectory, HeadlessEnvironment.UniqueName("cockpit-test-"));
        Directory.CreateDirectory(directory);
        try
        {
            VehicleSettingsLibrary library = new();
            library.Set("porsche", new VehicleUserSettings { AbsLevel = 3, TcLevel = 0, BrakeBiasOffsetPercent = -1.5f, EngineMap = 2, ThrottleLevel = 7 });
            new VehicleSettingsStore(directory).Save(library);
            VehicleUserSettings loaded = (new VehicleSettingsStore(directory).Load().Library ?? throw new InvalidOperationException("absent")).Get("porsche");
            Require(loaded.AbsLevel == 3 && loaded.TcLevel == 0 && loaded.BrakeBiasOffsetPercent == -1.5f && loaded.EngineMap == 2 && loaded.ThrottleLevel == 7,
                "les réglages de cockpit d’un véhicule doivent survivre à l’aller-retour disque");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }

        // The selection held by the controls host reaches the solver, also while the controls are disabled.
        ConfiguredDriver driver = new(new VehicleConfiguration
        {
            SteeringRatio = 15f, WheelbaseMeters = 2.5f, Gearbox = new GearboxConfiguration { ForwardRatios = [3f, 2f, 1.5f], FinalDriveRatio = 3.5f }
        });
        DriverControlSettings sequential = new(SessionMode.Sequential);
        CockpitSelection chosen = new() { AbsLevel = 4, TcLevel = 9, BrakeBiasOffsetPercent = 1f, EngineMap = 1, ThrottleLevel = 3 };
        driver.Capture(1, 1, in sequential, new NormalizedDrivingControls { Enabled = true, Cockpit = chosen });
        DriverInputs command = driver.GetCommand(new DriverStep(1, PhysicsSession.ReferenceStepDeltaSeconds, 1), default);
        Require(command.Cockpit.AbsLevel == 4 && command.Cockpit.TcLevel == 9 && command.Cockpit.BrakeBiasOffsetPercent == 1f && command.Cockpit.EngineMap == 1 && command.Cockpit.ThrottleLevel == 3,
            "le pilote doit transmettre le choix de cockpit au solveur");
        driver.Capture(1, 1, in sequential, new NormalizedDrivingControls { Cockpit = chosen });
        Require(driver.GetCommand(new DriverStep(2, PhysicsSession.ReferenceStepDeltaSeconds, 1), default).Cockpit.AbsLevel == 4,
            "le choix de cockpit doit rester appliqué quand les commandes sont désactivées (perte de focus)");
        Console.WriteLine("  commandes et réglages : catalogue, bornes, persistance par véhicule, transmission au solveur");
    }

    private static DashboardSignals Dashboard(VehicleSpecs specs, CockpitSelection selection)
    {
        VehicleSimulator sim = Create(specs);
        DriverInputs inputs = new() { RequestedGear = 1, Cockpit = selection };
        sim.Step(Dt, in inputs);
        return sim.ReadSnapshot().Dashboard;
    }

    private static float Get(DashboardSignals signals, string id) =>
        signals.TryGet(id, out float value) ? value : throw new InvalidOperationException($"signal {id} indisponible");

    private static VehicleSimulator Create(VehicleSpecs specs)
    {
        VehicleSimulator sim = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        sim.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity, 1));
        return sim;
    }

    private static void ExpectInvalidDisplay(DashboardDisplayConfiguration configuration, string fragment)
    {
        try
        {
            configuration.Validate();
        }
        catch (InvalidDataException exception)
        {
            Require(exception.Message.Contains(fragment, StringComparison.Ordinal),
                $"message de configuration d’écran peu clair : « {exception.Message} » (attendu : {fragment})");
            return;
        }
        throw new InvalidOperationException($"la configuration d’écran invalide aurait dû être refusée ({fragment})");
    }

    private static void ExpectInvalidSpecs(VehicleSpecs specs, string reason)
    {
        Require(!specs.IsValid, $"des spécifications avec {reason} doivent être refusées");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
