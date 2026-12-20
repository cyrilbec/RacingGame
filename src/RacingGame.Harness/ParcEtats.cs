using RacingGame.Race.Server;
using RacingGame.Physics;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Tires;
using RacingGame.Session;
using RacingGame.Physics.Components;

namespace RacingGame.Harness;

/// <summary>
/// Mesures du prompt 04 du plan 109 : états du pneu (P1 à P4, PS1 de C5). Le solveur de couches <see cref="TireThermalLayers"/>, l'accumulateur
/// <see cref="TireAccumulator"/> et la pression du gaz sont ceux de la production ; le solveur complet (bloc <c>physicsModel</c>) intègre à 250 Hz
/// sur le temps accumulé. Les références restent celles de <see cref="ParcAnalytique"/> : aucune valeur ne se règle sur la mesure.
/// </summary>
public static class ParcEtats
{
    private static readonly double[] StepsSeconds = [.001, .004, .005, .006];

    /// <summary>Un nœud : surface seule, sans échange avec la masse ni l'air autre que G = 100 W/°C.</summary>
    private static TireThermalLayers.Parameters OneNode() => new(2000, 0, 1, 0, 1, 0, 0, 1, 0);

    public static void P1()
    {
        PhysiqueAnalytique.Ecarts e = new("P1 (mesure)");
        foreach (double dt in StepsSeconds)
        {
            float[] cells = [20f], bands = [20f];
            float carcass = 20f, gas = 20f, rim = 20f;
            double[] power = [1500], toAir = [100], toRoad = [0], band = [0];
            int steps = (int)Math.Round(20 / dt);
            for (int i = 0; i < steps; i++)
                TireThermalLayers.Step(cells, bands, ref carcass, ref gas, ref rim, OneNode(), power, toAir, toRoad, band, 20, 20, dt);
            e.Near($"dt {dt * 1e3:F0} ms : ΔT(20 s) (°C)", cells[0] - 20, 9.482, 1e-3);
        }
        // Cadence alternée 4 et 6 ms (adversaire à 550 Hz) : même résultat qu'à pas constant.
        float[] mixed = [20f], mixedBands = [20f];
        float mixedCarcass = 20f, mixedGas = 20f, mixedRim = 20f, elapsed = 0f;
        for (int i = 0; elapsed < 20f - 1e-6f; i++)
        {
            double dt = i % 2 == 0 ? .004 : .006;
            TireThermalLayers.Step(mixed, mixedBands, ref mixedCarcass, ref mixedGas, ref mixedRim, OneNode(), [1500], [100], [0], [0], 20, 20, dt);
            elapsed += (float)dt;
        }
        e.Near("4 et 6 ms alternés : ΔT (°C)", mixed[0] - 20, 9.482, 1e-3);
        e.Verify();
    }

    /// <summary>Surface 2 000 J/°C à 100 °C, masse 6 000 et carcasse 8 000 à 20 °C, G_sm = 200, G_mc = 100, sans air.</summary>
    public static void P2()
    {
        PhysiqueAnalytique.Ecarts e = new("P2 (mesure)");
        TireThermalLayers.Parameters p = new(2000, 200, 6000, 100, 8000, 0, 0, 1, 0);
        // Températures stockées en flottants : la conservation se vérifie par pas (1e-6), l'équilibre à 1e-3 près (ulp à 30 °C sur 6 ms de pas).
        foreach (double dt in new[] { .004, .005, .006 })
        {
            float[] cells = [100f], bands = [20f];
            float carcass = 20f, gas = 20f, rim = 20f;
            double worst = 0, previousSurface = 100;
            bool ordered = true;
            for (int i = 0; i < (int)(600 / dt); i++)
            {
                double before = Sum(cells[0], bands[0], carcass);
                TireThermalLayers.Step(cells, bands, ref carcass, ref gas, ref rim, p, [0], [0], [0], [0], 20, 20, dt);
                worst = Math.Max(worst, Math.Abs(Sum(cells[0], bands[0], carcass) - before) / before);
                ordered &= cells[0] <= previousSurface + 1e-4 && cells[0] >= bands[0] - 1e-3 && bands[0] >= carcass - 1e-3;
                previousSurface = cells[0];
            }
            e.Is($"dt {dt * 1e3:F0} ms : Σ C T conservé à chaque pas (pire écart relatif {worst:E1})", worst <= 1e-6);
            e.Near($"dt {dt * 1e3:F0} ms : équilibre surface (°C)", cells[0], 30, 1e-3);
            e.Near($"dt {dt * 1e3:F0} ms : équilibre masse (°C)", bands[0], 30, 1e-3);
            e.Near($"dt {dt * 1e3:F0} ms : équilibre carcasse (°C)", carcass, 30, 1e-3);
            e.Is($"dt {dt * 1e3:F0} ms : la chaleur circule de la surface vers la masse puis la carcasse (ordre des températures)", ordered);
        }
        // Bilan dissipatif : une puissance injectée dans la surface, sans air, élève Σ C T de P · t exactement.
        float[] c = [20f], b = [20f];
        float k = 20f, g = 20f, r = 20f;
        for (int i = 0; i < 20000; i++) TireThermalLayers.Step(c, b, ref k, ref g, ref r, p, [1000], [0], [0], [0], 20, 20, .005);
        e.Near("bilan dissipatif : Σ C T − Σ C T0 pour 1 000 W pendant 100 s (J)", Sum(c[0], b[0], k) - 16000 * 20, 1e5, 1e-3);
        e.Verify();
        static double Sum(double surface, double mass, double carcass) => 2000 * surface + 6000 * mass + 8000 * carcass;
    }

    public static void P3(string packagesDirectory)
    {
        PhysiqueAnalytique.Ecarts e = new("P3 (mesure)");
        TireModelSettings tire = Specs(packagesDirectory).GetTireModel(true);
        TireThermalSettings thermal = tire.Thermal!.Value with { ColdPressureBar = 1.8f };
        tire = tire with { Thermal = thermal };
        e.Near("gaz à 80 °C (bar)", TireSpatialState.GasPressureBar(1.8f, 80f), 2.376, 1e-3);
        e.Near("gaz à 20 °C (bar)", TireSpatialState.GasPressureBar(1.8f, 20f), 1.8, 1e-6);
        // Pneu froid posé à 35 °C ambiants : l'air et le gaz partent de 35 °C, la pression suit le gaz.
        TireSpatialState state = new();
        state.Reset(35f, tire, tire);
        e.Near("pneu froid à 35 °C ambiants (bar)", state.PressureBar(0), 1.944, 1e-3);
        e.Near("gaz initial (°C)", state.GasTemperature(0), 35, 1e-6);
        // Un pneu échauffé par l'hystérésis voit sa pression suivre son gaz : plus chaude, plus haute.
        float[] mass = new float[12], rim = new float[4];
        state.ResetMass(0, mass, rim);
        float[] acc = new float[TireAccumulator.Stride];
        float before = state.PressureBar(0);
        for (int i = 0; i < 20000; i++)
        {
            acc[TireAccumulator.HysteresisJoules] = 400f * .004f;
            acc[TireAccumulator.SlipJoules] = 2500f * .004f;
            acc[TireAccumulator.SpeedTime] = 50f * .004f;
            acc[TireAccumulator.RotationRadians] = 150f * .004f;
            acc[TireAccumulator.Time] = .004f;
            state.IntegrateLayers(0, 35f, 47f, in tire, in thermal, mass, rim, acc);
        }
        e.Is($"pression à chaud ({state.PressureBar(0):F3} bar) au-dessus de la pression à froid ({before:F3} bar)", state.PressureBar(0) > before + .05f);
        e.Near("pression publiée = pression du gaz (bar)", state.PressureBar(0), TireSpatialState.GasPressureBar(1.8f, state.GasTemperature(0)), 1e-6);
        e.Is("chaîne surface > masse > carcasse > gaz", state.MeanTemperature(0) > mass[0] && mass[1] > state.CarcassTemperature(0) && state.CarcassTemperature(0) > state.GasTemperature(0));
        e.Is("usure nulle sans glissement", state.MeanWear(0) == 0f);
        e.Verify();
    }

    public static void P4()
    {
        PhysiqueAnalytique.Ecarts e = new("P4 (mesure)");
        TireModelSettings settings = TireModelSettings.Generic with { FlatSpotDepthMmPerMJ = 10f, FlatSpotMaxDepthMm = 3f };
        foreach ((double megajoules, double depthMm) in new[] { (.2, 2.0), (.5, 3.0) })
        {
            TireFlatSpotState flat = new();
            float[] acc = new float[TireAccumulator.Stride];
            double drained = 0, stepped = 0;
            for (int i = 0; i < 1000; i++)
            {
                float joules = (float)(megajoules * 1e6 / 1000);
                TireAccumulator.AddFlatSpot(acc, 1f, 1f, joules);
                stepped += joules;
                if (i % 4 != 3) continue;
                drained += acc[TireAccumulator.FlatSpotJoules];
                TireAccumulator.DrainFlatSpot(acc, flat, 0, .29f, in settings, .02f);
                e.Is($"vidage {i}: accumulateur remis à 0", acc[TireAccumulator.FlatSpotJoules] == 0f);
            }
            e.Near($"{megajoules} MJ : somme vidée = somme des pas (J)", drained, stepped, 1e-6);
            e.Near($"{megajoules} MJ : profondeur du plat (mm)", flat.DepthMeters(0) * 1e3, depthMm, 1e-4);
        }
        e.Verify();
    }

    /// <summary>
    /// Jante (G_j de C5) : carcasse et jante isolées convergent vers <c>Σ C T / Σ C</c> en conservant <c>Σ C T</c> à chaque pas, la jante seule
    /// vers l'air avec <c>τ = C / G</c>. Les solutions analytiques sont celles de deux nœuds couplés, à 4, 5 et 6 ms.
    /// </summary>
    public static void PS2()
    {
        PhysiqueAnalytique.Ecarts e = new("PS2 (mesure)");
        // Carcasse 8 000 J/°C à 100 °C, jante 6 000 J/°C à 20 °C, G_j = 6 W/°C, sans air : τ = 1 / (G (1/C_c + 1/C_j)).
        TireThermalLayers.Parameters isolated = new(1, 0, 1, 0, 8000, 0, 0, 1, 0, 6000, 6, 0);
        double tau = 1d / (6d * (1d / 8000 + 1d / 6000)), equilibrium = (8000 * 100d + 6000 * 20d) / 14000;
        foreach (double dt in new[] { .004, .005, .006 })
        {
            float[] cells = [20f], bands = [20f];
            float carcass = 100f, gas = 20f, rim = 20f;
            double worst = 0;
            int steps = (int)Math.Round(600 / dt);
            for (int i = 0; i < steps; i++)
            {
                double before = 8000d * carcass + 6000d * rim;
                TireThermalLayers.Step(cells, bands, ref carcass, ref gas, ref rim, isolated, [0], [0], [0], [0], 20, 20, dt);
                worst = Math.Max(worst, Math.Abs(8000d * carcass + 6000d * rim - before) / before);
            }
            e.Is($"dt {dt * 1e3:F0} ms : Σ C T conservé à chaque pas avec la jante (pire écart relatif {worst:E1})", worst <= 1e-6);
            e.Near($"dt {dt * 1e3:F0} ms : carcasse à 600 s (°C)", carcass, equilibrium + (100 - equilibrium) * Math.Exp(-600 / tau), 3e-4);
            e.Near($"dt {dt * 1e3:F0} ms : jante à 600 s (°C)", rim, equilibrium - (equilibrium - 20) * Math.Exp(-600 / tau), 3e-4);
        }
        // Jante seule vers l'air : 6 000 J/°C, 5 W/°C, τ = 1 200 s, 80 °C vers 20 °C.
        TireThermalLayers.Parameters toAir = new(1, 0, 1, 0, 1, 0, 0, 1, 0, 6000, 0, 5);
        float[] c = [20f], b = [20f];
        float k = 20f, g = 20f, r = 80f;
        for (int i = 0; i < 150000; i++) TireThermalLayers.Step(c, b, ref k, ref g, ref r, toAir, [0], [0], [0], [0], 20, 20, .004);
        e.Near("jante vers l'air à 600 s (°C)", r, 20 + 60 * Math.Exp(-.5), 3e-4);
        e.Is("la jante n'échange pas avec une carcasse qui ne lui est pas liée (G_j = 0)", Math.Abs(k - 20f) < 1e-4f);
        e.Verify();
    }

    /// <summary>
    /// Phase de la sous-cadence (C2) : une voiture d'indice de grille <c>i</c> part avec <c>i mod N</c> ticks accumulés, <c>N = ceil(4 ms × F)</c>,
    /// donc intègre aux pas <c>N − phase</c>, puis tous les <c>N</c> ; le joueur (indice 0) garde les bits d'une voiture sans phase ; <c>Reset</c>
    /// la rétablit ; la session pose l'indice de grille sur chaque adversaire du mode nouveau.
    /// </summary>
    public static void PS3(string packagesDirectory)
    {
        PhysiqueAnalytique.Ecarts e = new("PS3 (mesure)");
        VehicleSpecs specs = Specs(packagesDirectory);
        foreach ((int hz, int grid, int[] expected) in new (int, int, int[])[]
                 { (1000, 0, [4, 8, 12]), (1000, 6, [2, 6, 10]), (1000, 3, [1, 5, 9]), (2000, 11, [5, 13]), (400, 1, [1, 3, 5]) })
        {
            (VehicleSimulator solver, _) = SolverFingerprintScenarios.Create(specs, Turn);
            solver.SetTireSubRatePhase(grid, hz);
            PhysicsModelState model = solver.ModelState!;
            int period = VehicleSimulator.SubRatePeriodTicks(hz), phase = grid % period;
            e.Is($"{hz} Hz, indice {grid} : N = {period}, phase {model.SubRatePhase} (attendu {phase})", model.SubRatePhase == phase && period == (hz == 400 ? 2 : hz / 250));
            List<int> fired = [];
            for (int step = 1; step <= expected[^1]; step++)
            {
                DriverInputs inputs = Turn.Inputs(step / (float)hz, specs.SteeringRatio);
                solver.Step(1f / hz, in inputs);
                if (model.SubRateSeconds == 0d) fired.Add(step);
            }
            e.Is($"{hz} Hz, indice {grid} : intégrations aux pas {string.Join(",", fired)} (attendu {string.Join(",", expected)})", fired.SequenceEqual(expected));
            solver.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
            e.Is($"{hz} Hz, indice {grid} : Reset rétablit la phase", model.SubRatePhase == phase && Math.Abs(model.SubRateSeconds - phase / (double)hz) < 1e-12);
        }
        // Le joueur (indice 0) et une voiture sans phase donnent les mêmes bits.
        string Run(bool setPhase)
        {
            (VehicleSimulator solver, _) = SolverFingerprintScenarios.Create(specs, Turn);
            if (setPhase) solver.SetTireSubRatePhase(0, 1000);
            for (int i = 0; i < 1500; i++) { DriverInputs inputs = Turn.Inputs(i / 1000f, specs.SteeringRatio); solver.Step(.001f, in inputs); }
            return Digest(solver);
        }
        e.Is("joueur (indice 0) : mêmes bits qu'une voiture sans phase", Run(true) == Run(false));
        // Session : l'adversaire d'indice i du mode nouveau reçoit l'indice de grille i + 1, le joueur 0.
        AdversairesScenarios.ConstantDriver driver = new(new DriverInputs { Throttle = .4f, RequestedGear = 1 });
        VehicleSimulator player = AdversairesScenarios.Solver(specs, opponent: false);
        PhysicsSession session = new(player, driver, rate: new SimulationRate(1000));
        VehicleSimulator[] opponents = [.. Enumerable.Range(0, 6).Select(_ => AdversairesScenarios.Solver(specs, opponent: true))];
        for (int i = 0; i < opponents.Length; i++) LocalRaceComposer.AddOpponent(session, opponents[i], driver, AdversairesScenarios.Pose(specs, 0f, 200f * (i + 1)));
        session.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
        e.Is("session : le joueur garde la phase 0", player.ModelState!.SubRatePhase == 0 && player.ModelState.SubRateSeconds == 0d);
        for (int i = 0; i < opponents.Length; i++)
            e.Is($"session : adversaire {i}, phase {opponents[i].ModelState!.SubRatePhase} (attendu {(i + 1) % 4})",
                opponents[i].ModelState!.SubRatePhase == (i + 1) % 4 && Math.Abs(opponents[i].ModelState!.SubRateSeconds - (i + 1) % 4 * .001) < 1e-12);
        e.Verify();
    }

    // ---- solveur complet -------------------------------------------------------------------------------------------------------

    private static VehicleSpecs Specs(string packagesDirectory) =>
        ParcCompliance.Specs(Path.Combine(packagesDirectory, "2024_porsche_992_gt3_r", "vehicle.json"), null);

    private static readonly SolverFingerprintScenarios.Maneuver Turn = new("etats", 12f, (t, ratio) => new DriverInputs
    {
        RequestedGear = 3, Throttle = t < 2f ? 1f : .5f, SteeringWheelAngleRad = t < 1f ? 0f : .1f * ratio * (t % 4f < 2f ? 1f : -1f)
    }, LaunchKph: 110f);

    private sealed record Run(string Digest, Vector4 SurfaceC, Vector4 Pressure, Vector4 Wear, long Bytes, double MassC, double RimC);

    private static Run Drive(VehicleSpecs specs, int hz, bool read, bool weather = false)
    {
        (VehicleSimulator solver, _) = SolverFingerprintScenarios.Create(specs, Turn);
        if (weather) solver.SetTireAmbient(30f, 42f);
        float dt = 1f / hz;
        int steps = (int)(Turn.Seconds * hz);
        long before = 0;
        for (int i = 0; i < steps; i++)
        {
            if (i == hz) before = GC.GetAllocatedBytesForCurrentThread();
            DriverInputs inputs = Turn.Inputs((float)i / hz, specs.SteeringRatio);
            solver.Step(dt, in inputs);
            if (read) { _ = solver.ReadTelemetry(); _ = solver.ReadSnapshot(); }
        }
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        VehicleRenderSnapshot t = solver.ReadSnapshot();
        return new Run(Digest(solver), new Vector4(t.TireTempFrontLeftC, t.TireTempFrontRightC, t.TireTempRearLeftC, t.TireTempRearRightC),
            t.TirePressureBar, t.TireWear01, bytes, solver.ModelState!.TireMassTemperatureC[0], solver.ModelState.TireRimTemperatureC[0]);
    }

    private static string Digest(VehicleSimulator solver)
    {
        byte[] state = new byte[solver.StateSizeBytes];
        solver.SaveState(state);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(state));
    }

    public static void PS1(string packagesDirectory)
    {
        PhysiqueAnalytique.Ecarts e = new("PS1 (mesure)");
        VehicleSpecs specs = Specs(packagesDirectory);
        foreach (int hz in new[] { 400, 1000, 2000 })
        {
            Run silent = Drive(specs, hz, read: false), reader = Drive(specs, hz, read: true);
            e.Is($"{hz} Hz : lire les sorties (températures, pression, usure, plat, cellules) ne change pas l'état au bit", silent.Digest == reader.Digest);
            e.Is($"{hz} Hz : {silent.Bytes} octets alloués après échauffement", silent.Bytes == 0);
            float rise = silent.SurfaceC.X - 20f;
            Console.WriteLine($"  états {hz} Hz : surface AV gauche {silent.SurfaceC.X:F2} °C, pression {silent.Pressure.X:F3} bar, usure {silent.Wear.X:E2}, masse {silent.MassC:F2} °C");
            e.Is($"{hz} Hz : le pneu chauffe en roulant ({rise:F2} °C)", rise > .3f && silent.SurfaceC.X < 150f);
            e.Is($"{hz} Hz : l'usure croît", silent.Wear.X > 0f && silent.Wear.X < .05f);
            e.Is($"{hz} Hz : la masse de gomme suit la surface sans la dépasser", silent.MassC > 20f && silent.MassC < silent.SurfaceC.X + 1e-3f);
            e.Is($"{hz} Hz : la jante suit la carcasse sans la dépasser ({silent.RimC:F4} °C, masse {silent.MassC:F2} °C)", silent.RimC > 20.0005 && silent.RimC < silent.MassC);
            Run hot = Drive(specs, hz, read: false, weather: true);
            e.Is($"{hz} Hz : une météo plus chaude (30 °C, route 42 °C) donne un pneu plus chaud ({hot.SurfaceC.X:F2} contre {silent.SurfaceC.X:F2} °C)", hot.SurfaceC.X > silent.SurfaceC.X + .3f);
        }
        // Sous-cadence : le thermique intègre à 250 Hz quel que soit le rythme du joueur ; les écarts restent ceux de la dynamique du véhicule
        // (glissement et charge dépendent déjà de la cadence), pas du schéma thermique.
        Run a = Drive(specs, 1000, false), b = Drive(specs, 2000, false);
        e.Near("surface 1 000 Hz contre 2 000 Hz (°C au-dessus de 20)", a.SurfaceC.X - 20, b.SurfaceC.X - 20, .25);
        e.Is("même cadence, mêmes bits", a.Digest == Drive(specs, 1000, false).Digest);
        e.Is("Reset : masse de gomme à la température de la carcasse, accumulateurs vides", ResetClean(specs));
        e.Verify();
    }

    private static bool ResetClean(VehicleSpecs specs)
    {
        (VehicleSimulator solver, _) = SolverFingerprintScenarios.Create(specs, Turn);
        for (int i = 0; i < 2000; i++) { DriverInputs inputs = Turn.Inputs(i / 1000f, specs.SteeringRatio); solver.Step(1f / 1000, in inputs); }
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters, specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        solver.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity));
        PhysicsModelState model = solver.ModelState!;
        return model.TireAccumulated.All(v => v == 0f) && model.SubRateSeconds == 0d && model.TireMassTemperatureC.All(v => Math.Abs(v - 20f) < 1e-4f) &&
            model.TireRimTemperatureC.All(v => Math.Abs(v - 20f) < 1e-4f);
    }
}
