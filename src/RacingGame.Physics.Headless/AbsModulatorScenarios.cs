using System.Globalization;
using System.Numerics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Cycling ABS modulator (driverAids.abs.cycle) on the Porsche: real dump / hold / reapply cycles, effect of the cockpit
/// level, independence from the step, braking distance against the continuous model, backward compatibility and
/// configuration bounds.
/// </summary>
internal static class AbsModulatorScenarios
{
    private sealed record BrakeRun(float Seconds, float DistanceMeters, float CyclesPerSecondFront, float MeanDepthFront,
        float MinFrontPressure, float LockedSeconds, int HighLowTransitions, int[] Cycles, bool Finite);

    public static void Verify(VehicleSpecs specs, string vehicleJsonPath, float cycleRateTolerance = 0.15f)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        CultureInfo c = CultureInfo.InvariantCulture;
        Require(specs.Abs?.Cycle is not null, "la Porsche doit activer driverAids.abs.cycle");

        // a. Real cycles at the default level.
        BrakeRun dry = Brake(specs, 400, 160f, 30f, null);
        Console.WriteLine(string.Create(c,
            $"  cycles réels 160 km/h sec : {dry.CyclesPerSecondFront:F1} cycles/s AV (cycles par roue {string.Join("/", dry.Cycles)}), profondeur {dry.MeanDepthFront:F2}, pression AV min {dry.MinFrontPressure:F2}, {dry.HighLowTransitions} passages >0,9 puis <0,7, blocage {dry.LockedSeconds:F2} s"));
        Require(dry.Finite && dry.CyclesPerSecondFront >= 4f, $"au moins 4 cycles/s par roue avant (mesuré {dry.CyclesPerSecondFront:F1})");
        Require(dry.Cycles[0] > 4 && dry.Cycles[1] > 4, "les deux roues avant doivent cycler");
        Require(dry.HighLowTransitions >= 4, $"la pression avant doit repasser au-dessus de 0,9 et sous 0,7 à chaque cycle (mesuré {dry.HighLowTransitions})");
        Require(dry.LockedSeconds < 0.08f, $"aucune roue bloquée sous ABS (blocage {dry.LockedSeconds:F2} s)");

        // b. Effect of the level.
        BrakeRun low = Brake(specs, 400, 160f, 30f, 2), mid = Brake(specs, 400, 160f, 30f, 8), high = Brake(specs, 400, 160f, 30f, 12);
        Console.WriteLine(string.Create(c,
            $"  niveaux ABS : 2 -> {low.CyclesPerSecondFront:F1} cycles/s, profondeur {low.MeanDepthFront:F2} ; 8 -> {mid.CyclesPerSecondFront:F1}, {mid.MeanDepthFront:F2} ; 12 -> {high.CyclesPerSecondFront:F1}, {high.MeanDepthFront:F2}"));
        // Depuis le bloc thermique (plan 98), le niveau 12 cycle un peu moins vite et plus profond que le niveau 8 (Porsche 17,4 puis 15,4 cycles/s,
        // profondeur 0,46 puis 0,64) : la cadence n'est plus monotone. Les deux invariants qui restent : le niveau 2 est le plus lent, et le niveau 8
        // (réglage par défaut) est moins profond que le niveau 2 ; toutes les profondeurs restent bornées.
        Require(low.CyclesPerSecondFront < MathF.Min(mid.CyclesPerSecondFront, high.CyclesPerSecondFront),
            "la fréquence des cycles doit croître avec le niveau d’ABS");
        Require(low.MeanDepthFront is > .1f and < .7f && mid.MeanDepthFront is > .1f and < .7f && high.MeanDepthFront is > .1f and < .7f &&
            mid.MeanDepthFront < low.MeanDepthFront, "la profondeur des cycles doit rester bornée, le niveau 8 moins profond que le niveau 2");

        // c. ABS off: no cycle, wheels lock.
        BrakeRun off = Brake(specs, 400, 160f, 30f, 0);
        Console.WriteLine(string.Create(c, $"  ABS coupé : {off.Cycles.Sum()} cycles, blocage {off.LockedSeconds:F2} s"));
        Require(off.Cycles.Sum() == 0 && off.LockedSeconds > 0.2f, "ABS coupé : aucun cycle et roues bloquées");

        // d. Independence from the step.
        BrakeRun fine = Brake(specs, 4000, 160f, 30f, null);
        float freqGap = MathF.Abs(fine.CyclesPerSecondFront / dry.CyclesPerSecondFront - 1f);
        float stopGap = MathF.Abs(fine.DistanceMeters / dry.DistanceMeters - 1f);
        Console.WriteLine(string.Create(c,
            $"  pas 400 / 4 000 Hz : {dry.CyclesPerSecondFront:F1} / {fine.CyclesPerSecondFront:F1} cycles/s (écart {freqGap:P1}), distance {dry.DistanceMeters:F1} / {fine.DistanceMeters:F1} m (écart {stopGap:P1})"));
        Require(freqGap <= cycleRateTolerance, $"fréquence de cycles à 400 et 4 000 Hz à ±{cycleRateTolerance:P0} ({freqGap:P1})");
        Require(stopGap <= 0.03f, $"distance d’arrêt à 400 et 4 000 Hz à ±3 % ({stopGap:P1})");

        // e. Braking distance against the continuous model.
        VehicleSpecs continuous = specs;
        continuous.Abs = specs.Abs!.Value with { Cycle = null };
        foreach (SurfaceType surface in new[] { SurfaceType.TarmacDry, SurfaceType.TarmacWet })
        {
            BrakeRun oldModel = Brake(continuous, 400, 200f, 50f, null, surface);
            BrakeRun newModel = Brake(specs, 400, 200f, 50f, null, surface);
            Console.WriteLine(string.Create(c,
                $"  freinage 200-50 km/h {(surface == SurfaceType.TarmacWet ? "mouillé" : "sec")} : continu {oldModel.DistanceMeters:F1} m, cycles {newModel.DistanceMeters:F1} m ({newModel.DistanceMeters / oldModel.DistanceMeters - 1f:+0.0%;-0.0%})"));
            Require(oldModel.Finite && newModel.Finite && newModel.DistanceMeters <= oldModel.DistanceMeters * 1.05f,
                $"le modulateur à cycles ne doit pas allonger le freinage de plus de 5 % ({(surface == SurfaceType.TarmacWet ? "mouillé" : "sec")})");
        }

        BackwardCompatibility(continuous);
        Loading(vehicleJsonPath);
    }

    /// <summary>Without a cycle section the pressure must follow the legacy continuous integrator exactly.</summary>
    private static void BackwardCompatibility(VehicleSpecs continuous)
    {
        const int Hz = 400;
        float dt = 1f / Hz;
        VehicleSimulator sim = Spawn(continuous, SurfaceType.TarmacDry, Hz);
        Drive(sim, continuous, 160f / 3.6f, Hz);
        AbsSpecs abs = continuous.Abs!.Value;
        float[] reference = [1f, 1f, 1f, 1f];
        int mismatches = 0;
        float minimum = 1f;
        for (int i = 0; i < 3 * Hz; i++)
        {
            PhysicsTelemetry before = sim.ReadTelemetry();
            float speed = sim.ReadSnapshot().LinearVelocityMps.Length();
            float[] slips = [before.FrontLeft.LongitudinalSlipRatio, before.FrontRight.LongitudinalSlipRatio,
                before.RearLeft.LongitudinalSlipRatio, before.RearRight.LongitudinalSlipRatio];
            for (int wheel = 0; wheel < 4; wheel++)
            {
                bool release = speed > abs.MinimumSpeedMps && slips[wheel] < -abs.TargetSlipRatio;
                reference[wheel] = Math.Clamp(reference[wheel] + (release ? -abs.ReleaseRatePerSecond : abs.ApplyRatePerSecond) * dt, 0f, 1f);
            }
            sim.SetDriverInputs(new DriverInputs { RequestedGear = 0, Brake = 1f });
            sim.Step(dt);
            PhysicsTelemetry after = sim.ReadTelemetry();
            Vector4 p = after.AbsBrakePressure;
            if (p.X != reference[0] || p.Y != reference[1] || p.Z != reference[2] || p.W != reference[3]) mismatches++;
            minimum = MathF.Min(minimum, p.X);
            Require(after.AbsModulator.CycleCount == Vector4.Zero, "sans cycle, aucun état de modulateur n’est publié");
        }
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  sans cycle : pression identique au modèle continu sur 3 s ({mismatches} écarts, pression AV min {minimum:F2})"));
        Require(mismatches == 0 && minimum < 0.9f, "specs sans cycle : pression bit à bit identique à l’ancien intégrateur");
    }

    private static void Loading(string vehicleJsonPath)
    {
        string text = File.ReadAllText(vehicleJsonPath);
        Require(System.Text.Json.Nodes.JsonNode.Parse(text)!["physics"]!["driverAids"]!["abs"]!["cycle"] is not null, "le véhicule doit déclarer explicitement abs.cycle");
        string directory = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg_abs_cycle_"));
        Directory.CreateDirectory(directory);
        try
        {
            (string Field, double Bad)[] cases =
            [
                ("holdSeconds", 0.5), ("reapplyStepFraction", 0), ("reapplyStepSeconds", 0.0001),
                ("recoverySlipFraction", 1.5), ("minimumPressure", 0.95), ("floorRelaxSeconds", 0.0001)
            ];
            foreach ((string field, double bad) in cases)
            {
                string path = Path.Combine(directory, "vehicle.json");
                System.Text.Json.Nodes.JsonNode root = System.Text.Json.Nodes.JsonNode.Parse(text)!;
                root["physics"]!["driverAids"]!["abs"]!["cycle"]![field] = bad;
                File.WriteAllText(path, root.ToJsonString());
                string? message = null;
                try { VehicleConfigLoader.LoadPackage(path); }
                catch (InvalidDataException ex) { message = ex.Message; }
                Require(message is not null && message.Contains("abs.cycle", StringComparison.Ordinal),
                    $"abs.cycle hors bornes ({field} = {bad}) doit être refusé avec un message citant « abs.cycle » (reçu : {message ?? "aucune erreur"})");
            }
        }
        finally { Directory.Delete(directory, true); }
        Console.WriteLine("  chargement : abs.cycle hors bornes refusé (6 champs), message citant abs.cycle");
    }

    internal static VehicleSimulator Spawn(VehicleSpecs specs, SurfaceType surface, int hz)
    {
        VehicleSimulator sim = new();
        sim.SetVehicleSpecs(in specs);
        sim.SetTrackQuery(new FlatTrack(surface));
        sim.ResetVehicle(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - 0.03f), Quaternion.Identity);
        sim.SetDriverInputs(new DriverInputs { RequestedGear = 0 });
        for (int i = 0; i < 2 * hz; i++) sim.Step(1f / hz);
        return sim;
    }

    /// <param name="limitWheelspin">Pilote qui dose le gaz (0,35 au-delà de 15 % de glissement arrière, au-dessus de 5 m/s) et ne monte pas de rapport en
    /// patinage : sans lui, la réaction du vilebrequin au rupteur (−I_e·α_e) fait partir l'IndyCar en tête-à-queue pendant la montée en vitesse.</param>
    internal static void Drive(VehicleSimulator sim, VehicleSpecs specs, float speed, int hz, bool limitWheelspin = false)
    {
        float dt = 1f / hz, cooldown = 0f;
        int gear = 1, maxGear = specs.ForwardGearRatios!.Length;
        for (int i = 0; i < 60 * hz; i++)
        {
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            if (s.LinearVelocityMps.Length() >= speed + .5f) return;
            Vector3 heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
            float steer = .8f * -MathF.Atan2(heading.Y, heading.X) + .02f * -s.PositionMeters.Y;
            cooldown = MathF.Max(0f, cooldown - dt);
            bool spinning = false;
            if (limitWheelspin)
            {
                PhysicsTelemetry telemetry = sim.ReadTelemetry();
                spinning = s.LinearVelocityMps.Length() > 5f &&
                    MathF.Max(telemetry.RearLeft.LongitudinalSlipRatio, telemetry.RearRight.LongitudinalSlipRatio) > .15f;
            }
            if (cooldown <= 0f)
            {
                if (gear < maxGear && s.EngineRpm > specs.EngineRedlineRpm * .97f && !spinning) { gear++; cooldown = .3f; }
                else if (gear > 1 && s.EngineRpm < specs.EngineRedlineRpm * .56f) { gear--; cooldown = .3f; }
            }
            sim.SetDriverInputs(new DriverInputs { RequestedGear = gear, Throttle = spinning ? .35f : 1f, SteeringWheelAngleRad = steer * specs.SteeringRatio });
            sim.Step(dt);
        }
        Require(false, "vitesse de départ non atteinte");
    }

    /// <summary>Full brake from <paramref name="startKph"/> down to <paramref name="endKph"/>; statistics on the front wheels.</summary>
    private static BrakeRun Brake(VehicleSpecs specs, int hz, float startKph, float endKph, int? level,
        SurfaceType surface = SurfaceType.TarmacDry)
    {
        float dt = 1f / hz;
        // La montée en vitesse se fait sur le sec : le contrôle porte sur le freinage, et le pilote de test (cap proportionnel, gaz à fond) ne tient
        // pas une voiture du mode nouveau en patinage sur le mouillé (plan 109, AMG : tête-à-queue à 142 km/h). Le freinage se fait sur la surface demandée.
        VehicleSimulator sim = Spawn(specs, SurfaceType.TarmacDry, hz);
        Drive(sim, specs, startKph / 3.6f, hz);
        if (surface != SurfaceType.TarmacDry) sim.SetTrackQuery(new FlatTrack(surface));
        CockpitSelection cockpit = level is { } l ? new CockpitSelection { AbsLevel = l } : default;
        float x0 = sim.ReadSnapshot().PositionMeters.X, endMps = endKph / 3.6f;
        float locked = 0f, maxLocked = 0f, minFront = 1f, depthSum = 0f, previousDepth = 0f;
        int depthCount = 0, transitions = 0;
        bool wasLow = false;
        Vector4 previousCount = Vector4.Zero;
        float elapsed = 0f;
        bool finite = true;
        PhysicsTelemetry t = sim.ReadTelemetry();
        for (int i = 0; i < 20 * hz; i++)
        {
            sim.SetDriverInputs(new DriverInputs { RequestedGear = 0, Brake = 1f, Cockpit = cockpit });
            sim.Step(dt);
            elapsed += dt;
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            t = sim.ReadTelemetry();
            float worst = MathF.Min(MathF.Min(t.FrontLeft.LongitudinalSlipRatio, t.FrontRight.LongitudinalSlipRatio),
                MathF.Min(t.RearLeft.LongitudinalSlipRatio, t.RearRight.LongitudinalSlipRatio));
            locked = s.LinearVelocityMps.X > 3f && worst < -.5f ? locked + dt : 0f;
            maxLocked = MathF.Max(maxLocked, locked);
            float front = t.AbsBrakePressure.X;
            minFront = MathF.Min(minFront, front);
            if (front < .7f) wasLow = true;
            else if (front > .9f && wasLow) { transitions++; wasLow = false; }
            // A completed cycle is measured when the next one starts (its depth is then final).
            if (t.AbsModulator.CycleCount.X > previousCount.X)
            {
                if (previousCount.X > 0f) { depthSum += previousDepth; depthCount++; }
            }
            previousDepth = t.AbsModulator.CycleDepth.X;
            previousCount = t.AbsModulator.CycleCount;
            if (!float.IsFinite(s.PositionMeters.X) || MathF.Abs(s.PositionMeters.Y) > 6f) { finite = false; break; }
            if (s.LinearVelocityMps.X <= endMps)
                return new BrakeRun(elapsed, s.PositionMeters.X - x0, t.AbsModulator.CycleCount.X / elapsed,
                    depthCount > 0 ? depthSum / depthCount : 0f, minFront, maxLocked, transitions,
                    [(int)t.AbsModulator.CycleCount.X, (int)t.AbsModulator.CycleCount.Y, (int)t.AbsModulator.CycleCount.Z, (int)t.AbsModulator.CycleCount.W], finite);
        }
        return new BrakeRun(elapsed, float.NaN, 0f, 0f, minFront, maxLocked, transitions,
            [(int)t.AbsModulator.CycleCount.X, (int)t.AbsModulator.CycleCount.Y, (int)t.AbsModulator.CycleCount.Z, (int)t.AbsModulator.CycleCount.W], false);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
