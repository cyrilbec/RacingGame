using System.Numerics;
using RacingGame.Harness;
using RacingGame.Physics.Components.Systems;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Tests.Support;

namespace RacingGame.Physics.Tests;

/// <summary>Carburant mobile dans le réservoir (<c>fuel.slosh</c>) : masse mobile amortie, bornée, quantité de mouvement conservée.</summary>
internal static class FuelSloshScenarios
{
    private static readonly FlatTrack Flat = new(SurfaceType.TarmacDry);
    private static readonly FuelSloshSpecs Tank = new()
    {
        LengthMeters = .8f, WidthMeters = .62f, HeightMeters = .25f, MobileFractionAtHalf = .08f, DampingRatio = .85f
    };
    private const float Capacity = 86f;
    private static readonly Vector3 Arm = new(.9f, 0f, -.1f);

    /// <summary>Plein ou vide : aucune masse mobile, aucun effort ; maximum à mi-niveau, symétrique.</summary>
    public static void MobileMass()
    {
        float Mass(float filling)
        {
            return FuelSloshModel.MobileMassKg(Tank, Capacity, Capacity * filling);
        }
        Require(Mass(0f) == 0f && Mass(1f) == 0f, "réservoir vide ou plein : masse mobile nulle");
        float half = Mass(.5f);
        Require(MathF.Abs(half - .08f * 43f) < 1e-3f, $"mi-niveau : {half:F3} kg au lieu de {.08f * 43f:F3}");
        float low = Mass(.3f), high = Mass(.7f);
        Require(low < half && high < half && Mass(.1f) < low && Mass(.9f) < high, "la masse mobile doit culminer à mi-niveau");
        FuelSloshModel model = new();
        model.Observe(new(8f, 5f, 0f), default, default, Vector3.UnitZ, Arm, 9.80665f);
        for (int i = 0; i < 200; i++)
        {
            model.Step(Tank, Capacity, 0f, Arm, 1f / 1000f, out Vector3 force, out Vector3 moment);
            Require(force == Vector3.Zero && moment == Vector3.Zero, "réservoir vide : aucun effort");
            model.Step(Tank, Capacity, Capacity, Arm, 1f / 1000f, out force, out moment);
            Require(force == Vector3.Zero && moment == Vector3.Zero && model.OffsetMeters == default, "réservoir plein : aucun mouvement");
        }
    }

    /// <summary>Réponse à un échelon de 3 m/s² : fortement amortie (dépassement < 2 %), même courbe de 400 à 2 000 Hz, bornée par les parois.</summary>
    public static void StepResponse()
    {
        float[] atHalfSecond = new float[3];
        int index = 0;
        foreach (int hz in new[] { 400, 1000, 2000 })
        {
            FuelSloshModel model = new();
            float dt = 1f / hz, peak = 0f, offset = 0f;
            model.Observe(new(3f, 0f, 0f), default, default, Vector3.UnitZ, Arm, 9.80665f);
            for (int i = 0; i < 6 * hz; i++)
            {
                model.Step(Tank, Capacity, 43f, Arm, dt, out _, out _);
                offset = model.OffsetMeters.X;
                peak = MathF.Min(peak, offset);
                if (i == hz / 2 - 1) atHalfSecond[index++] = offset;
            }
            float omega2 = MathF.PI * 9.80665f / .8f * MathF.Tanh(MathF.PI * .125f / .8f);
            float expected = -3f / omega2;
            Require(MathF.Abs(expected) < .2f, $"cas de test hors des parois : {expected} m");
            Require(MathF.Abs(offset - expected) < .01f * MathF.Abs(expected), $"{hz} Hz : décalage établi {offset:F4} m au lieu de {expected:F4} m");
            Require(peak > expected * 1.02f, $"{hz} Hz : dépassement {peak / expected - 1f:P1}");
        }
        Require(MathF.Abs(atHalfSecond[0] - atHalfSecond[2]) < .01f * MathF.Abs(atHalfSecond[2]) &&
            MathF.Abs(atHalfSecond[1] - atHalfSecond[2]) < .01f * MathF.Abs(atHalfSecond[2]),
            $"réponse dépendante du pas : {atHalfSecond[0]:F4} / {atHalfSecond[1]:F4} / {atHalfSecond[2]:F4} m à 0,5 s");
    }

    /// <summary>Choc brutal : la masse reste dans les parois et l'impulsion transmise est exactement la variation de quantité de mouvement.</summary>
    public static void WallsAndMomentum()
    {
        FuelSloshModel model = new();
        const float dt = 1f / 1000f;
        float limit = Tank.LengthMeters * FuelSloshSpecs.TravelFraction;
        Vector2 impulse = default;
        float maxOffset = 0f;
        for (int i = 0; i < 3000; i++)
        {
            Vector3 drive = i < 300 ? new(60f, -40f, 0f) : i < 700 ? new(-60f, 40f, 0f) : default;
            model.Observe(drive, default, default, Vector3.UnitZ, Arm, 9.80665f);
            model.Step(Tank, Capacity, 43f, Arm, dt, out Vector3 force, out _);
            impulse += new Vector2(force.X, force.Y) * dt;
            maxOffset = MathF.Max(maxOffset, MathF.Abs(model.OffsetMeters.X));
            Require(MathF.Abs(model.OffsetMeters.X) <= limit + 1e-6f && MathF.Abs(model.OffsetMeters.Y) <= Tank.WidthMeters * FuelSloshSpecs.TravelFraction + 1e-6f,
                $"la masse sort des parois au pas {i} : {model.OffsetMeters}");
        }
        float mass = FuelSloshModel.MobileMassKg(Tank, Capacity, 43f);
        Require(MathF.Abs(maxOffset - limit) < 1e-6f, "le choc doit atteindre la paroi");
        // La masse repart au repos : l'impulsion totale reçue par la caisse est nulle (la vitesse finale est nulle, l'initiale aussi).
        Require(impulse.Length() < 1e-3f * mass * 3f, $"impulsion résiduelle {impulse} N·s");
    }

    private static VehicleSpecs WithSlosh(VehicleSpecs specs, bool enabled)
    {
        specs.Fuel = specs.Fuel! with { Slosh = enabled ? specs.Fuel.Slosh : null };
        return specs;
    }

    private static void Maneuver(VehicleSpecs specs, out float[] yaw)
    {
        VehicleSimulator car = new(new SimulationSetup(specs, Flat));
        AeroScenarios.Seed(car, specs, AeroScenarios.Spawn(specs), new(45f, 0f, 0f));
        yaw = new float[3000];
        for (int i = 0; i < 3000; i++)
        {
            float steering = i < 500 ? 0f : i < 1700 ? .025f * specs.SteeringRatio : -.025f * specs.SteeringRatio;
            car.Step(1f / 1000f, new DriverInputs { SteeringWheelAngleRad = steering, Throttle = i < 500 ? .4f : .2f, Brake = i >= 2300 ? .2f : 0f }, AeroWake.CleanAir);
            yaw[i] = AeroScenarios.Spin(car).Z;
        }
    }

    /// <summary>Dans la voiture : l'effet existe, reste modeste (moins de 3 % du lacet), est nul au bit réservoir plein.</summary>
    public static void InCar(VehicleSpecs specs, string name)
    {
        VehicleSpecs with = WithSlosh(specs, true), without = WithSlosh(specs, false);
        Maneuver(without, out float[] reference);
        Maneuver(with, out float[] sloshed);
        float peak = reference.Max(MathF.Abs), difference = 0f;
        for (int i = 0; i < reference.Length; i++) difference = MathF.Max(difference, MathF.Abs(reference[i] - sloshed[i]));
        Console.WriteLine($"  {name} : écart de lacet maximal {difference * 1000f:F2} mrad/s sur {peak:F3} rad/s ({difference / peak:P3})");
        Require(difference > .002f * peak, $"{name} : l'effet doit exister (écart {difference:E2} rad/s sur {peak:F3})");
        Require(difference < .03f * peak, $"{name} : l'effet doit rester modeste : {difference / peak:P2} du lacet");
    }

    /// <summary>Réservoir plein ou vide : le résultat est identique au bit avec ou sans le bloc <c>slosh</c>.</summary>
    public static void FullTankIsNeutral(string id, bool full)
    {
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(TestPaths.VehicleManifest(id)).Physics;
        float fuelKg = full ? configuration.FuelCapacityKg : 0f;
        VehicleSpecs specs = configuration.ToVehicleSpecs(fuelKg);
        VehicleSpecs a = WithSlosh(specs, true), b = WithSlosh(specs, false);
        Maneuver(b, out float[] without);
        Maneuver(a, out float[] with);
        for (int i = 0; i < with.Length; i++)
            Require(BitConverter.SingleToInt32Bits(with[i]) == BitConverter.SingleToInt32Bits(without[i]), $"lacet différent au pas {i} avec le réservoir à {fuelKg} kg");
    }

    /// <summary>L'état de la masse mobile est dans l'instantané : restauré, il redonne les mêmes états au bit près.</summary>
    public static void Snapshot(VehicleSpecs specs)
    {
        VehicleSimulator car = new(new SimulationSetup(specs, Flat));
        AeroScenarios.Seed(car, specs, AeroScenarios.Spawn(specs), new(45f, 0f, 0f));
        DriverInputs turn = new() { SteeringWheelAngleRad = .025f * specs.SteeringRatio, Throttle = .3f };
        for (int i = 0; i < 700; i++) car.Step(1f / 1000f, turn, AeroWake.CleanAir);
        byte[] state = new byte[car.StateSizeBytes];
        car.SaveState(state);
        float[] reference = new float[400];
        for (int i = 0; i < reference.Length; i++) { car.Step(1f / 1000f, turn, AeroWake.CleanAir); reference[i] = AeroScenarios.Spin(car).Z; }
        car.LoadState(state);
        for (int i = 0; i < reference.Length; i++)
        {
            car.Step(1f / 1000f, turn, AeroWake.CleanAir);
            Require(BitConverter.SingleToInt32Bits(AeroScenarios.Spin(car).Z) == BitConverter.SingleToInt32Bits(reference[i]), $"lacet différent au pas {i} après restauration");
        }
    }

    /// <summary>Trois voitures déclarent le bloc ; l'IndyCar non (effet mesuré 0,03 % du lacet, sous tout seuil perceptible).</summary>
    public static void Manifests(Func<string, VehicleSpecs> specs)
    {
        foreach (string id in new[] { "2024_porsche_992_gt3_r", "mercedes_amg_gt3", "porsche_992_gt3_cup" })
        {
            FuelSloshSpecs slosh = specs(id).Fuel!.Slosh ?? throw new InvalidOperationException($"{id} : bloc fuel.slosh absent");
            Require(slosh.MobileFractionAtHalf is > 0f and <= .15f, $"{id} : fraction mobile {slosh.MobileFractionAtHalf} (modeste attendu)");
            Require(slosh.DampingRatio >= .7f, $"{id} : amortissement {slosh.DampingRatio} (mousse et cloisons : fort attendu)");
        }
        Require(specs("indycar_2026_road").Fuel!.Slosh is null, "indycar_2026_road : bloc fuel.slosh inattendu");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
