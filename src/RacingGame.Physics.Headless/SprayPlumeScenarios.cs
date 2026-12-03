using System.Numerics;
using RacingGame.Host.Presentation;

namespace RacingGame.Physics.Headless;

/// <summary>Spray plume scenarios (plan 40, contrat-panache): split, puffs, concentration, windscreen intake, determinism.</summary>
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
}
