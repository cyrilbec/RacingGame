using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Simulation;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Plan 28, prompt 01 : scénarios de l'autobloquant à rampes (contrat-rampes.md). Ils échouent tant que les prompts 02 et 03 ne sont pas faits.</summary>
internal static class RampLsdScenarios
{
    private const float Dt = 1f / 400f;
    private const float Eps = 1e-5f;
    private static readonly FlatTrack Flat = new(SurfaceType.TarmacDry);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_wheelAngularSpeed")]
    private static extern ref float[] Wheels(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_orientation")]
    private static extern ref Quaternion Orientation(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_position")]
    private static extern ref Vector3 Position(VehicleSimulator simulator);

    public static void Formula()
    {
        // (μ, n, r_f, r_r, θ, L attendu)
        (float Mu, int N, float Rf, float Rr, float Theta, float Expected)[] table =
        [
            (.1f, 4, .05f, .04f, 45f, .5f),
            (.1f, 4, .05f, .04f, 60f, .28867513f),
            (.2f, 8, .06f, .04f, 30f, 1f),
        ];
        foreach (var row in table)
        {
            RampLimitedSlipSpecs specs = RampLimitedSlipSpecs.Create(0f, row.Theta, row.Theta, row.N, row.Mu, row.Rf, row.Rr);
            Near(specs.PowerLockFraction, row.Expected, $"fraction de blocage en traction (θ {row.Theta}°)");
            Near(specs.CoastLockFraction, row.Expected, $"fraction de blocage en frein (θ {row.Theta}°)");
        }

        RampLimitedSlipSpecs preload = RampLimitedSlipSpecs.Create(60f, 45f, 60f, 4, .1f, .05f, .04f);
        Near(RampLimitedSlip.Limit(in preload, driving: true, 1000f), 280f, "limite en traction à 1 000 N·m");
        Near(RampLimitedSlip.Limit(in preload, driving: false, 1000f), 174.337565f, "limite en frein à 1 000 N·m");
        Near(RampLimitedSlip.Limit(in preload, driving: true, 0f), 30f, "limite à couple nul");
        Near(RampLimitedSlip.Limit(in preload, driving: false, -1000f), 174.337565f, "limite insensible au signe du couple");
        Console.WriteLine("  Autobloquant à rampes : 3 fractions de référence, limites 280 / 174,34 / 30 N·m.");
    }

    public static void Manifest(string porscheManifest)
    {
        JsonObject valid = Variant(porscheManifest, _ => { });
        RampLimitedSlipSpecs? loaded = LoadVariant(valid).ToVehicleSpecs().RearDifferential.RampLsd;
        Require(loaded is { } l && l.PreloadNm == 60f && l.PowerLockFraction > 0f && l.CoastLockFraction > 0f,
            "le manifeste avec rampLsd doit se charger et alimenter ActiveDiffConfig.RampLsd");

        RejectsWith("rampLsd sur differentials.center", "center", root =>
            Differentials(root)["center"] = new JsonObject { ["rampLsd"] = RampBlock() });
        foreach (string field in new[] { "preloadNm", "accelerationLockPercent", "decelerationLockPercent", "axleSpeedDifferenceSensitivity" })
            RejectsWith($"rampLsd avec {field}", "rear", root =>
            {
                JsonObject rear = (JsonObject)Differentials(root)["rear"]!;
                rear["rampLsd"] = RampBlock();
                rear[field] = 10;
            });
        foreach ((string field, double value) in new[]
        {
            ("powerRampDeg", 9.0), ("powerRampDeg", 90.0), ("coastRampDeg", 9.0), ("coastRampDeg", 90.0), ("frictionFaces", 0.0),
            ("frictionFaces", 21.0), ("frictionCoefficient", .009), ("frictionCoefficient", .31), ("frictionRadiusMeters", .209),
            ("rampRadiusMeters", .009), ("preloadNm", -1.0),
        })
            RejectsWith($"borne violée {field} = {value}", "rampLsd", root =>
            {
                JsonObject block = RampBlock();
                block[field] = value;
                ((JsonObject)Differentials(root)["rear"]!)["rampLsd"] = block;
            });

        string path = Path.Combine(Path.GetTempPath(), $"rg-rampes-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, valid.ToJsonString());
            ProcessStartInfo info = new("python", ["-I", "tools/content/validate_vehicle_schema.py", path])
            {
                RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = RepositoryRoot(),
            };
            using Process process = Process.Start(info)!;
            string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit();
            Require(process.ExitCode == 0, $"validate_vehicle_schema.py doit accepter le bloc rampLsd : {output.Trim()}");
        }
        finally { File.Delete(path); }
        Console.WriteLine("  Manifeste rampLsd : chargement, 5 refus croisés et bornes, schéma JSON accepté.");

        void RejectsWith(string label, string pathFragment, Action<JsonObject> edit)
        {
            JsonObject root = Variant(porscheManifest, _ => { });
            edit(root);
            try { LoadVariant(root); }
            catch (InvalidDataException ex) when (ex.Message.Contains(pathFragment, StringComparison.OrdinalIgnoreCase)) { return; }
            catch (InvalidDataException ex) { throw new InvalidOperationException($"{label} : refus sans chemin JSON ({ex.Message})"); }
            throw new InvalidOperationException($"{label} : le chargement aurait dû être refusé");
        }
    }

    public static void SlowCornerUnderPower(string porscheManifest)
    {
        // Contrat : L = μ·n·r_f / (r_r·tan θ) avec μ 0,1, n 4, r_f 0,05, r_r 0,04 ; L = 0,8 et L = 0,1.
        (float low, float lowDrift) = Circle(Angle(.1f));
        (float high, float highDrift) = Circle(Angle(.8f));
        Require(high <= .7f * low,
            $"L = 0,8 doit réduire l'écart moyen des roues arrière d'au moins 30 % ({high:F3} contre {low:F3} rad/s)");
        Require(lowDrift <= 5f && highDrift <= 5f,
            $"la voiture doit rester sur le cercle à ±5 m (écarts {lowDrift:F2} m pour L 0,1, {highDrift:F2} m pour L 0,8)");
        Console.WriteLine($"  Virage de 30 m en traction : |ω_RL − ω_RR| moyen {low:F3} → {high:F3} rad/s ({1f - high / low:P0}), " +
            $"écart au cercle {lowDrift:F2} / {highDrift:F2} m.");

        static float Angle(float fraction) => (float)(Math.Atan(.1 * 4 * .05 / (.04 * fraction)) * 180.0 / Math.PI);

        (float MeanDifference, float MaxDrift) Circle(float rampDeg)
        {
            const float radius = 30f;
            JsonObject root = Variant(porscheManifest, rear =>
            {
                rear["rampLsd"] = new JsonObject
                {
                    ["preloadNm"] = 20, ["powerRampDeg"] = rampDeg, ["coastRampDeg"] = rampDeg, ["frictionFaces"] = 4,
                    ["frictionCoefficient"] = .1, ["frictionRadiusMeters"] = .05, ["rampRadiusMeters"] = .04,
                };
            });
            VehicleSpecs specs = LoadVariant(root).ToVehicleSpecs();
            VehicleSimulator car = new(new SimulationSetup(specs, Flat));
            float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
                specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
            Vector3 centre = new(0f, radius, 0f);
            float speed = 8f;
            car.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity, 2));
            Array.Fill(Wheels(car), speed / specs.WheelRadiusMeters);
            SetVelocity(car, new Vector3(speed, 0f, 0f));

            float feedForward = MathF.Atan(specs.WheelbaseMeters / radius) * specs.SteeringRatio;
            double sum = 0; int count = 0; float maxDrift = 0f;
            for (int i = 0; i < 20 * 400; i++)
            {
                Vector3 offset = Position(car) - centre;
                float drift = MathF.Sqrt(offset.X * offset.X + offset.Y * offset.Y) - radius;
                // Pilote : accélérateur 0,6 imposé, vitesse plafonnée à 14 m/s par le frein (sinon la voiture accélère au-delà de la limite latérale du cercle de 30 m et en sort) ; cap visé = tangente au cercle (virage à gauche, centre en +Y) corrigée de l'écart radial, comme le cercle des scénarios FFB.
                Vector3 heading = Vector3.Transform(Vector3.UnitX, Orientation(car));
                float yaw = MathF.Atan2(heading.Y, heading.X);
                float desired = MathF.Atan2(offset.Y, offset.X) + MathF.PI * .5f + MathF.Atan(drift / 8f);
                float headingError = MathF.IEEERemainder(desired - yaw, MathF.Tau);
                DriverInputs inputs = new()
                {
                    SteeringWheelAngleRad = (feedForward / specs.SteeringRatio + .65f * headingError) * specs.SteeringRatio,
                    Throttle = .6f, RequestedGear = 2,
                    Brake = Math.Clamp((Velocity(car).Length() - 14f) * .3f, 0f, 1f),
                };
                car.Step(Dt, inputs);
                if (i >= 5 * 400)
                {
                    float[] wheels = Wheels(car);
                    sum += MathF.Abs(wheels[2] - wheels[3]);
                    count++;
                    maxDrift = MathF.Max(maxDrift, MathF.Abs(drift));
                }
            }
            return ((float)(sum / count), maxDrift);
        }
    }

    // ---- aides -------------------------------------------------------------------------------------------------------------

    private static JsonObject RampBlock() => new()
    {
        ["preloadNm"] = 60, ["powerRampDeg"] = 45, ["coastRampDeg"] = 60, ["frictionFaces"] = 4,
        ["frictionCoefficient"] = .1, ["frictionRadiusMeters"] = .05, ["rampRadiusMeters"] = .04,
    };

    private static JsonObject Differentials(JsonObject root) => (JsonObject)root["physics"]!["differentials"]!;

    /// <summary>Copie du manifeste de référence dont le différentiel arrière est remplacé par <c>rampLsd</c> (60 N·m, 45°/60°) puis ajusté (les quatre champs de l'ancien modèle sont retirés).</summary>
    private static JsonObject Variant(string manifest, Action<JsonObject> editRear)
    {
        JsonObject root = (JsonObject)JsonNode.Parse(File.ReadAllText(manifest))!;
        JsonObject rear = (JsonObject)Differentials(root)["rear"]!;
        foreach (string legacy in new[] { "preloadNm", "accelerationLockPercent", "decelerationLockPercent", "axleSpeedDifferenceSensitivity" })
            rear.Remove(legacy);
        rear["rampLsd"] = RampBlock();
        editRear(rear);
        return root;
    }

    private static VehicleConfiguration LoadVariant(JsonObject root)
    {
        string path = Path.Combine(Path.GetTempPath(), $"rg-rampes-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, root.ToJsonString());
            return VehicleConfigLoader.LoadPackage(path).Physics;
        }
        finally { File.Delete(path); }
    }

    private static void SetVelocity(VehicleSimulator car, Vector3 velocity) => Velocity(car) = velocity;

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_velocity")]
    private static extern ref Vector3 Velocity(VehicleSimulator simulator);

    private static string RepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null && !File.Exists(Path.Combine(directory, "tools", "content", "validate_vehicle_schema.py")))
            directory = Path.GetDirectoryName(directory);
        return directory ?? throw new DirectoryNotFoundException("racine du dépôt introuvable");
    }

    private static void Near(float actual, float expected, string label) =>
        Require(MathF.Abs(actual - expected) <= Eps * MathF.Max(1f, MathF.Abs(expected)), $"{label} : {actual:R} au lieu de {expected:R}");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
