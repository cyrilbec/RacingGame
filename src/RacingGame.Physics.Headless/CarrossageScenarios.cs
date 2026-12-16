using RacingGame.Harness;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Plan 120, prompt 08 : le carrossage (poussée et courbe de μ) vient du bloc <c>physicsModel</c> et agit sur les quatre voitures ;
/// les anciennes clés de <c>tires.frontModel</c> / <c>rearModel</c> sont refusées au chargement.</summary>
internal static class CarrossageScenarios
{
    private const int Hz = 400;
    private const float SpeedMps = 100f / 3.6f;
    private static readonly string[] CamberKeys = ["camberThrustPerRad", "camberOptimumRad", "camberCurvaturePerRad2"];
    private static readonly string[] MovedKeys = ["camberThrustPerRad", "camberGripOptimumRadians", "camberGripLossPerRad2"];

    private sealed record Sample(float FyLeft, float FyRight, float FzLeft, float FzRight, float CamberLeft, float CamberRight);

    public static void Verify(string packagesDirectory)
    {
        foreach (string folder in VehiclePackages.PackageFolders(packagesDirectory))
            Car(Path.Combine(folder, "vehicle.json"), Path.GetFileName(folder));
        Refused(Path.Combine(packagesDirectory, "2024_porsche_992_gt3_r", "vehicle.json"));
    }

    private static void Car(string manifest, string id)
    {
        Sample with = Measure(Specs(manifest, strip: false)), without = Measure(Specs(manifest, strip: true));
        float deltaWith = with.FyLeft - with.FyRight, deltaWithout = without.FyLeft - without.FyRight;
        float mean = (with.FzLeft + with.FzRight) * .5f, difference = deltaWith - deltaWithout;
        // Carrossage rentrant : CamberAngleRadians est positif haut vers l'extérieur (steering.camberRadians), γ_rentrant = −CamberAngleRadians.
        float expected = -(-with.CamberLeft * with.FzLeft + -with.CamberRight * with.FzRight) * ThrustOf(manifest);
        Console.WriteLine($"  {id} : ΔFy sans {F(deltaWithout)} N, avec {F(deltaWith)} N, écart {F(difference)} N (formule −Cγ ΣγFz = {F(expected)} N, Fz moyen {F(mean)} N) ; Fy gauche {F(without.FyLeft)} → {F(with.FyLeft)} N, droite {F(without.FyRight)} → {F(with.FyRight)} N");
        // γ est publié (CamberAngleRadians) : la formule fait foi. μ̄ ne l'est pas (pris à 1), d'où 20 % ; plancher de 0,1 % de Fz pour une voiture au carrossage nul (AMG).
        Require(MathF.Abs(difference - expected) <= MathF.Max(.2f * MathF.Abs(expected), .001f * mean),
            $"{id} : écart de ΔFy {F(difference)} N, formule {F(expected)} N (tolérance 20 %, μ̄ non publié)");
        if (MathF.Abs(expected) > .005f * mean)
            Require(with.FyLeft - without.FyLeft < 0f && with.FyRight - without.FyRight > 0f,
                $"{id} : un carrossage rentrant doit pousser chaque pneu vers l'intérieur de la voiture (gauche {F(with.FyLeft - without.FyLeft)} N, droite {F(with.FyRight - without.FyRight)} N)");
    }

    private static float ThrustOf(string manifest) =>
        (float)JsonNode.Parse(File.ReadAllText(manifest))!["physicsModel"]!["front"]![CamberKeys[0]]!.GetValue<double>();

    private static VehicleSpecs Specs(string manifest, bool strip)
    {
        JsonNode root = JsonNode.Parse(File.ReadAllText(manifest))!;
        if (strip)
            foreach (string axle in new[] { "front", "rear" })
                foreach (string key in CamberKeys)
                    root["physicsModel"]![axle]!.AsObject().Remove(key);
        VehicleSpecs specs = VehicleConfigLoader.LoadPackage(new MemoryStream(Encoding.UTF8.GetBytes(root.ToJsonString()))).Physics.ToVehicleSpecs();
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        return specs;
    }

    /// <summary>Ligne droite à 100 km/h sur sol sec, volant au centre : 2 s de stabilisation puis moyenne sur 1 s des efforts latéraux des roues avant.</summary>
    private static Sample Measure(VehicleSpecs specs)
    {
        VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, Hz);
        AbsModulatorScenarios.Drive(sim, specs, SpeedMps, Hz);
        float dt = 1f / Hz, cooldown = 0f;
        int gear = 1, maxGear = specs.ForwardGearRatios!.Length;
        float[] sum = new float[6];
        int n = 0;
        for (int i = 0; i < 3 * Hz; i++)
        {
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            cooldown = MathF.Max(0f, cooldown - dt);
            if (cooldown <= 0f)
            {
                if (gear < maxGear && s.EngineRpm > specs.EngineRedlineRpm * .97f) { gear++; cooldown = .3f; }
                else if (gear > 1 && s.EngineRpm < specs.EngineRedlineRpm * .56f) { gear--; cooldown = .3f; }
            }
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = gear, SteeringWheelAngleRad = 0f,
                Throttle = Math.Clamp(.3f + .3f * (SpeedMps - s.LinearVelocityMps.Length()), 0f, 1f),
            });
            sim.Step(dt);
            if (i < 2 * Hz) continue;
            PhysicsTelemetry t = sim.ReadTelemetry();
            sum[0] += t.FrontLeft.LateralForceNewtons; sum[1] += t.FrontRight.LateralForceNewtons;
            sum[2] += t.FrontLeft.NormalLoadNewtons; sum[3] += t.FrontRight.NormalLoadNewtons;
            sum[4] += t.FrontLeft.CamberAngleRadians; sum[5] += t.FrontRight.CamberAngleRadians;
            n++;
        }
        return new(sum[0] / n, sum[1] / n, sum[2] / n, sum[3] / n, sum[4] / n, sum[5] / n);
    }

    private static void Refused(string manifest)
    {
        foreach (string axle in new[] { "front", "rear" })
            foreach (string key in MovedKeys)
            {
                JsonNode root = JsonNode.Parse(File.ReadAllText(manifest))!;
                root["physics"]!["tires"]![axle + "Model"]![key] = 0.1;
                string expected = $"{axle}Model.{key} : déplacée dans physicsModel.{axle}";
                try { VehicleConfigLoader.LoadPackage(new MemoryStream(Encoding.UTF8.GetBytes(root.ToJsonString()))); }
                catch (InvalidDataException error)
                {
                    Require(error.Message.Contains(expected, StringComparison.Ordinal), $"clé {axle}Model.{key} refusée avec un autre message : {error.Message}");
                    continue;
                }
                throw new InvalidOperationException($"carrossage : tires.{axle}Model.{key} devrait être refusée au chargement");
            }
        Console.WriteLine($"  {MovedKeys.Length * 2} clés de tires.*Model déplacées : toutes refusées");
    }

    private static string F(float value) => value.ToString("F1", CultureInfo.InvariantCulture);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
