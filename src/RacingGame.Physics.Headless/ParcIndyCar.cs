using System.Numerics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Suspension;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Mesures du prompt 05 du plan 109 : l'IndyCar en mode nouveau (trains pushrod à basculeur, assiette sous charge aéro, talonnage,
/// pompage, trois montes). Le manifeste d'origine, sans bloc, est la copie <c>variants/indycar_2026_road.historique.json</c> (A/B et
/// retour arrière) ; les références de ces contrôles viennent du manifeste ou de lois analytiques, jamais d'une mesure de la voiture.
/// </summary>
internal static class ParcIndyCar
{
    internal const string Id = "indycar_2026_road";
    private const float Deg = 57.29578f;

    internal static void Register(Action<string, Action> run, Action<string, Action> runTuned, string packagesDirectory)
    {
        run("parc : IndyCar embrayage : recolle pédale relâchée après un patinage à pleine charge", () => Embrayage(packagesDirectory));
        run("parc : IndyCar trains : rapports de levier, centre de roulis, carrossage et pincement du pushrod à basculeur", () => Trains(packagesDirectory));
        run("parc : IndyCar assiette : hauteurs sous charge aéro dans la carte, sans talonnage, comparées à l'historique", () => Assiette(packagesDirectory));
        run("parc : IndyCar pompage : fréquence et amortissement de la caisse par la raideur à la roue", () => Pompage(packagesDirectory));
        runTuned("parc : IndyCar cibles : pointe, a_y, freinage 200-0 et sous-virage contre targets/indycar_2026_road.json", () => Cibles(packagesDirectory));
        runTuned("parc : IndyCar montes : primaire, alterné et pluie suivent leur grip de manifeste (mode nouveau)", () => Montes(packagesDirectory));
    }

    private static string Manifest(string packagesDirectory) => Path.Combine(packagesDirectory, Id, "vehicle.json");

    private static string HistoricalManifest() => Path.Combine(Path.GetDirectoryName(SolverFingerprintScenarios.ReferenceFile())!, "..", "variants", Id + ".historique.json");

    private static VehicleConfiguration Configuration(string path) => VehicleConfigLoader.LoadPackage(path).Physics;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("parc : IndyCar : " + message);
    }

    // ---- embrayage -------------------------------------------------------------------------------------------------------

    /// <summary>Patinage forcé à pleine charge, pédale à mi-course, puis pédale relâchée : l'embrayage doit recoller.</summary>
    private static void Embrayage(string packagesDirectory)
    {
        VehicleSimulator sim = Create(Configuration(Manifest(packagesDirectory)).ToVehicleSpecs());
        float dt = 1f / 1000f;
        DriverInputs idle = new() { RequestedGear = 1, ManualClutch = true, ManualGate = true, Clutch = 1f };
        for (int i = 0; i < 1500; i++) sim.Step(dt, idle);
        for (int i = 0; i < 2000; i++) sim.Step(dt, idle with { Throttle = 1f });
        DriverInputs slipping = idle with { Throttle = 1f, Clutch = .35f };
        for (int i = 0; i < 3000; i++) sim.Step(dt, slipping);
        DriverInputs released = slipping with { Clutch = 0f };
        for (int gear = 2; gear <= 6; gear++)
            for (int i = 0; i < 700; i++) sim.Step(dt, released with { RequestedGear = gear });
        VehicleFrame frame = default;
        for (int i = 0; i < 2000; i++) frame = sim.Step(dt, released with { RequestedGear = 6 });
        DrivetrainTelemetry drivetrain = sim.ReadTelemetry().Drivetrain;
        string etat = $"rapport {frame.State.Gear}, {frame.State.LinearVelocityMps.Length() * 3.6f:F0} km/h, {frame.State.EngineRpm:F0} tr/min, " +
            $"{drivetrain.ClutchState}, glissement {drivetrain.ClutchSlipRpm:F0} tr/min, {drivetrain.ClutchTemperatureC:F0} °C";
        Console.WriteLine("  " + etat);
        Require(frame.State.Gear == 6, "le 6e rapport doit être engagé : " + etat);
        Require(drivetrain.ClutchState == ClutchState.Locked, "embrayage relâché à pleine charge : " + etat);
    }

    // ---- trains ----------------------------------------------------------------------------------------------------------

    private static void Trains(string packagesDirectory)
    {
        VehicleSpecs specs = Configuration(Manifest(packagesDirectory)).ToVehicleSpecs();
        VehicleSpecs historical = Configuration(HistoricalManifest()).ToVehicleSpecs();
        Require(specs.PhysicsModel is { SuspensionProducer: PhysicsModelSuspensionProducer.Tables }, "le manifeste livré doit porter le bloc physicsModel (producteur tables)");
        Require(historical.PhysicsModel is null, "la copie historique ne doit pas porter de bloc");
        foreach (bool front in new[] { true, false })
        {
            string name = front ? "AV" : "AR";
            AxleKinematics axle = AxleKinematics.Create(in specs, front)!;
            axle.SampleWheel(false, axle.ReferenceCompressionMeters, out KinematicPose rest, out _);
            AxleSuspensionSpecs coil = specs.GetSuspension(front), old = historical.GetSuspension(front);
            // La raideur à la roue du mode nouveau est celle du manifeste d'origine : k_combiné x rapport².
            float wheelRate = coil.SpringRateNPerMeter * rest.SpringRatio * rest.SpringRatio;
            float damping = coil.DampingNsPerMeter * rest.SpringRatio * rest.SpringRatio;
            float bar = coil.AntiRollRateNPerMeter * rest.AntiRollRatio * rest.AntiRollRatio;
            Console.WriteLine($"  {name} : levier {rest.SpringRatio:F3}, barre {rest.AntiRollRatio:F3} ; à la roue {wheelRate / 1000:F1} kN/m (origine {old.SpringRateNPerMeter / 1000:F1}), " +
                $"{damping:F0} N·s/m ({old.DampingNsPerMeter:F0}), barre {bar / 1000:F1} kN/m ({old.AntiRollRateNPerMeter / 1000:F1})");
            Require(MathF.Abs(wheelRate / old.SpringRateNPerMeter - 1f) < .03f, $"{name} : raideur à la roue {wheelRate:F0} N/m au lieu de {old.SpringRateNPerMeter:F0} N/m du manifeste d'origine (conversion par le rapport de levier)");
            Require(MathF.Abs(damping / old.DampingNsPerMeter - 1f) < .03f, $"{name} : amortissement à la roue {damping:F0} N·s/m au lieu de {old.DampingNsPerMeter:F0}");
            Require(MathF.Abs(bar / old.AntiRollRateNPerMeter - 1f) < .03f, $"{name} : barre à la roue {bar:F0} N/m au lieu de {old.AntiRollRateNPerMeter:F0}");
            Require(rest.SpringRatio is > .4f and < .8f, $"{name} : rapport de levier {rest.SpringRatio:F3} hors de la plage pushrod à basculeur [0,4 ; 0,8]");
            float toeGain = 0f, camberGain = 0f, previousToe = 0f, previousCamber = 0f, rollMin = float.MaxValue, rollMax = float.MinValue;
            foreach (float z in new[] { -.03f, 0f, .03f })
            {
                axle.SampleWheel(false, axle.ReferenceCompressionMeters + z, out KinematicPose p, out _);
                Console.WriteLine($"    z {z * 1000:+0;-0;0} mm : levier {p.SpringRatio:F3}, carrossage {p.CamberRadians * Deg:F2}°, pincement {p.ToeInRadians * Deg:F3}°, chasse {p.CasterRadians * Deg:F2}°, pivot {p.KingpinInclinationRadians * Deg:F2}°, fuite {p.ScrubRadiusMeters * 1000:F0} mm");
                if (z > -.03f) { toeGain = MathF.Max(toeGain, MathF.Abs(p.ToeInRadians - previousToe)); camberGain = p.CamberRadians - previousCamber; }
                previousToe = p.ToeInRadians; previousCamber = p.CamberRadians;
                if (p.TryRollCenterHeight(out float height)) { rollMin = MathF.Min(rollMin, height); rollMax = MathF.Max(rollMax, height); }
                Require(p.SpringRatio > .3f, $"{name} : le combiné ne se raccourcit plus en compression à {z * 1000:F0} mm");
            }
            Require(toeGain * Deg < .3f, $"{name} : variation de pincement {toeGain * Deg:F2}° par 30 mm de course (> 0,3°)");
            Require(camberGain < 0f, $"{name} : le carrossage doit se fermer en compression (gain {camberGain * Deg:F2}°)");
            Require(rollMin > .02f && rollMax < .15f, $"{name} : centre de roulis [{rollMin * 1000:F0} ; {rollMax * 1000:F0}] mm hors de [20 ; 150] mm");
        }
        // Pivot du manifeste d'origine (0,15 rad) ; chasse 0,216 rad, pour le poids du volant sans assistance (SPECIFICATIONS.md).
        AxleKinematics.Create(in specs, true)!.SampleWheel(false, AxleKinematics.Create(in specs, true)!.ReferenceCompressionMeters, out KinematicPose steer, out _);
        Require(MathF.Abs(steer.CasterRadians - .216f) < .01f && MathF.Abs(steer.KingpinInclinationRadians - .15f) < .01f,
            $"axe de direction avant : chasse {steer.CasterRadians:F3} rad, pivot {steer.KingpinInclinationRadians:F3} rad au lieu de 0,216 et 0,15");
        Require(MathF.Abs(steer.CamberRadians + .035f) < .002f, $"carrossage statique avant {steer.CamberRadians:F4} rad au lieu de -0,035 du manifeste d'origine");
    }

    // ---- assiette, talonnage ----------------------------------------------------------------------------------------------

    internal readonly record struct Ride(float FrontMeters, float RearMeters, float MinCornerMeters, float MaxCompressionMeters);

    private static VehicleSimulator Create(VehicleSpecs specs) =>
        SolverFingerprintScenarios.Create(specs, SolverFingerprintScenarios.Maneuvers[0]).Solver;

    private static Ride Read(VehicleSimulator sim)
    {
        PhysicsTelemetry t = sim.ReadTelemetry();
        AeroTelemetry aero = t.Aero!.Value;
        float min = MathF.Min(MathF.Min(aero.CornerRideHeightsMeters.X, aero.CornerRideHeightsMeters.Y), MathF.Min(aero.CornerRideHeightsMeters.Z, aero.CornerRideHeightsMeters.W));
        float compression = MathF.Max(MathF.Max(t.FrontLeft.SuspensionCompressionMeters, t.FrontRight.SuspensionCompressionMeters),
            MathF.Max(t.RearLeft.SuspensionCompressionMeters, t.RearRight.SuspensionCompressionMeters));
        return new Ride(aero.FrontRideHeightMeters, aero.RearRideHeightMeters, min, compression);
    }

    /// <summary>Accélération pleine charge jusqu'aux vitesses de relevé, puis freinage à fond : hauteurs d'assiette, plancher et compression maximale.</summary>
    internal static (Ride AtRest, Dictionary<int, Ride> Speeds, Ride Braking) Run(VehicleSpecs specs)
    {
        VehicleSimulator sim = Create(specs);
        float dt = 1f / 1000f;
        for (int i = 0; i < 1500; i++) sim.Step(dt, new DriverInputs());
        Ride rest = Read(sim);
        Dictionary<int, Ride> speeds = [];
        int[] marks = [100, 150, 200, 250, 280];
        float minFloor = float.MaxValue, maxCompression = 0f;
        Ride atSpeed = rest;
        for (int i = 0; i < 60000; i++)
        {
            float t = i * dt;
            VehicleFrame frame = sim.Step(dt, new DriverInputs { RequestedGear = Math.Min(6, 1 + (int)(t / 3f)), Throttle = 1f });
            PhysicsTelemetry telemetry = sim.ReadTelemetry();
            atSpeed = Read(sim);
            minFloor = MathF.Min(minFloor, atSpeed.MinCornerMeters); maxCompression = MathF.Max(maxCompression, atSpeed.MaxCompressionMeters);
            foreach (int mark in marks)
                if (!speeds.ContainsKey(mark) && telemetry.SpeedMps * 3.6f >= mark) speeds[mark] = atSpeed;
            if (telemetry.SpeedMps * 3.6f >= 282f) break;
        }
        float brakeFloor = float.MaxValue, brakeCompression = 0f, front = 0, rear = 0;
        for (int i = 0; i < 8000; i++)
        {
            sim.Step(dt, new DriverInputs { RequestedGear = 5, Brake = 1f });
            Ride r = Read(sim);
            brakeFloor = MathF.Min(brakeFloor, r.MinCornerMeters); brakeCompression = MathF.Max(brakeCompression, r.MaxCompressionMeters);
            front = MathF.Min(front == 0 ? float.MaxValue : front, r.FrontMeters); rear = MathF.Max(rear, r.RearMeters);
            if (sim.ReadTelemetry().SpeedMps < 20f) break;
        }
        return (rest, speeds, new Ride(front, rear, MathF.Min(minFloor, brakeFloor), MathF.Max(maxCompression, brakeCompression)));
    }

    private static void Assiette(string packagesDirectory)
    {
        VehicleConfiguration configuration = Configuration(Manifest(packagesDirectory));
        VehicleSpecs specs = configuration.ToVehicleSpecs(), historical = Configuration(HistoricalManifest()).ToVehicleSpecs();
        AeroMapSpec map = specs.Aerodynamics!.AeroMap!;
        float frontMin = map.FrontHeightsMeters[0], frontMax = map.FrontHeightsMeters[^1], rearMin = map.RearHeightsMeters[0], rearMax = map.RearHeightsMeters[^1];
        (Ride rest, Dictionary<int, Ride> speeds, Ride braking) = Run(specs);
        (Ride oldRest, Dictionary<int, Ride> oldSpeeds, Ride oldBraking) = Run(historical);
        foreach ((string label, VehicleSpecs v) in new[] { ("nouveau", specs), ("origine", historical) })
        {
            VehicleSimulator probe = Create(v);
            for (int i = 0; i < 3000; i++) probe.Step(.001f, new DriverInputs());
            PhysicsTelemetry pt = probe.ReadTelemetry();
            Console.WriteLine($"  {label} au repos : compression AV {pt.FrontLeft.SuspensionCompressionMeters * 1000:F1} AR {pt.RearLeft.SuspensionCompressionMeters * 1000:F1} mm, pneu AV {pt.FrontLeft.TireDeflectionMeters * 1000:F1} AR {pt.RearLeft.TireDeflectionMeters * 1000:F1} mm, charge AV {pt.FrontLeft.NormalLoadNewtons:F0} AR {pt.RearLeft.NormalLoadNewtons:F0} N, z {probe.ReadSnapshot().PositionMeters.Z * 1000:F1} mm");
        }
        Console.WriteLine($"  repos : AV/AR {rest.FrontMeters * 1000:F1}/{rest.RearMeters * 1000:F1} mm (origine {oldRest.FrontMeters * 1000:F1}/{oldRest.RearMeters * 1000:F1})");
        foreach ((int speed, Ride ride) in speeds.OrderBy(p => p.Key))
            Console.WriteLine($"  {speed} km/h : AV/AR {ride.FrontMeters * 1000:F1}/{ride.RearMeters * 1000:F1} mm, plancher {ride.MinCornerMeters * 1000:F1} mm (origine {oldSpeeds[speed].FrontMeters * 1000:F1}/{oldSpeeds[speed].RearMeters * 1000:F1})");
        Console.WriteLine($"  freinage : AV mini {braking.FrontMeters * 1000:F1} mm, AR maxi {braking.RearMeters * 1000:F1} mm, plancher {braking.MinCornerMeters * 1000:F1} mm, compression maxi {braking.MaxCompressionMeters * 1000:F1} mm (origine plancher {oldBraking.MinCornerMeters * 1000:F1}, compression {oldBraking.MaxCompressionMeters * 1000:F1})");
        float travel = specs.GetSuspension(true).TravelMeters;
        foreach ((string name, Ride ride) in speeds.Select(p => ($"{p.Key} km/h", p.Value)).Append(("repos", rest)))
        {
            Require(ride.FrontMeters >= frontMin && ride.FrontMeters <= frontMax, $"{name} : hauteur avant {ride.FrontMeters * 1000:F1} mm hors de la carte aéro [{frontMin * 1000:F0} ; {frontMax * 1000:F0}] mm");
            Require(ride.RearMeters >= rearMin && ride.RearMeters <= rearMax, $"{name} : hauteur arrière {ride.RearMeters * 1000:F1} mm hors de la carte aéro [{rearMin * 1000:F0} ; {rearMax * 1000:F0}] mm");
        }
        // Au freinage à fond depuis 280 km/h, le plancher touche déjà le sol dans le manifeste d'origine (plongée sous l'appui) ; le mode nouveau ne doit pas aggraver de plus de 5 mm.
        Require(braking.MinCornerMeters > oldBraking.MinCornerMeters - .005f, $"talonnage : plancher à {braking.MinCornerMeters * 1000:F1} mm au freinage contre {oldBraking.MinCornerMeters * 1000:F1} mm au manifeste d'origine");
        Require(braking.MaxCompressionMeters <= travel, $"butée : compression {braking.MaxCompressionMeters * 1000:F1} mm au-delà de la course {travel * 1000:F0} mm");
        // L'assiette du mode nouveau reste au plus à 6 mm de celle du manifeste d'origine au repos et à 250 km/h : même poids par roue, mêmes raideurs à la roue.
        Require(MathF.Abs(rest.FrontMeters - oldRest.FrontMeters) < .006f && MathF.Abs(rest.RearMeters - oldRest.RearMeters) < .006f,
            $"assiette au repos : AV/AR {rest.FrontMeters * 1000:F1}/{rest.RearMeters * 1000:F1} mm contre {oldRest.FrontMeters * 1000:F1}/{oldRest.RearMeters * 1000:F1} mm");
        Require(speeds.ContainsKey(250) && MathF.Abs(speeds[250].FrontMeters - oldSpeeds[250].FrontMeters) < .008f && MathF.Abs(speeds[250].RearMeters - oldSpeeds[250].RearMeters) < .008f,
            $"assiette à 250 km/h : AV/AR {speeds[250].FrontMeters * 1000:F1}/{speeds[250].RearMeters * 1000:F1} mm contre {oldSpeeds[250].FrontMeters * 1000:F1}/{oldSpeeds[250].RearMeters * 1000:F1} mm");
    }

    // ---- pompage ----------------------------------------------------------------------------------------------------------

    private static void Pompage(string packagesDirectory)
    {
        VehicleSpecs specs = Configuration(Manifest(packagesDirectory)).ToVehicleSpecs(), historical = Configuration(HistoricalManifest()).ToVehicleSpecs();
        (float f, float zeta) = HeaveResponse(specs);
        (float fOld, float zetaOld) = HeaveResponse(historical);
        Console.WriteLine($"  pompage : {f:F2} Hz, ζ {zeta:F2} (origine {fOld:F2} Hz, ζ {zetaOld:F2})");
        // Référence analytique du manifeste d'origine : deux essieux de raideurs à la roue k, masse suspendue par roue, pneu en série.
        float m = specs.MassKg;
        float kf = 2f * historical.GetSuspension(true).SpringRateNPerMeter, kr = 2f * historical.GetSuspension(false).SpringRateNPerMeter;
        float tf = 2f * historical.GetUnsprungWheel(true)!.Value.TireRateNPerMeter, tr = 2f * historical.GetUnsprungWheel(false)!.Value.TireRateNPerMeter;
        float series = 1f / (1f / kf + 1f / tf) + 1f / (1f / kr + 1f / tr);
        float analytic = MathF.Sqrt(series / m) / (2f * MathF.PI);
        Console.WriteLine($"  pompage analytique (raideurs à la roue, pneus en série) : {analytic:F2} Hz");
        Require(MathF.Abs(f / analytic - 1f) < .15f, $"fréquence de pompage {f:F2} Hz au lieu de {analytic:F2} Hz de la loi à la roue");
        Require(MathF.Abs(f / fOld - 1f) < .10f, $"fréquence de pompage {f:F2} Hz contre {fOld:F2} Hz du manifeste d'origine");
        Require(zeta > 0.15f && zeta < 1.0f, $"amortissement de pompage ζ = {zeta:F2} hors de [0,15 ; 1]");
    }

    /// <summary>Lâcher de 20 mm : fréquence amortie et rapport d'amortissement du mouvement vertical de la caisse (décrément des crêtes de la hauteur moyenne).</summary>
    internal static (float Hz, float Zeta) HeaveResponse(VehicleSpecs specs)
    {
        VehicleSimulator sim = SolverFingerprintScenarios.Create(specs, SolverFingerprintScenarios.Maneuvers[0]).Solver;
        float dt = 1f / 1000f;
        for (int i = 0; i < 2000; i++) sim.Step(dt, new DriverInputs());
        VehicleRenderSnapshot s0 = sim.ReadSnapshot();
        Vector3 position = s0.PositionMeters;
        sim.Reset(new VehicleSpawn(position + new Vector3(0, 0, .02f), Quaternion.Identity));
        List<float> series = [];
        for (int i = 0; i < 2500; i++)
        {
            sim.Step(dt, new DriverInputs());
            series.Add(sim.ReadSnapshot().PositionMeters.Z);
        }
        float rest = series.Skip(2000).Average();
        List<(int I, float V)> peaks = [];
        for (int i = 2; i < series.Count - 2; i++)
            if (series[i] > series[i - 1] && series[i] >= series[i + 1] && series[i] > rest) peaks.Add((i, series[i] - rest));
        if (peaks.Count < 2) return (float.NaN, float.NaN);
        float period = (peaks[1].I - peaks[0].I) * dt;
        float delta = MathF.Log(peaks[0].V / peaks[1].V);
        float zeta = delta / MathF.Sqrt(4f * MathF.PI * MathF.PI + delta * delta);
        return (1f / period / 1f, zeta);
    }

    // ---- montes -----------------------------------------------------------------------------------------------------------

    private static void Montes(string packagesDirectory)
    {
        VehicleConfiguration configuration = Configuration(Manifest(packagesDirectory)), historical = Configuration(HistoricalManifest());
        string[] compounds = configuration.TireCompoundOptions.Select(o => o.Name).ToArray();
        Require(compounds.SequenceEqual(["slick", "alternate", "wet"]), $"montes {string.Join(", ", compounds)} au lieu de slick, alternate, wet");
        System.Text.Json.Nodes.JsonArray list = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Manifest(packagesDirectory)))!["physics"]!["tires"]!["compounds"]!["list"]!.AsArray();
        float[] declared = list.Select(c => ((float)c!["compound"]!["front"]!["lateralGrip"]! + (float)c["compound"]!["rear"]!["lateralGrip"]!) * .5f).ToArray();
        float[] peaks = new float[compounds.Length], old = new float[compounds.Length];
        for (int i = 0; i < compounds.Length; i++)
        {
            peaks[i] = HandlingBench.UndersteerConstantRadius(configuration.ToVehicleSpecs(tireCompound: compounds[i]), 100f, i, null).PeakLateralG;
            old[i] = HandlingBench.UndersteerConstantRadius(historical.ToVehicleSpecs(tireCompound: compounds[i]), 100f, i, null).PeakLateralG;
            Console.WriteLine($"  monte {compounds[i]} : a_y max R 100 m {peaks[i]:F2} g (origine {old[i]:F2} g), rapport au primaire {peaks[i] / peaks[0]:F3} (grip de manifeste {declared[i] / declared[0]:F3})");
        }
        // Le mode nouveau garde l'ordre des montes et reste à 6 % de l'historique pour chacune ; le rapport au primaire suit le grip de manifeste à 5 points.
        Require(peaks[1] > peaks[0] && peaks[0] > peaks[2], "ordre alterné > primaire > pluie sur sec perdu");
        for (int i = 0; i < compounds.Length; i++)
        {
            Require(MathF.Abs(peaks[i] / old[i] - 1f) < .06f, $"monte {compounds[i]} : {peaks[i]:F2} g contre {old[i]:F2} g du manifeste d'origine (écart > 6 %)");
            Require(MathF.Abs(peaks[i] / peaks[0] - declared[i] / declared[0]) < .05f, $"monte {compounds[i]} : rapport de pic {peaks[i] / peaks[0]:F3} contre {declared[i] / declared[0]:F3} du grip latéral de manifeste");
        }
    }

    // ---- cibles -----------------------------------------------------------------------------------------------------------

    private static void Cibles(string packagesDirectory)
    {
        VehicleSpecs specs = Configuration(Manifest(packagesDirectory)).ToVehicleSpecs();
        Dictionary<string, float> measured = [];
        VehicleSimulator sim = Create(specs);
        float top = 0f;
        for (int i = 0; i < 100000 && sim.ReadTelemetry().SpeedMps * 3.6f < 330f; i++)
        {
            sim.Step(.001f, new DriverInputs { RequestedGear = Math.Min(6, 1 + i / 3000), Throttle = 1f });
            if (i % 100 == 0) top = MathF.Max(top, sim.ReadTelemetry().SpeedMps * 3.6f);
            if (i > 60000 && sim.ReadTelemetry().SpeedMps * 3.6f < top - 1f) break;
        }
        measured["P2"] = top;
        UndersteerResult low = HandlingBench.UndersteerConstantRadius(specs, 40f, 0, null);
        measured["D1"] = low.PeakLateralG; measured["D6"] = low.GradientDegPerG;
        UndersteerResult fast = HandlingBench.UndersteerConstantSpeed(specs, 150f / 3.6f, 0, null);
        measured["D2"] = fast.PeakLateralG; measured["D7"] = fast.GradientDegPerG;
        measured["D5"] = CalibrationScenarios.BrakingBetween(specs, 200f / 3.6f, .5f).Meters;
        VehicleSpecs origin = Configuration(HistoricalManifest()).ToVehicleSpecs();
        Console.WriteLine($"  origine : D1 {HandlingBench.UndersteerConstantRadius(origin, 40f, 0, null).PeakLateralG:F3} g, D2 {HandlingBench.UndersteerConstantSpeed(origin, 150f / 3.6f, 0, null).PeakLateralG:F3} g, D5 {CalibrationScenarios.BrakingBetween(origin, 200f / 3.6f, .5f).Meters:F1} m");
        List<string> outside = [];
        foreach (CalibrationTargets.Band band in CalibrationTargets.Load(CalibrationTargets.TargetsPath(Id + ".json")))
        {
            if (!measured.TryGetValue(band.Id, out float value)) { outside.Add($"{band.Id} : non mesurée"); continue; }
            string state = !float.IsFinite(value) ? "NON FINI" : band.Contains(value) ? "OK" : band.Blocking ? "HORS" : "HORS(est)";
            Console.WriteLine($"  {band.Id} {band.Label} : {value:G4} {band.Unit} [{band.Min:G3} ; {band.Max:G3}] {state}");
            if (state is "HORS" or "NON FINI") outside.Add($"{band.Id} {value:G3} hors [{band.Min:G3} ; {band.Max:G3}] {band.Unit}");
        }
        Require(outside.Count == 0, string.Join(" ; ", outside));
    }
}
