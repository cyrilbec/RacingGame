using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Simulation;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Mesures du prompt 04 du plan 109 : états du pneu (P1 à P4, PS1 de C5). Le solveur de couches <see cref="TireThermalLayers"/>, l'accumulateur
/// <see cref="TireAccumulator"/> et la pression du gaz sont ceux de la production ; le solveur complet (bloc <c>physicsModel</c>) intègre à 250 Hz
/// sur le temps accumulé. Les références restent celles de <see cref="ParcAnalytique"/> : aucune valeur ne se règle sur la mesure.
/// </summary>
internal static class ParcEtats
{
    private static readonly double[] StepsSeconds = [.001, .004, .005, .006];

    /// <summary>Un nœud : surface seule, sans échange avec la masse ni l'air autre que G = 100 W/°C.</summary>
    private static TireThermalLayers.Parameters OneNode() => new(2000, 0, 1, 0, 1, 0, 0, 1, 0);

    internal static void P1()
    {
        PhysiqueAnalytique.Ecarts e = new("P1 (mesure)");
        foreach (double dt in StepsSeconds)
        {
            float[] cells = [20f], bands = [20f];
            float carcass = 20f, gas = 20f;
            double[] power = [1500], toAir = [100], toRoad = [0], band = [0];
            int steps = (int)Math.Round(20 / dt);
            for (int i = 0; i < steps; i++)
                TireThermalLayers.Step(cells, bands, ref carcass, ref gas, OneNode(), power, toAir, toRoad, band, 20, 20, dt);
            e.Near($"dt {dt * 1e3:F0} ms : ΔT(20 s) (°C)", cells[0] - 20, 9.482, 1e-3);
        }
        // Cadence alternée 4 et 6 ms (adversaire à 550 Hz) : même résultat qu'à pas constant.
        float[] mixed = [20f], mixedBands = [20f];
        float mixedCarcass = 20f, mixedGas = 20f, elapsed = 0f;
        for (int i = 0; elapsed < 20f - 1e-6f; i++)
        {
            double dt = i % 2 == 0 ? .004 : .006;
            TireThermalLayers.Step(mixed, mixedBands, ref mixedCarcass, ref mixedGas, OneNode(), [1500], [100], [0], [0], 20, 20, dt);
            elapsed += (float)dt;
        }
        e.Near("4 et 6 ms alternés : ΔT (°C)", mixed[0] - 20, 9.482, 1e-3);
        e.Verify();
    }

    /// <summary>Surface 2 000 J/°C à 100 °C, masse 6 000 et carcasse 8 000 à 20 °C, G_sm = 200, G_mc = 100, sans air.</summary>
    internal static void P2()
    {
        PhysiqueAnalytique.Ecarts e = new("P2 (mesure)");
        TireThermalLayers.Parameters p = new(2000, 200, 6000, 100, 8000, 0, 0, 1, 0);
        // Températures stockées en flottants : la conservation se vérifie par pas (1e-6), l'équilibre à 1e-3 près (ulp à 30 °C sur 6 ms de pas).
        foreach (double dt in new[] { .004, .005, .006 })
        {
            float[] cells = [100f], bands = [20f];
            float carcass = 20f, gas = 20f;
            double worst = 0, previousSurface = 100;
            bool ordered = true;
            for (int i = 0; i < (int)(600 / dt); i++)
            {
                double before = Sum(cells[0], bands[0], carcass);
                TireThermalLayers.Step(cells, bands, ref carcass, ref gas, p, [0], [0], [0], [0], 20, 20, dt);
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
        float k = 20f, g = 20f;
        for (int i = 0; i < 20000; i++) TireThermalLayers.Step(c, b, ref k, ref g, p, [1000], [0], [0], [0], 20, 20, .005);
        e.Near("bilan dissipatif : Σ C T − Σ C T0 pour 1 000 W pendant 100 s (J)", Sum(c[0], b[0], k) - 16000 * 20, 1e5, 1e-3);
        e.Verify();
        static double Sum(double surface, double mass, double carcass) => 2000 * surface + 6000 * mass + 8000 * carcass;
    }

    internal static void P3(string packagesDirectory)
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
        float[] mass = new float[12];
        state.ResetMass(0, mass);
        float[] acc = new float[TireAccumulator.Stride];
        float before = state.PressureBar(0);
        for (int i = 0; i < 20000; i++)
        {
            acc[TireAccumulator.HysteresisJoules] = 400f * .004f;
            acc[TireAccumulator.SlipJoules] = 2500f * .004f;
            acc[TireAccumulator.SpeedTime] = 50f * .004f;
            acc[TireAccumulator.RotationRadians] = 150f * .004f;
            acc[TireAccumulator.Time] = .004f;
            state.IntegrateLayers(0, 35f, 47f, in tire, in thermal, mass, acc);
        }
        e.Is($"pression à chaud ({state.PressureBar(0):F3} bar) au-dessus de la pression à froid ({before:F3} bar)", state.PressureBar(0) > before + .05f);
        e.Near("pression publiée = pression du gaz (bar)", state.PressureBar(0), TireSpatialState.GasPressureBar(1.8f, state.GasTemperature(0)), 1e-6);
        e.Is("chaîne surface > masse > carcasse > gaz", state.MeanTemperature(0) > mass[0] && mass[1] > state.CarcassTemperature(0) && state.CarcassTemperature(0) > state.GasTemperature(0));
        e.Is("usure nulle sans glissement", state.MeanWear(0) == 0f);
        e.Verify();
    }

    internal static void P4()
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

    // ---- solveur complet -------------------------------------------------------------------------------------------------------

    private static VehicleSpecs Specs(string packagesDirectory) =>
        ParcCompliance.Specs(Path.Combine(packagesDirectory, "2024_porsche_992_gt3_r", "vehicle.json"), null);

    private static readonly SolverFingerprintScenarios.Maneuver Turn = new("etats", 12f, (t, ratio) => new DriverInputs
    {
        RequestedGear = 3, Throttle = t < 2f ? 1f : .5f, SteeringWheelAngleRad = t < 1f ? 0f : .1f * ratio * (t % 4f < 2f ? 1f : -1f)
    }, LaunchKph: 110f);

    private sealed record Run(string Digest, Vector4 SurfaceC, Vector4 Pressure, Vector4 Wear, long Bytes, double MassC);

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
            t.TirePressureBar, t.TireWear01, bytes, solver.ModelState!.TireMassTemperatureC[0]);
    }

    private static string Digest(VehicleSimulator solver)
    {
        byte[] state = new byte[solver.StateSizeBytes];
        solver.SaveState(state);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(state));
    }

    internal static void PS1(string packagesDirectory)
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
        return model.TireAccumulated.All(v => v == 0f) && model.SubRateSeconds == 0d && model.TireMassTemperatureC.All(v => Math.Abs(v - 20f) < 1e-4f);
    }
}
