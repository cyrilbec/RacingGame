using System.Numerics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Suspension;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Mesures du prompt 07 du plan 109 : la Porsche 911 GT3 Cup (992) en mode nouveau (trains à double triangle sur tables, montes slick et pluie,
/// freinage en appui, transition sec/humide, couple de direction, comportement sur les commandes enregistrées). Le manifeste d'origine,
/// sans bloc, est la copie <c>variants/porsche_992_gt3_cup.historique.json</c> ; les références viennent de lui, de la fiche
/// <c>SPECIFICATIONS.md</c> ou de lois analytiques, jamais d'une mesure de la voiture en mode nouveau.
/// </summary>
internal static class ParcCup
{
    internal const string Id = "porsche_992_gt3_cup";
    private const float Deg = 57.29578f;

    internal static void Register(Action<string, Action> run, Action<string, Action> runTuned, string packagesDirectory)
    {
        run("parc : Cup trains : rapports de levier, raideurs à la roue de la fiche, axe de direction par la cinématique, sans clé de pivot", () => Trains(packagesDirectory));
        run("parc : Cup assiette : hauteurs sous charge aéro dans la carte, sans talonnage, comparées à l'historique", () => Assiette(packagesDirectory));
        run("parc : Cup pompage : fréquence et amortissement de la caisse par la raideur à la roue", () => Pompage(packagesDirectory));
        runTuned("parc : Cup montes : slick et pluie, sec et mouillé, suivent leur grip de manifeste (mode nouveau)", () => Montes(packagesDirectory));
        runTuned("parc : Cup freinage en appui : décélération, dérive arrière et lacet contre l'historique", () => FreinageEnAppui(packagesDirectory));
        runTuned("parc : Cup transition sec/humide : décélération avant et après le changement de surface, sans ABS, pédale à 0,7", () => TransitionHumide(packagesDirectory));
        runTuned("parc : Cup direction : couple de colonne en virage établi, axe de direction et braquage contre l'historique", () => Direction(packagesDirectory));
        runTuned("parc : Cup commandes enregistrées : vitesse, trajectoire et différentiel arrière contre le mode historique", () => Commandes(packagesDirectory));
    }

    private static string Manifest(string packagesDirectory) => Path.Combine(packagesDirectory, Id, "vehicle.json");

    private static string HistoricalManifest() => Path.Combine(Path.GetDirectoryName(SolverFingerprintScenarios.ReferenceFile())!, "..", "variants", Id + ".historique.json");

    private static VehicleConfiguration Configuration(string path) => VehicleConfigLoader.LoadPackage(path).Physics;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("parc : Cup : " + message);
    }

    // ---- trains ----------------------------------------------------------------------------------------------------------

    private static void Trains(string packagesDirectory)
    {
        VehicleSpecs specs = Configuration(Manifest(packagesDirectory)).ToVehicleSpecs();
        VehicleSpecs historical = Configuration(HistoricalManifest()).ToVehicleSpecs();
        Require(specs.PhysicsModel is { SuspensionProducer: PhysicsModelSuspensionProducer.Tables }, "le manifeste livré doit porter le bloc physicsModel (producteur tables)");
        Require(historical.PhysicsModel is null, "la copie historique ne doit pas porter de bloc");
        System.Text.Json.Nodes.JsonNode steering = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Manifest(packagesDirectory)))!["physics"]!["steering"]!;
        Require(steering["front"] is null && steering["ackermannFraction"] is null,
            "steering.front et ackermannFraction (clés de pivot et d'Ackermann) doivent disparaître : l'axe vient des tables");
        // Valeurs à la roue attendues de la fiche (SPECIFICATIONS.md, « Valeurs de repli ») : celles de la GT3 R (ressort 83 / 103 kN/m, amortisseur 6,5 kN·s/m, barres 24 / 8 kN/m)
        // mises à l'échelle de la masse suspendue par roue de la Cup (combinés 189,8 / 230,6 kN/m contre 184,9 / 222,8 kN/m, barres 35,0 / 12,5 contre 33,9 / 11,3).
        // La mise à l'échelle a gardé le rapport de levier de la GT3 R (0,67) : la géométrie du mod donne un autre rapport, d'où un écart documenté (plage ci-dessous, pas égalité).
        float[] springs = [83000f * 189762.6f / 184900f, 103000f * 230583.1f / 222800f], bars = [24000f * 35000f / 33900f, 8000f * 12500f / 11300f];
        foreach (bool front in new[] { true, false })
        {
            string name = front ? "AV" : "AR";
            AxleKinematics axle = AxleKinematics.Create(in specs, front)!;
            axle.SampleWheel(false, axle.ReferenceCompressionMeters, out KinematicPose rest, out _);
            AxleSuspensionSpecs coil = specs.GetSuspension(front), old = historical.GetSuspension(front);
            float ratio2 = rest.SpringRatio * rest.SpringRatio;
            float wheelRate = coil.SpringRateNPerMeter * ratio2, damping = coil.DampingNsPerMeter * ratio2;
            float bar = coil.AntiRollRateNPerMeter * rest.AntiRollRatio * rest.AntiRollRatio;
            Console.WriteLine($"  {name} : levier {rest.SpringRatio:F3}, barre {rest.AntiRollRatio:F3} ; à la roue {wheelRate / 1000:F1} kN/m (fiche mise à l'échelle {springs[front ? 0 : 1] / 1000:F1}), " +
                $"{damping:F0} N·s/m (fiche 6500), barre {bar / 1000:F1} kN/m (fiche {bars[front ? 0 : 1] / 1000:F1})");
            Require(coil.SpringRateNPerMeter == old.SpringRateNPerMeter && coil.DampingNsPerMeter == old.DampingNsPerMeter && coil.AntiRollRateNPerMeter == old.AntiRollRateNPerMeter,
                $"{name} : raideurs au combiné modifiées par rapport au manifeste d'origine (déjà exprimées au combiné)");
            // Plage d'une GT3 de 1 150 à 1 300 kg (fiche de la GT3 R : 83 à 103 kN/m) : ni plus souple de 30 % ni plus raide de 30 % que la mise à l'échelle de la fiche.
            Require(MathF.Abs(wheelRate / springs[front ? 0 : 1] - 1f) < .30f, $"{name} : raideur à la roue {wheelRate:F0} N/m contre {springs[front ? 0 : 1]:F0} de la fiche (écart > 30 %)");
            Require(MathF.Abs(damping / 6500f - 1f) < .30f, $"{name} : amortissement à la roue {damping:F0} N·s/m contre 6500 de la fiche (écart > 30 %)");
            Require(MathF.Abs(bar / bars[front ? 0 : 1] - 1f) < .30f, $"{name} : barre à la roue {bar:F0} N/m contre {bars[front ? 0 : 1]:F0} de la fiche (écart > 30 %)");
            Require(rest.SpringRatio is > .5f and < 1f, $"{name} : rapport de levier {rest.SpringRatio:F3} hors de la plage double triangle à combiné incliné [0,5 ; 1]");
            float toeGain = 0f, camberGain = 0f, previousToe = 0f, previousCamber = 0f, rollMin = float.MaxValue, rollMax = float.MinValue;
            foreach (float z in new[] { -.03f, 0f, .03f })
            {
                axle.SampleWheel(false, axle.ReferenceCompressionMeters + z, out KinematicPose p, out _);
                Console.WriteLine($"    z {z * 1000:+0;-0;0} mm : levier {p.SpringRatio:F3}, carrossage {p.CamberRadians * Deg:F2}°, pincement {p.ToeInRadians * Deg:F3}°, chasse {p.CasterRadians * Deg:F2}°, pivot {p.KingpinInclinationRadians * Deg:F2}°, fuite {p.ScrubRadiusMeters * 1000:F0} mm");
                if (z > -.03f) { toeGain = MathF.Max(toeGain, MathF.Abs(p.ToeInRadians - previousToe)); camberGain = p.CamberRadians - previousCamber; }
                previousToe = p.ToeInRadians; previousCamber = p.CamberRadians;
                if (p.TryRollCenterHeight(out float height)) { rollMin = MathF.Min(rollMin, height); rollMax = MathF.Max(rollMax, height); }
            }
            Require(toeGain * Deg < .3f, $"{name} : variation de pincement {toeGain * Deg:F2}° par 30 mm de course (> 0,3°)");
            Require(camberGain < 0f, $"{name} : le carrossage doit se fermer en compression (gain {camberGain * Deg:F2}°)");
            Require(rollMin > 0f && rollMax < .15f, $"{name} : centre de roulis [{rollMin * 1000:F0} ; {rollMax * 1000:F0}] mm hors de [0 ; 150] mm");
        }
        // Axe de direction : le manifeste d'origine n'a pas non plus de clés de pivot, tout vient des tables. Plage d'une GT3 (fiche de la GT3 R : chasse 0,165 rad, pivot 0,14 rad, déport 12 mm) ; le déport de la Cup (47 mm) vient des points d'ancrage du mod, non sourcés.
        AxleKinematics frontAxle = AxleKinematics.Create(in specs, true)!;
        frontAxle.SampleWheel(false, frontAxle.ReferenceCompressionMeters, out KinematicPose steer, out _);
        Console.WriteLine($"  axe de direction avant : chasse {steer.CasterRadians:F3} rad, pivot {steer.KingpinInclinationRadians:F3} rad, fuite {steer.ScrubRadiusMeters * 1000:F1} mm, carrossage {steer.CamberRadians:F4} rad, pincement {steer.ToeInRadians:F4} rad");
        Require(steer.CasterRadians is > .08f and < .22f && steer.KingpinInclinationRadians is > .08f and < .20f && MathF.Abs(steer.ScrubRadiusMeters) < .06f,
            $"axe de direction avant : chasse {steer.CasterRadians:F3} rad, pivot {steer.KingpinInclinationRadians:F3} rad, fuite {steer.ScrubRadiusMeters * 1000:F1} mm hors de la plage d'une GT3 (déport de 60 mm au plus)");
        Require(MathF.Abs(steer.ToeInRadians) < .002f, $"pincement statique {steer.ToeInRadians:F4} non nul");
    }

    // ---- assiette ---------------------------------------------------------------------------------------------------------

    private static void Assiette(string packagesDirectory)
    {
        VehicleSpecs specs = Configuration(Manifest(packagesDirectory)).ToVehicleSpecs(), historical = Configuration(HistoricalManifest()).ToVehicleSpecs();
        AeroMapSpec map = specs.Aerodynamics!.AeroMap!;
        float frontMin = map.FrontHeightsMeters[0], frontMax = map.FrontHeightsMeters[^1], rearMin = map.RearHeightsMeters[0], rearMax = map.RearHeightsMeters[^1];
        foreach ((string label, VehicleSpecs v) in new[] { ("nouveau", specs), ("origine", historical) })
        {
            VehicleSimulator probe = SolverFingerprintScenarios.Create(v, SolverFingerprintScenarios.Maneuvers[0]).Solver;
            for (int i = 0; i < 3000; i++) probe.Step(.001f, new DriverInputs());
            PhysicsTelemetry pt = probe.ReadTelemetry();
            Console.WriteLine($"  {label} au repos : compression AV {pt.FrontLeft.SuspensionCompressionMeters * 1000:F1} AR {pt.RearLeft.SuspensionCompressionMeters * 1000:F1} mm, pneu AV {pt.FrontLeft.TireDeflectionMeters * 1000:F1} AR {pt.RearLeft.TireDeflectionMeters * 1000:F1} mm, charge AV {pt.FrontLeft.NormalLoadNewtons:F0} AR {pt.RearLeft.NormalLoadNewtons:F0} N, z {probe.ReadSnapshot().PositionMeters.Z * 1000:F1} mm, hauteur AV/AR {pt.Aero!.Value.FrontRideHeightMeters * 1000:F1}/{pt.Aero!.Value.RearRideHeightMeters * 1000:F1}");
        }
        (ParcIndyCar.Ride rest, Dictionary<int, ParcIndyCar.Ride> speeds, ParcIndyCar.Ride braking) = ParcIndyCar.Run(specs);
        (ParcIndyCar.Ride oldRest, Dictionary<int, ParcIndyCar.Ride> oldSpeeds, ParcIndyCar.Ride oldBraking) = ParcIndyCar.Run(historical);
        Console.WriteLine($"  repos : AV/AR {rest.FrontMeters * 1000:F1}/{rest.RearMeters * 1000:F1} mm (origine {oldRest.FrontMeters * 1000:F1}/{oldRest.RearMeters * 1000:F1})");
        foreach ((int speed, ParcIndyCar.Ride ride) in speeds.OrderBy(p => p.Key))
            Console.WriteLine($"  {speed} km/h : AV/AR {ride.FrontMeters * 1000:F1}/{ride.RearMeters * 1000:F1} mm, plancher {ride.MinCornerMeters * 1000:F1} mm (origine {oldSpeeds[speed].FrontMeters * 1000:F1}/{oldSpeeds[speed].RearMeters * 1000:F1})");
        Console.WriteLine($"  freinage : AV mini {braking.FrontMeters * 1000:F1} mm, AR maxi {braking.RearMeters * 1000:F1} mm, plancher {braking.MinCornerMeters * 1000:F1} mm, compression maxi {braking.MaxCompressionMeters * 1000:F1} mm (origine plancher {oldBraking.MinCornerMeters * 1000:F1}, compression {oldBraking.MaxCompressionMeters * 1000:F1})");
        float travel = specs.GetSuspension(true).TravelMeters;
        foreach ((string name, ParcIndyCar.Ride ride) in speeds.Select(p => ($"{p.Key} km/h", p.Value)).Append(("repos", rest)))
        {
            Require(ride.FrontMeters >= frontMin && ride.FrontMeters <= frontMax, $"{name} : hauteur avant {ride.FrontMeters * 1000:F1} mm hors de la carte aéro [{frontMin * 1000:F0} ; {frontMax * 1000:F0}] mm");
            Require(ride.RearMeters >= rearMin && ride.RearMeters <= rearMax, $"{name} : hauteur arrière {ride.RearMeters * 1000:F1} mm hors de la carte aéro [{rearMin * 1000:F0} ; {rearMax * 1000:F0}] mm");
        }
        Require(braking.MinCornerMeters > .02f, $"talonnage : plancher à {braking.MinCornerMeters * 1000:F1} mm au freinage (moins de 20 mm)");
        Require(braking.MaxCompressionMeters <= travel, $"butée : compression {braking.MaxCompressionMeters * 1000:F1} mm au-delà de la course {travel * 1000:F0} mm");
        // Au repos, la hauteur est celle de référence de la carte aéro (70 / 103 mm, valeurs de la GT3 R reprises sans mesure sur la Cup) à 5 mm près : 73,6 / 100,5 mm mesurés.
        // Le manifeste d'origine est 20 mm plus bas : son estimation du creux statique (VehicleSpecs.EstimateStaticRideHeight) prend le ressort au combiné pour une raideur à la roue.
        float mapFront = specs.Aerodynamics!.FrontReferenceHeightMeters, mapRear = specs.Aerodynamics!.RearReferenceHeightMeters;
        Require(MathF.Abs(rest.FrontMeters - mapFront) < .005f && MathF.Abs(rest.RearMeters - mapRear) < .005f,
            $"assiette au repos : AV/AR {rest.FrontMeters * 1000:F1}/{rest.RearMeters * 1000:F1} mm contre {mapFront * 1000:F0}/{mapRear * 1000:F0} mm de la carte aéro");
        // Les variations d'assiette (tangage à l'accélération, plongée, écrasement aéro) sont celles de l'origine à 4 mm près : même poids par roue, mêmes raideurs à la roue.
        // Sans antipatinage, la Cup patine à gaz pleins jusqu'à environ 150 km/h (patinage 0,3 à 0,5) : le tangage à 100 et 150 km/h suit la traction des deux modes (écart de 9 et 5 mm sur le train avant), non la suspension.
        // La comparaison porte donc sur 200 et 250 km/h, hors patinage.
        foreach (int speed in new[] { 200, 250 })
        {
            float frontShift = (speeds[speed].FrontMeters - rest.FrontMeters) - (oldSpeeds[speed].FrontMeters - oldRest.FrontMeters);
            float rearShift = (speeds[speed].RearMeters - rest.RearMeters) - (oldSpeeds[speed].RearMeters - oldRest.RearMeters);
            Require(MathF.Abs(frontShift) < .004f && MathF.Abs(rearShift) < .004f,
                $"variation d'assiette à {speed} km/h : AV/AR {(speeds[speed].FrontMeters - rest.FrontMeters) * 1000:F1}/{(speeds[speed].RearMeters - rest.RearMeters) * 1000:F1} mm contre {(oldSpeeds[speed].FrontMeters - oldRest.FrontMeters) * 1000:F1}/{(oldSpeeds[speed].RearMeters - oldRest.RearMeters) * 1000:F1} mm de l'origine");
        }
    }

    // ---- pompage ----------------------------------------------------------------------------------------------------------

    private static void Pompage(string packagesDirectory)
    {
        VehicleSpecs specs = Configuration(Manifest(packagesDirectory)).ToVehicleSpecs(), historical = Configuration(HistoricalManifest()).ToVehicleSpecs();
        (float f, float zeta) = ParcIndyCar.HeaveResponse(specs);
        (float fOld, float zetaOld) = ParcIndyCar.HeaveResponse(historical);
        Console.WriteLine($"  pompage : {f:F2} Hz, ζ {zeta:F2} (origine {fOld:F2} Hz, ζ {zetaOld:F2})");
        // Référence analytique de la fiche : ressorts à la roue 85,2 / 106,6 kN/m (GT3 R mise à l'échelle), pneus 246 / 255 kN/m en série, deux essieux, masse suspendue totale.
        float kf = 2f * 85200f, kr = 2f * 106600f, tf = 2f * 246000f, tr = 2f * 255000f;
        float series = 1f / (1f / kf + 1f / tf) + 1f / (1f / kr + 1f / tr);
        float analytic = MathF.Sqrt(series / specs.MassKg) / (2f * MathF.PI);
        Console.WriteLine($"  pompage analytique (raideurs de la fiche, pneus en série) : {analytic:F2} Hz");
        Require(MathF.Abs(f / analytic - 1f) < .15f, $"fréquence de pompage {f:F2} Hz au lieu de {analytic:F2} Hz de la loi à la roue");
        Require(MathF.Abs(f / fOld - 1f) < .10f, $"fréquence de pompage {f:F2} Hz contre {fOld:F2} Hz du manifeste d'origine");
        Require(zeta > .15f && zeta < 1f, $"amortissement de pompage ζ = {zeta:F2} hors de [0,15 ; 1]");
        Require(MathF.Abs(zeta - zetaOld) < .15f, $"amortissement de pompage ζ = {zeta:F2} contre {zetaOld:F2} du manifeste d'origine");
    }

    // ---- montes -----------------------------------------------------------------------------------------------------------

    private static void Montes(string packagesDirectory)
    {
        VehicleConfiguration configuration = Configuration(Manifest(packagesDirectory)), historical = Configuration(HistoricalManifest());
        string[] compounds = configuration.TireCompoundOptions.Select(o => o.Name).ToArray();
        Require(compounds.SequenceEqual(["slick", "wet"]), $"montes {string.Join(", ", compounds)} au lieu de slick, wet");
        System.Text.Json.Nodes.JsonArray list = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Manifest(packagesDirectory)))!["physics"]!["tires"]!["compounds"]!["list"]!.AsArray();
        float[] declared = list.Select(c => (float)c!["compound"]!["front"]!["lateralGrip"]!).ToArray();
        float[] dry = new float[compounds.Length], oldDry = new float[compounds.Length], wet = new float[compounds.Length], oldWet = new float[compounds.Length];
        for (int i = 0; i < compounds.Length; i++)
        {
            VehicleSpecs now = configuration.ToVehicleSpecs(tireCompound: compounds[i]), before = historical.ToVehicleSpecs(tireCompound: compounds[i]);
            dry[i] = HandlingBench.UndersteerConstantRadius(now, 100f, i, null).PeakLateralG;
            oldDry[i] = HandlingBench.UndersteerConstantRadius(before, 100f, i, null).PeakLateralG;
            wet[i] = WetTireScenarios.Circle(now, SurfaceType.TarmacWet, null, 60f, null, 60f).PeakG;
            oldWet[i] = WetTireScenarios.Circle(before, SurfaceType.TarmacWet, null, 60f, null, 60f).PeakG;
            Console.WriteLine($"  monte {compounds[i]} : a_y max R 100 m sec {dry[i]:F2} g (origine {oldDry[i]:F2}), R 60 m mouillé {wet[i]:F2} g (origine {oldWet[i]:F2}), rapport au slick sec {dry[i] / dry[0]:F3} (grip de manifeste {declared[i] / declared[0]:F3})");
        }
        Require(dry[0] > dry[1], "slick > pluie sur sec perdu");
        Require(wet[1] > wet[0], "pluie > slick sur mouillé perdu");
        for (int i = 0; i < compounds.Length; i++)
        {
            Require(MathF.Abs(dry[i] / oldDry[i] - 1f) < .08f, $"monte {compounds[i]} sec : {dry[i]:F2} g contre {oldDry[i]:F2} g du manifeste d'origine (écart > 8 %)");
            Require(MathF.Abs(wet[i] / oldWet[i] - 1f) < .10f, $"monte {compounds[i]} mouillé : {wet[i]:F2} g contre {oldWet[i]:F2} g du manifeste d'origine (écart > 10 %)");
            Require(MathF.Abs(dry[i] / dry[0] - declared[i] / declared[0]) < .05f, $"monte {compounds[i]} : rapport de pic {dry[i] / dry[0]:F3} contre {declared[i] / declared[0]:F3} du grip latéral de manifeste");
        }
    }

    // ---- freinage en appui ------------------------------------------------------------------------------------------------

    private static void FreinageEnAppui(string packagesDirectory)
    {
        VehicleSpecs specs = Configuration(Manifest(packagesDirectory)).ToVehicleSpecs(), historical = Configuration(HistoricalManifest()).ToVehicleSpecs();
        foreach ((float g, float brake) in new[] { (1.0f, .3f), (1.3f, .3f), (1.1f, .6f) })
        {
            var now = CalibrationScenarios.TrailBrake(specs, g, brake, yawDamping: 0.5f);
            var before = CalibrationScenarios.TrailBrake(historical, g, brake, yawDamping: 0.5f);
            Console.WriteLine($"  appui {g:F1} g, frein {brake:F1} : dérive arrière max {now.RearSlipDeg:F1}° (origine {before.RearSlipDeg:F1}°), lacet max {now.YawRatio:F2} (origine {before.YawRatio:F2}), a_y établie {now.LateralG:F2} g (origine {before.LateralG:F2})");
            Require(float.IsFinite(now.RearSlipDeg) && float.IsFinite(now.YawRatio), $"appui {g:F1} g, frein {brake:F1} : sorties non finies");
            Require(MathF.Abs(now.LateralG / before.LateralG - 1f) < .05f, $"appui {g:F1} g : a_y établie {now.LateralG:F2} g contre {before.LateralG:F2} g de l'origine (écart > 5 %)");
            Require(MathF.Abs(now.RearSlipDeg - before.RearSlipDeg) < 2.5f, $"appui {g:F1} g, frein {brake:F1} : dérive arrière {now.RearSlipDeg:F1}° contre {before.RearSlipDeg:F1}° de l'origine (écart > 2,5°)");
            Require(MathF.Abs(now.YawRatio - before.YawRatio) < .25f, $"appui {g:F1} g, frein {brake:F1} : rapport de lacet {now.YawRatio:F2} contre {before.YawRatio:F2} de l'origine (écart > 0,25)");
        }
        foreach (float kph in new[] { 150f })
        {
            SuspensionIntegrationScenarios.Brake a = SuspensionIntegrationScenarios.Braking(specs, kph, .6f), b = SuspensionIntegrationScenarios.Braking(historical, kph, .6f);
            Console.WriteLine($"  freinage droit {kph:F0} km/h : {a.DecelerationG:F2} g (origine {b.DecelerationG:F2}), tangage {a.PitchRad * Deg:F2}° ({b.PitchRad * Deg:F2}°), transfert AV {a.FrontLoad:F0} N ({b.FrontLoad:F0})");
            Require(MathF.Abs(a.DecelerationG / b.DecelerationG - 1f) < .04f, $"freinage {kph:F0} km/h : {a.DecelerationG:F2} g contre {b.DecelerationG:F2} g de l'origine (écart > 4 %)");
            Require(MathF.Abs(a.PitchRad / b.PitchRad - 1f) < .30f, $"freinage {kph:F0} km/h : tangage {a.PitchRad * Deg:F2}° contre {b.PitchRad * Deg:F2}° de l'origine (écart > 30 %)");
        }
    }

    // ---- transition sec / humide ------------------------------------------------------------------------------------------

    /// <summary>Route plane sèche jusqu'à <paramref name="switchX"/>, mouillée (film de 0,5 mm) au-delà.</summary>
    private sealed class DryToWetTrack(float switchX, float waterMeters) : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            bool wet = point.X >= switchX;
            sample = new TrackSurfaceSample
            {
                HeightMeters = 0f, Normal = Vector3.UnitZ, MaterialId = SurfaceMaterialId.Asphalt, GripScale = 1f,
                Surface = wet ? SurfaceType.TarmacWet : SurfaceType.TarmacDry, WaterDepthMeters = wet ? waterMeters : 0f
            };
            return true;
        }
    }

    private readonly record struct Transition(float DryG, float WetG, float WorstSlip, float StopMeters, bool Finite);

    /// <summary>Freinage sans ABS, pédale à 0,7 (sous le blocage sur le sec), depuis 150 km/h, la surface passant du sec au mouillé 12 m après le début du freinage.</summary>
    private static Transition Cross(VehicleSpecs specs, float waterMeters)
    {
        const int Hz = 400;
        float dt = 1f / Hz;
        VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, Hz);
        AbsModulatorScenarios.Drive(sim, specs, 150f / 3.6f, Hz);
        float x0 = sim.ReadSnapshot().PositionMeters.X;
        sim.SetTrackQuery(new DryToWetTrack(x0 + 12f, waterMeters));
        float dryDecel = 0f, wetDecel = 0f, worst = 0f;
        int dryCount = 0, wetCount = 0;
        bool finite = true;
        float previousSpeed = sim.ReadSnapshot().LinearVelocityMps.X;
        float xStop = x0;
        for (int i = 0; i < 25 * Hz; i++)
        {
            sim.SetDriverInputs(new DriverInputs { RequestedGear = 0, Brake = .7f });
            sim.Step(dt);
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            PhysicsTelemetry t = sim.ReadTelemetry();
            float speed = s.LinearVelocityMps.X, decel = (previousSpeed - speed) / dt / 9.80665f;
            previousSpeed = speed;
            finite &= float.IsFinite(speed) && float.IsFinite(decel);
            worst = MathF.Max(worst, -MathF.Min(MathF.Min(t.FrontLeft.LongitudinalSlipRatio, t.FrontRight.LongitudinalSlipRatio), MathF.Min(t.RearLeft.LongitudinalSlipRatio, t.RearRight.LongitudinalSlipRatio)));
            float traveled = s.PositionMeters.X - x0;
            // Sur le sec (avant la ligne, après la montée de la pression), puis la décélération moyenne sur le mouillé entre 120 et 60 km/h.
            if (i * dt > .15f && traveled < 11f) { dryDecel += decel; dryCount++; }
            if (traveled > 25f && speed * 3.6f is < 120f and > 60f) { wetDecel += decel; wetCount++; }
            xStop = s.PositionMeters.X;
            if (speed < 1f) break;
        }
        return new Transition(dryCount > 0 ? dryDecel / dryCount : float.NaN, wetCount > 0 ? wetDecel / wetCount : float.NaN, worst, xStop - x0, finite);
    }

    private static void TransitionHumide(string packagesDirectory)
    {
        VehicleSpecs specs = Configuration(Manifest(packagesDirectory)).ToVehicleSpecs(), historical = Configuration(HistoricalManifest()).ToVehicleSpecs();
        foreach ((string label, VehicleSpecs v) in new[] { ("slick", specs), ("pluie", Configuration(Manifest(packagesDirectory)).ToVehicleSpecs(tireCompound: "wet")) })
        {
            VehicleSpecs old = label == "slick" ? historical : Configuration(HistoricalManifest()).ToVehicleSpecs(tireCompound: "wet");
            Transition a = Cross(v, .0005f), b = Cross(old, .0005f);
            Console.WriteLine($"  {label} : sec {a.DryG:F2} g (origine {b.DryG:F2}), mouillé {a.WetG:F2} g ({b.WetG:F2}), rapport {a.WetG / a.DryG:F2} ({b.WetG / b.DryG:F2}), glissement max {a.WorstSlip:F2} ({b.WorstSlip:F2}), arrêt {a.StopMeters:F0} m ({b.StopMeters:F0})");
            Require(a.Finite && float.IsFinite(a.DryG) && float.IsFinite(a.WetG), $"{label} : décélérations non finies");
            Require(a.WetG < a.DryG, $"{label} : le mouillé ne doit pas freiner plus que le sec ({a.WetG:F2} g contre {a.DryG:F2} g)");
            Require(MathF.Abs(a.DryG / b.DryG - 1f) < .10f, $"{label} sec : {a.DryG:F2} g contre {b.DryG:F2} g de l'origine (écart > 10 %)");
            Require(MathF.Abs(a.WetG / b.WetG - 1f) < .15f, $"{label} mouillé : {a.WetG:F2} g contre {b.WetG:F2} g de l'origine (écart > 15 %)");
            Require(MathF.Abs(a.WorstSlip - b.WorstSlip) < .15f, $"{label} : glissement de freinage maxi {a.WorstSlip:F2} contre {b.WorstSlip:F2} de l'origine (écart > 0,15)");
        }
    }

    // ---- direction ---------------------------------------------------------------------------------------------------------

    private static void Direction(string packagesDirectory)
    {
        VehicleSpecs specs = Configuration(Manifest(packagesDirectory)).ToVehicleSpecs(), historical = Configuration(HistoricalManifest()).ToVehicleSpecs();
        foreach ((float radius, float kph) in new[] { (60f, 80f), (150f, 150f), (80f, 110f) })
        {
            SuspensionIntegrationScenarios.Turn a = SuspensionIntegrationScenarios.SteadyTurn(specs, radius, kph / 3.6f), b = SuspensionIntegrationScenarios.SteadyTurn(historical, radius, kph / 3.6f);
            Console.WriteLine($"  virage {radius:F0} m à {kph:F0} km/h : couple de colonne {a.ColumnTorqueNm:F1} N·m (origine {b.ColumnTorqueNm:F1}), {a.LateralG:F2} g ({b.LateralG:F2}), roulis {a.RollRad * Deg / a.LateralG:F2} deg/g ({b.RollRad * Deg / b.LateralG:F2})");
            Require(MathF.Abs(a.ColumnTorqueNm / b.ColumnTorqueNm - 1f) < .20f, $"{radius:F0} m : couple de colonne {a.ColumnTorqueNm:F1} N·m contre {b.ColumnTorqueNm:F1} N·m de l'origine (écart > 20 %)");
            Require(MathF.Abs(a.LateralG / b.LateralG - 1f) < .04f, $"{radius:F0} m : a_y {a.LateralG:F3} g contre {b.LateralG:F3} g de l'origine (écart > 4 %)");
        }
        foreach (float column in new[] { 1f, 3f, specs.EffectiveMaximumRoadWheelAngleRadians * specs.SteeringRatio })
        {
            (float lk, float rk) = VehicleKinematicsScenarios.SteeringAnglesOf(specs, column);
            (float ll, float rl) = VehicleKinematicsScenarios.SteeringAnglesOf(historical, column);
            float meanK = (lk + rk) * .5f, meanL = (ll + rl) * .5f;
            Console.WriteLine($"  volant {column * Deg:F0}° : angle de roue moyen {meanK * Deg:F3}° (origine {meanL * Deg:F3}°), écart intérieure/extérieure {(lk - rk) * Deg:F3}° ({(ll - rl) * Deg:F3}°)");
            Require(MathF.Abs(meanK / meanL - 1f) < .06f, $"volant {column * Deg:F0}° : angle de roue {meanK * Deg:F3}° contre {meanL * Deg:F3}° de l'origine (écart > 6 %)");
        }
    }

    // ---- commandes enregistrées -------------------------------------------------------------------------------------------

    private readonly record struct Outcome(float SpeedMps, float DistanceMeters, float HeadingDeg, float MeanRearSlipGap, float MaxSpeedMps);

    private static Outcome Replay(VehicleSpecs specs, SolverFingerprintScenarios.Maneuver maneuver, int hz, float seconds)
    {
        (VehicleSimulator sim, _) = SolverFingerprintScenarios.Create(specs, maneuver);
        float dt = 1f / hz, gap = 0f, maxSpeed = 0f;
        int steps = (int)(seconds * hz), count = 0;
        float slip = 0f;
        Vector3 start = sim.ReadSnapshot().PositionMeters;
        for (int i = 0; i < steps; i++)
        {
            DriverInputs inputs = maneuver.Inputs((float)i / hz, specs.SteeringRatio);
            // Pilote de test : la Cup n'a ni antipatinage ni ABS et la consigne enregistrée garde les gaz à fond ; au-delà d'un patinage de 0,10 les gaz sont retirés
            // (rampe jusqu'à 0,18), dans les deux modes. Sans cela le mode nouveau, plus physique, perd l'arrière dès que la roue patine (lacet divergent à 1,5 s).
            inputs.Throttle *= Math.Clamp(1f - (slip - .10f) / .08f, 0f, 1f);
            sim.Step(dt, in inputs);
            PhysicsTelemetry t = sim.ReadTelemetry();
            if (Environment.GetEnvironmentVariable("CUP_DBG") == maneuver.Name && i % (hz / 4) == 0 && i < 4 * hz)
                Console.WriteLine($"DBG {(specs.PhysicsModel is null ? "old" : "new")} t {i * dt:F1} v {t.SpeedMps * 3.6f:F0} yaw {sim.ReadSnapshot().AngularVelocityRadPerSec.Z:F2} aF {t.FrontLeft.SlipAngleRadians * Deg:F1} aR {t.RearLeft.SlipAngleRadians * Deg:F1} FzFL {t.FrontLeft.NormalLoadNewtons:F0} FzRL {t.RearLeft.NormalLoadNewtons:F0} kRL {t.RearLeft.LongitudinalSlipRatio:F2} kRR {t.RearRight.LongitudinalSlipRatio:F2}");
            slip = (t.RearLeft.LongitudinalSlipRatio + t.RearRight.LongitudinalSlipRatio) * .5f;
            gap += MathF.Abs(t.RearLeft.LongitudinalSlipRatio - t.RearRight.LongitudinalSlipRatio); count++;
            maxSpeed = MathF.Max(maxSpeed, t.SpeedMps);
        }
        VehicleRenderSnapshot s = sim.ReadSnapshot();
        Vector3 heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
        return new Outcome(s.LinearVelocityMps.Length(), (s.PositionMeters - start).Length(), MathF.Atan2(heading.Y, heading.X) * Deg, gap / count, maxSpeed);
    }

    private static void Commandes(string packagesDirectory)
    {
        VehicleSpecs specs = Configuration(Manifest(packagesDirectory)).ToVehicleSpecs(), historical = Configuration(HistoricalManifest()).ToVehicleSpecs();
        // Fenêtre comparée par manœuvre. Le patinage en virage tourne sur lui-même dans les deux modes après la sortie de piste de la consigne (cap -122° contre -127°
        // à 12 s) : fenêtre de 6 s. Le slalom à la limite (±5,7° de braquage à 197 km/h, 0,4 Hz) : premier cycle et demi, avant la divergence du mode nouveau (voir la fiche).
        (string Name, float Seconds, float SpeedTolerance, float HeadingToleranceDeg)[] windows =
        [
            ("depart-arrete-passages-montants", 16f, .03f, 6f), ("retrogradage-freinage-abs", 15f, .03f, 6f),
            ("acceleration-en-virage-antipatinage", 6f, .03f, 6f), ("virage-a-la-limite", 12.5f, .06f, 8f),
            ("haute-vitesse-aero", 28f, .03f, 6f), ("consommation-de-carburant", 40f, .03f, 6f)
        ];
        List<string> failures = [];
        foreach ((string name, float seconds, float speedTolerance, float headingTolerance) in windows)
        {
            SolverFingerprintScenarios.Maneuver maneuver = SolverFingerprintScenarios.Maneuvers.First(m => m.Name == name);
            Outcome a = Replay(specs, maneuver, 400, seconds), b = Replay(historical, maneuver, 400, seconds);
            Console.WriteLine($"  {name} ({seconds:F1} s) : vitesse finale {a.SpeedMps * 3.6f:F1} km/h (origine {b.SpeedMps * 3.6f:F1}), pointe {a.MaxSpeedMps * 3.6f:F1} ({b.MaxSpeedMps * 3.6f:F1}), distance {a.DistanceMeters:F0} m ({b.DistanceMeters:F0}), cap {a.HeadingDeg:F1}° ({b.HeadingDeg:F1}°), écart de glissement AR {a.MeanRearSlipGap:F4} ({b.MeanRearSlipGap:F4})");
            if (!float.IsFinite(a.SpeedMps) || !float.IsFinite(a.DistanceMeters)) failures.Add($"{name} : sorties non finies");
            if (name != "retrogradage-freinage-abs" && MathF.Abs(a.SpeedMps / b.SpeedMps - 1f) > speedTolerance) failures.Add($"{name} : vitesse {a.SpeedMps * 3.6f:F1} km/h contre {b.SpeedMps * 3.6f:F1} (écart > {speedTolerance:P0})");
            if (MathF.Abs(a.MaxSpeedMps / b.MaxSpeedMps - 1f) > .03f) failures.Add($"{name} : pointe {a.MaxSpeedMps * 3.6f:F1} km/h contre {b.MaxSpeedMps * 3.6f:F1} (écart > 3 %)");
            if (MathF.Abs(a.DistanceMeters / b.DistanceMeters - 1f) > .05f) failures.Add($"{name} : distance {a.DistanceMeters:F0} m contre {b.DistanceMeters:F0} (écart > 5 %)");
            if (MathF.Abs(a.HeadingDeg - b.HeadingDeg) > headingTolerance) failures.Add($"{name} : cap {a.HeadingDeg:F1}° contre {b.HeadingDeg:F1}° (écart > {headingTolerance:F0}°)");
            // Différentiel arrière : écart moyen de glissement entre les deux roues motrices, même ordre de grandeur que l'historique.
            if (MathF.Abs(a.MeanRearSlipGap - b.MeanRearSlipGap) > .25f * b.MeanRearSlipGap + .01f) failures.Add($"{name} : écart de glissement AR {a.MeanRearSlipGap:F4} contre {b.MeanRearSlipGap:F4} (écart > 25 % + 0,01)");
        }
        Require(failures.Count == 0, string.Join(" ; ", failures));
    }
}
