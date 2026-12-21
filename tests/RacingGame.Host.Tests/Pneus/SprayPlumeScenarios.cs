using RacingGame.Race.Server;
using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Host;
using RacingGame.Host.Presentation;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Host.Tests;

/// <summary>Spray plume scenarios: split, puffs, concentration, windscreen intake, determinism.</summary>
internal static class SprayPlumeScenarios
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static bool Near(float actual, float expected, float relative = 1e-4f, float absolute = 1e-6f) =>
        expected == 0f ? MathF.Abs(actual) <= absolute : MathF.Abs(actual - expected) <= relative * MathF.Abs(expected);

    private static void CheckSplit(float spray, float depth, float speed, float bow, float jet, float mist)
    {
        SprayRates r = SprayPlume.Split(spray, depth, speed, new SprayPlumeSettings());
        Require(Near(r.BowKgPerS, bow) && Near(r.JetKgPerS, jet) && Near(r.MistKgPerS, mist),
            $"Split({spray}, {depth}, {speed}) = ({r.BowKgPerS}, {r.JetKgPerS}, {r.MistKgPerS}), attendu ({bow}, {jet}, {mist})");
    }

    public static void Split()
    {
        CheckSplit(16.5f, 0.001f, 55f, 1.425f, 14.25f, 0.825f);
        CheckSplit(12f, 0.002f, 20f, 0f, 11.95709f, 0.042908f);
        CheckSplit(36f, 0.003f, 40f, 20.23093f, 14.45066f, 1.318404f);
        CheckSplit(5f, 0f, 0f, 0f, 5f, 0f);
        CheckSplit(float.NaN, 0.001f, 20f, 0f, 0f, 0f);
        foreach (float mdot in new[] { 1f, 20f })
            foreach (float h in new[] { 0f, 0.0005f, 0.003f })
                foreach (float v in new[] { 0f, 10f, 30f, 80f })
                {
                    SprayRates r = SprayPlume.Split(mdot, h, v, new SprayPlumeSettings());
                    float sum = r.BowKgPerS + r.JetKgPerS + r.MistKgPerS;
                    Require(MathF.Abs(sum - mdot) <= 1e-5f * mdot, $"somme des composantes {sum} != {mdot} (h {h}, V {v})");
                }
    }

    private static SprayCarInput Car(Vector3 velocity, float spray, float depth) =>
        new(Vector3.Zero, Quaternion.Identity, velocity, new Vector3(-2.3f, 0f, 0.6f), new Vector4(spray), new Vector4(depth));

    /// <summary>Reference puff: car 1 wet at 55 m/s for one step, then ten dry steps; car 0 still and dry.</summary>
    private static SprayPlume ReferencePlume()
    {
        var plume = new SprayPlume(new SprayPlumeSettings());
        var cars = new SprayCarInput[2];
        cars[0] = Car(Vector3.Zero, 0f, 0f);
        cars[1] = Car(new Vector3(55f, 0f, 0f), 16.5f, 0.001f);
        plume.Step(0.1f, cars);
        cars[1] = Car(Vector3.Zero, 0f, 0f);
        for (int i = 0; i < 10; i++) plume.Step(0.1f, cars);
        return plume;
    }

    public static void PuffsAndConcentration()
    {
        SprayPlume plume = ReferencePlume();
        Require(plume.PuffCount(1) == 1, $"une bouffée attendue, {plume.PuffCount(1)}");
        SprayPuff p = plume.Puff(1, 0);
        Require(Near(p.AgeSeconds, 1f), $"âge {p.AgeSeconds}");
        Require(Near(p.RadiusMeters, 1.5f), $"rayon {p.RadiusMeters}");
        Require(Near(p.MassKg, 0.221206f), $"masse {p.MassKg}");
        Require(Near(p.CenterMeters.X, 16.53627f) && Near(p.CenterMeters.Y, 0f) && Near(p.CenterMeters.Z, 1.1f), $"centre {p.CenterMeters}");
        Require(Near(p.VelocityMps.X, 9.45466f) && Near(p.VelocityMps.Y, 0f) && Near(p.VelocityMps.Z, 0f), $"vitesse {p.VelocityMps}");
        Require(Near(p.OpticalDepth, 0.469413f), $"profondeur optique {p.OpticalDepth}");
        Require(Near(plume.Concentration(p.CenterMeters, 0), 0.0041615f), $"concentration au centre {plume.Concentration(p.CenterMeters, 0)}");
        Require(Near(plume.Concentration(p.CenterMeters + Vector3.UnitY, 0), 0.0033323f), $"concentration à 1 m {plume.Concentration(p.CenterMeters + Vector3.UnitY, 0)}");
        Require(plume.Concentration(p.CenterMeters, 1) == 0f, "voiture émettrice exclue : concentration nulle");

        var wet = new SprayPlume(new SprayPlumeSettings());
        var cars = new[] { Car(Vector3.Zero, 0f, 0f), Car(new Vector3(55f, 0f, 0f), 16.5f, 0.001f) };
        for (int i = 0; i < 70; i++)
        {
            wet.Step(0.1f, cars);
            Require(wet.PuffCount(1) <= SprayPlume.PuffsPerCar, $"pas {i} : {wet.PuffCount(1)} bouffées");
            for (int k = 0; k < wet.PuffCount(1); k++)
                Require(wet.Puff(1, k).AgeSeconds <= 6f, $"pas {i} : bouffée d'âge {wet.Puff(1, k).AgeSeconds}");
        }
    }

    public static void Windscreen()
    {
        SprayPlume plume = ReferencePlume();
        Vector3 centre = plume.Puff(1, 0).CenterMeters;
        float intake = plume.WindscreenIntake(centre, new Vector3(30f, 0f, 0f), 0);
        Require(Near(intake, 0.042750f), $"apport pare-brise {intake}");
        Require(plume.WindscreenIntake(centre, new Vector3(30f, 0f, 0f), 1) == 0f, "voiture émettrice exclue : apport nul");
    }

    private static void Feed(SprayPlume plume, SprayCarInput[] cars, int step)
    {
        for (int c = 0; c < cars.Length; c++)
        {
            float t = step / 60f;
            cars[c] = new SprayCarInput(new Vector3(40f * t - 12f * c, 2f * c, 0f), Quaternion.Identity, new Vector3(40f + c, 0f, 0f),
                new Vector3(-2.3f, 0f, 0.6f), new Vector4(8f + c), new Vector4(0.001f * (1 + c)));
        }
        plume.Step(1f / 60f, cars);
    }

    public static void DeterminismAndAllocation()
    {
        var a = new SprayPlume(new SprayPlumeSettings());
        var b = new SprayPlume(new SprayPlumeSettings());
        var carsA = new SprayCarInput[3];
        var carsB = new SprayCarInput[3];
        for (int i = 0; i < 200; i++) { Feed(a, carsA, i); Feed(b, carsB, i); }
        for (int c = 0; c < 3; c++)
        {
            Require(a.PuffCount(c) == b.PuffCount(c), $"voiture {c} : nombre de bouffées différent");
            for (int k = 0; k < a.PuffCount(c); k++)
            {
                SprayPuff x = a.Puff(c, k), y = b.Puff(c, k);
                Require(BitConverter.SingleToInt32Bits(x.MassKg) == BitConverter.SingleToInt32Bits(y.MassKg) && x == y,
                    $"voiture {c}, bouffée {k} : différence au bit");
            }
        }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 200; i < 400; i++)
        {
            float t = i / 60f;
            for (int c = 0; c < 3; c++)
                carsA[c] = new SprayCarInput(new Vector3(40f * t - 12f * c, 2f * c, 0f), Quaternion.Identity, new Vector3(40f + c, 0f, 0f),
                    new Vector3(-2.3f, 0f, 0.6f), new Vector4(8f + c), new Vector4(0.001f * (1 + c)));
            a.Step(1f / 60f, carsA);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"{allocated} octets alloués sur 200 Step");
    }

    /// <summary>Publication: an opponent at 100 km/h on a 1 mm wet flat track, dry control, zero allocation per Fill.</summary>
    public static void Publication(VehicleSpecs specs)
    {
        (float maxSpray, int puffs, int wetCars, float jet) = Drive(specs, wet: true);
        Require(maxSpray > 0f, "adversaire : OpponentState.WaterSprayKgPerS nul sur piste mouillée");
        Require(jet > 0f, "FrameView.SprayCars[1].Wheels[w].JetKgPerS nul sur piste mouillée");
        Require(puffs > 0, "SprayPuffCount nul après 1 s à 100 km/h sur piste mouillée");
        Require(wetCars == 1, $"{wetCars} voiture(s) avec un débit (joueur immobile : attendu 1)");
        (float drySpray, int dryPuffs, int dryCars, float dryJet) = Drive(specs, wet: false);
        Require(drySpray == 0f && dryPuffs == 0 && dryCars == 0 && dryJet == 0f, $"au sec : débit {drySpray}, bouffées {dryPuffs}, voitures {dryCars}, jet {dryJet}");
        Console.WriteLine($"    gerbe publiée : débit adversaire {maxSpray:F1} kg/s, jet {jet:F1} kg/s, {puffs} bouffées, 0 octet par Fill");
    }

    private static (float MaxSpray, int Puffs, int CarsWithSpray, float Jet) Drive(VehicleSpecs specs, bool wet)
    {
        SimulationRate rate = new(400);
        VehicleSimulator playerSolver = AdversairesScenarios.Solver(specs, opponent: false);
        VehicleSimulator opponentSolver = AdversairesScenarios.Solver(specs, opponent: true);
        ITrackQuery track = new FlatTrack(wet ? SurfaceType.TarmacWet : SurfaceType.TarmacDry, waterDepthMeters: wet ? 0.001f : 0f);
        playerSolver.SetTrackQuery(track);
        opponentSolver.SetTrackQuery(track);
        PhysicsSession session = new(playerSolver, new AdversairesScenarios.ConstantDriver(new DriverInputs { RequestedGear = 1 }), rate: rate);
        // 45 % de gaz : à fond sur 1 mm d'eau, le slick patine, part en tête-à-queue ou fait caler le moteur avant 100 km/h. Rapport 3 (brosse discrétisée, plan 123 prompt 07) : au rapport 2 la voiture décroche vers 96 km/h.
        LocalRaceComposer.AddOpponent(session, opponentSolver, new AdversairesScenarios.ConstantDriver(new DriverInputs { RequestedGear = 3, Throttle = .45f }),
            AdversairesScenarios.Pose(specs, 0f, 20f));
        session.Reset(AdversairesScenarios.Pose(specs, 80f, 0f));

        SprayPublisher publisher = new(specs, [specs]);
        EngineCoordinates coordinates = new(EngineAxes.Godot);
        FrameView view = default;
        PublishedStep previous = default;
        float dt = rate.StepDeltaSeconds;
        int step = 0, afterReached = 0;
        float maxSpray = 0f, jet = 0f;
        int puffs = 0, carsWithSpray = 0;
        long allocated = 0;
        bool reached = false;
        while (afterReached < (int)(1f / dt) && step < 20 * 400)
        {
            // Les adversaires arrivent par la connexion : l'image du pas n porte leur état à la fin du pas n - 1.
            PhysicsTelemetry expected = opponentSolver.ReadTelemetry();
            PublishedStep latest = session.Advance();
            step++;
            if (step == 1) previous = latest;
            VehicleState state = latest.Vehicle.State;
            long before = GC.GetAllocatedBytesForCurrentThread();
            publisher.Fill(in previous, in latest, in state, 1f, dt, coordinates, ref view);
            if (reached) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            previous = latest;
            if (!reached && latest.Opponents[0].LinearVelocityMps.Length() >= 100f / 3.6f) reached = true;
            if (!reached) continue;
            afterReached++;
            OpponentState published = latest.Opponents[0];
            Vector4 spray = published.WaterSprayKgPerS;
            Require(spray == new Vector4(expected.FrontLeft.Emission.WaterSprayKgPerS, expected.FrontRight.Emission.WaterSprayKgPerS,
                expected.RearLeft.Emission.WaterSprayKgPerS, expected.RearRight.Emission.WaterSprayKgPerS),
                $"OpponentState.WaterSprayKgPerS {spray} différent des débits du solveur adverse");
            Require(published.WaterDepthMeters == new Vector4(expected.FrontLeft.WaterDepthMeters, expected.FrontRight.WaterDepthMeters,
                expected.RearLeft.WaterDepthMeters, expected.RearRight.WaterDepthMeters), "OpponentState.WaterDepthMeters différent du solveur adverse");
            maxSpray = MathF.Max(maxSpray, MathF.Max(MathF.Max(spray.X, spray.Y), MathF.Max(spray.Z, spray.W)));
            for (int w = 0; w < 4; w++) jet = MathF.Max(jet, view.SprayCars[1].Wheels[w].JetKgPerS);
            puffs = view.SprayPuffCount;
            carsWithSpray = 0;
            for (int c = 0; c < FrameView.MaxSprayCars; c++)
                for (int w = 0; w < 4; w++)
                    if (view.SprayCars[c].Wheels[w].BowKgPerS + view.SprayCars[c].Wheels[w].JetKgPerS > 0.01f) { carsWithSpray++; break; }
        }
        Require(reached, "l'adversaire n'atteint pas 100 km/h en 20 s");
        Require(allocated == 0, $"SprayPublisher.Fill : {allocated} octets alloués");
        return (maxSpray, puffs, carsWithSpray, jet);
    }
}
