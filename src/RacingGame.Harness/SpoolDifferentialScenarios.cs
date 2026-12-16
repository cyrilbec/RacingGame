using RacingGame.Physics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using RacingGame.Physics.Components.Drivetrain;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

/// <summary>Scénarios du pont bloqué témoin (plan 121, contrat-pont-bloque.md).</summary>
public static class SpoolDifferentialScenarios
{
    private const float Dt = 1f / 1000f;
    private const float Epsilon = 1e-3f;
    private static readonly FlatTrack Flat = new(SurfaceType.TarmacDry);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_wheelAngularSpeed")]
    private static extern ref float[] Wheels(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_orientation")]
    private static extern ref Quaternion Orientation(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_position")]
    private static extern ref Vector3 Position(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_velocity")]
    private static extern ref Vector3 Velocity(VehicleSimulator simulator);

    public static void Formula()
    {
        // (axleTorque, Δω, ΔR = R_gauche − R_droite, I, dt, gauche, droite)
        (float Torque, float Delta, float Resistance, float Inertia, float Dt, float Left, float Right, string Name)[] table =
        [
            (1000f, 0f, 0f, 1.35f, 0.001f, 500f, 500f, "A"),
            (1000f, 2f, 0f, 1.35f, 0.001f, -850f, 1850f, "B"),
            (-600f, -1.5f, 0f, 1.35f, 0.002f, 206.25f, -806.25f, "C"),
            (1000f, 2f, 30f, 1.35f, 0.001f, -835f, 1835f, "D"),
            (-600f, -1.5f, -40f, 1.35f, 0.002f, 186.25f, -786.25f, "E"),
        ];
        ActiveDiffConfig spool = new(0f, 0f, 0f, 0f, 0f, 0f, 0f, null, DifferentialKind.Spool);
        foreach (var row in table)
        {
            float left = SpoolDifferential.AxleLeftTorque(row.Torque, row.Delta, row.Resistance, row.Inertia, row.Dt);
            Near(left, row.Left, $"cas {row.Name} gauche");
            Near(row.Torque - left, row.Right, $"cas {row.Name} droite");
            float viaModel = DifferentialModel.AxleLeftTorque(in spool, row.Torque > 0f, row.Torque, row.Delta, row.Inertia, row.Dt, row.Resistance);
            Near(viaModel, row.Left, $"cas {row.Name} par DifferentialModel");
            if (row.Name != "A")
            {
                // Δω' = Δω + (T_G − R_G − T_D + R_D)·dt/I, un pas isolé avec la résistance des pneus.
                float residual = row.Delta + (left - (row.Torque - left) - row.Resistance) * row.Dt / row.Inertia;
                Require(MathF.Abs(residual) <= 1e-6f, $"cas {row.Name} : écart de vitesse résiduel {residual:R} rad/s");
            }
        }

        Random random = new(121);
        for (int i = 0; i < 1000; i++)
        {
            float torque = (float)(random.NextDouble() * 6000.0 - 3000.0);
            float delta = (float)(random.NextDouble() * 20.0 - 10.0);
            float dt = (float)(0.0005 + random.NextDouble() * 0.0035);
            float resistance = (float)(random.NextDouble() * 400.0 - 200.0);
            float left = SpoolDifferential.AxleLeftTorque(torque, delta, resistance, 1.35f, dt);
            float right = torque - left;
            Require(MathF.Abs(left + right - torque) <= Epsilon, $"tirage {i} : gauche + droite = {left + right:R} au lieu de {torque:R}");
            float residual = delta + (left - right - resistance) * dt / 1.35f;
            Require(MathF.Abs(residual) <= 1e-3f, $"tirage {i} : écart de vitesse résiduel {residual:R} rad/s");
        }
        Console.WriteLine("  Pont bloqué : cas A à E, conservation du couple et écart de vitesse nul après un pas (résistance des pneus comprise) sur 1 000 tirages.");
    }

    public static void Manifest(string referenceManifest)
    {
        JsonObject valid = Variant(referenceManifest, "spool");
        DifferentialKind kind = LoadVariant(valid).ToVehicleSpecs().RearDifferential.Kind;
        Require(kind == DifferentialKind.Spool, $"differentials.rear.kind = \"spool\" doit se charger (lu : {kind})");

        JsonObject unknown = Variant(referenceManifest, "locker");
        try { LoadVariant(unknown); }
        catch (Exception ex) when (ex.Message.Contains("kind", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("  Pont bloqué : kind \"spool\" chargé, valeur inconnue refusée avec le champ cité.");
            return;
        }
        catch (Exception ex) { throw new InvalidOperationException($"valeur inconnue refusée sans citer le champ kind ({ex.Message})"); }
        throw new InvalidOperationException("une valeur inconnue de differentials.rear.kind aurait dû être refusée");
    }

    public static void ConstantRadiusCorner(VehicleSpecs reference)
    {
        float open = Circle(reference, DifferentialKind.Clutch);
        float spool = Circle(reference, DifferentialKind.Spool);
        Require(open > 0.5f, $"le différentiel ouvert doit dépasser 0,5 rad/s d'écart ({open:F3} rad/s) : la manœuvre ne prouve rien");
        Require(spool <= 0.25f * open, $"le pont bloqué doit réduire l'écart à 25 % au plus ({spool:F3} contre {open:F3} rad/s)");
        Console.WriteLine($"  Pont bloqué, virage à rayon constant : max |ω_AR_gauche − ω_AR_droite| {open:F3} (ouvert) → {spool:F3} rad/s (bloqué).");
    }

    private static float Circle(VehicleSpecs reference, DifferentialKind kind)
    {
        const float radius = 30f;
        const float speed = 10f;
        VehicleSpecs specs = reference;
        specs.RearDifferential = new ActiveDiffConfig(0f, 0f, 0f, 0f, 0f, 0f, 0f, null, kind);
        VehicleSimulator car = new(new SimulationSetup(specs, Flat));
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        Vector3 centre = new(0f, radius, 0f);
        car.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity, 2));
        Array.Fill(Wheels(car), speed / specs.WheelRadiusMeters);
        Velocity(car) = new Vector3(speed, 0f, 0f);

        float feedForward = MathF.Atan(specs.WheelbaseMeters / radius) * specs.SteeringRatio;
        float maxDifference = 0f;
        for (int i = 0; i < 5 * 1000; i++)
        {
            Vector3 offset = Position(car) - centre;
            float drift = MathF.Sqrt(offset.X * offset.X + offset.Y * offset.Y) - radius;
            Vector3 heading = Vector3.Transform(Vector3.UnitX, Orientation(car));
            float yaw = MathF.Atan2(heading.Y, heading.X);
            float desired = MathF.Atan2(offset.Y, offset.X) + MathF.PI * .5f + MathF.Atan(drift / 8f);
            float headingError = MathF.IEEERemainder(desired - yaw, MathF.Tau);
            DriverInputs inputs = new()
            {
                SteeringWheelAngleRad = (feedForward / specs.SteeringRatio + .65f * headingError) * specs.SteeringRatio,
                Throttle = .3f, RequestedGear = 2,
                Brake = Math.Clamp((Velocity(car).Length() - speed) * .3f, 0f, 1f),
            };
            car.Step(Dt, inputs);
            if (i >= 2 * 1000)
            {
                float[] wheels = Wheels(car);
                maxDifference = MathF.Max(maxDifference, MathF.Abs(wheels[2] - wheels[3]));
            }
        }
        return maxDifference;
    }

    private static JsonObject Variant(string manifest, string kind)
    {
        JsonObject root = (JsonObject)JsonNode.Parse(File.ReadAllText(manifest))!;
        JsonObject rear = (JsonObject)root["physics"]!["differentials"]!["rear"]!;
        rear["kind"] = kind;
        return root;
    }

    private static VehicleConfiguration LoadVariant(JsonObject root)
    {
        string path = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-pont-bloque-") + ".json");
        try
        {
            File.WriteAllText(path, root.ToJsonString());
            return VehicleConfigLoader.LoadPackage(path).Physics;
        }
        finally { File.Delete(path); }
    }

    private static void Near(float actual, float expected, string label) =>
        Require(MathF.Abs(actual - expected) <= Epsilon, $"{label} : {actual:R} au lieu de {expected:R}");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
