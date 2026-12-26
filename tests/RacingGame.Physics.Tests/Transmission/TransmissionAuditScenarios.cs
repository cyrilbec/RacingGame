using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using RacingGame.Physics.Components.Drivetrain;
using RacingGame.Physics.Components.Steering;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Tests;

/// <summary>Corrections d'audit de la transmission et de la direction : différentiels, boîte, turbo, assistance de direction.</summary>
internal static class TransmissionAuditScenarios
{
    private const float Dt = 1f / 400f;
    private static readonly FlatTrack Flat = new(SurfaceType.TarmacDry);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_wheelAngularSpeed")]
    private static extern ref float[] Wheels(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_velocity")]
    private static extern ref Vector3 Velocity(VehicleSimulator simulator);

    /// <summary>Embrayage sans rampes : couple de blocage (gauche moins droite) = précharge + terme de rampe, la moitié par côté. Visco-coupleur : c·Δω sans plafond.</summary>
    public static void Differentials()
    {
        // Δω grand : la limite de transfert est active (pas la protection anti-inversion).
        ActiveDiffConfig clutch = new(60f, 100f, 100f, 1f, 1f, 0f, 1f);
        float left = DifferentialModel.AxleLeftTorque(in clutch, true, 1000f, 50f, 10f, 0.001f);
        // Verrou = 60 + 1000 · 1 · 0,3 = 360 N·m, soit 180 N·m par côté : gauche 500 - 180, droite 500 + 180.
        Near(left, 320f, "embrayage sans rampes, gauche");
        Near(1000f - left - left, 360f, "embrayage sans rampes, couple de blocage (droite moins gauche)");
        ActiveDiffConfig tuned = clutch with { ClutchRampLockFraction = 0.5f };
        Near(DifferentialModel.AxleLeftTorque(in tuned, true, 1000f, 50f, 10f, 0.001f), 500f - 0.5f * (60f + 500f), "fraction de rampe lue de la spécification");

        // Visco-coupleur c = 1 000 N·m par rad/s, Δω = 1 rad/s, couple d'entrée 1 000 N·m : transfert de 1 000 N·m (l'ancien plafond donnait 400).
        ActiveDiffConfig center = new(0f, 0f, 0f, 0f, 0f, 0f, 0f);
        CenterDriverInputs none = new(0f, 0f, 0f, 1f);
        float front = DifferentialModel.CenterFrontTorque(in center, 1000f, in none, 1000f, 11f, 10f, 10f, 0.001f);
        Near(front, 500f - 1000f, "visco-coupleur : c·Δω sans plafond à 40 % du couple d'entrée");
        float small = DifferentialModel.CenterFrontTorque(in center, 1000f, in none, 1000f, 10.1f, 10f, 10f, 0.001f);
        Near(small, 500f - 100f, "visco-coupleur : c·Δω à faible écart");
        // Anti-inversion conservée : un petit écart ne s'inverse pas en un pas (I·Δω/2dt = 10·0,0001/0,002 = 0,5 N·m).
        float guarded = DifferentialModel.CenterFrontTorque(in center, 1000f, in none, 1000f, 10.0001f, 10f, 10f, 0.001f);
        Near(guarded, 500f - 0.5f, "visco-coupleur : limite anti-inversion conservée");

        ActiveDiffConfig defaults = new(0f, 0f, 0f, 0f, 0f, 0f, 0f);
        Require(defaults.ClutchRampLockFraction == 0.3f && defaults.CenterLockFraction == 0.25f && defaults.CenterSpeedGain == 0.03f &&
            defaults.CenterSpeedCorrectionMax == 0.2f, "valeurs par défaut des constantes de différentiel");
        Console.WriteLine("  Différentiels : blocage 320 / 360 N·m (précharge comptée une fois), visco-coupleur c·Δω sans plafond de 40 %.");
    }

    /// <summary>Constantes de pilotage lues du manifeste, défauts attendus, bornes refusées, schéma accepté.</summary>
    public static void Tuning(string porscheManifest)
    {
        GearShiftTuning gear = new();
        Require(gear.RecoveryExcessOnsetRpm == 180f && gear.RecoveryExcessSpanRpm == 720f && gear.RecoveryExcessReduction == 0.84f &&
            gear.RecoveryExcessTimeoutSeconds == 0.33f && gear.BlipSettleSeconds == 0.25f && gear.BlipTargetMarginRpm == 150f &&
            gear.BlipSpanRpm == 800f && gear.BlipMatchToleranceRpm == 200f && gear.BlipOpenSeconds == 0.05f && gear.BlipCloseSeconds == 0.012f &&
            gear.ClutchCloseSeconds == 0f && gear.ClutchOpenSeconds == 0.004f && gear.DogEngageSeconds == 0f && gear.MatchToleranceBaseRpm == 200f && gear.MatchToleranceFraction == 0.13f &&
            gear.SynchronizerTorqueLimitNm == 70f && gear.BlipTargetMarginFraction == 0f && gear.BlipMatchToleranceFraction == 0f &&
            gear.BlipSensorSeconds == 0f && gear.BlipRetardFraction == 0f && gear.BlipRetardOnsetFraction == 0.5f, "défauts de la boîte");
        TurboTuning turbo = new();
        Require(turbo.RestrictorReferenceDiameterMm == 34f && turbo.RestrictorLossCeiling == 0.65f &&
            turbo.RestrictorOnsetFullBoostRatio == 1.35f && turbo.BoostLoadExponent == 0.75f, "défauts du turbo");

        VehicleSpecs plain = Load(Edit(porscheManifest, _ => { })).ToVehicleSpecs();
        Require(plain.GearChange is { } plainGear && plainGear.Tune.Equals(new GearShiftTuning()), "sans bloc tuning, la boîte garde les défauts");
        Require(plain.FrontDifferential.ClutchRampLockFraction == 0.3f && plain.CenterDifferential.CenterLockFraction == 0.25f, "sans clé, les différentiels gardent les défauts");

        JsonObject root = Edit(porscheManifest, r =>
        {
            Gearbox(r)["shiftDynamics"]!["tuning"] = new JsonObject
            {
                ["recoveryExcessOnsetRpm"] = 150, ["recoveryExcessSpanRpm"] = 800, ["recoveryExcessReduction"] = 0.7,
                ["recoveryExcessTimeoutSeconds"] = 0.4, ["blipSettleSeconds"] = 0.2, ["blipTargetMarginRpm"] = 60, ["blipSpanRpm"] = 500,
                ["blipMatchToleranceRpm"] = 120, ["blipOpenSeconds"] = 0.03, ["blipCloseSeconds"] = 0.02,
                ["clutchCloseSeconds"] = 0.04, ["clutchOpenSeconds"] = 0.01, ["dogEngageSeconds"] = 0.02,
                ["matchToleranceBaseRpm"] = 250, ["matchToleranceFraction"] = 0.1, ["synchronizerTorqueLimitNm"] = 90,
                ["blipTargetMarginFraction"] = 0.02, ["blipMatchToleranceFraction"] = 0.03, ["blipSensorSeconds"] = 0.015,
                ["blipRetardFraction"] = 0.4, ["blipRetardOnsetFraction"] = 0.7,
            };
            ((JsonObject)r["physics"]!["engine"]!)["turbo"] = new JsonObject
            {
                ["tuning"] = new JsonObject
                {
                    ["restrictorReferenceDiameterMm"] = 30, ["restrictorLossCeiling"] = 0.5, ["restrictorOnsetFullBoostRatio"] = 1.2, ["boostLoadExponent"] = 0.9,
                },
            };
            JsonObject diffs = (JsonObject)r["physics"]!["differentials"]!;
            diffs["front"] = new JsonObject { ["clutchRampLockFraction"] = 0.4 };
            diffs["center"] = new JsonObject { ["centerLockFraction"] = 0.35, ["centerSpeedGain"] = 0.05, ["centerSpeedCorrectionMax"] = 0.3 };
        });
        VehicleSpecs specs = Load(root).ToVehicleSpecs();
        GearShiftTuning g = specs.GearChange!.Value.Tune;
        Require(g.RecoveryExcessOnsetRpm == 150f && g.RecoveryExcessSpanRpm == 800f && g.RecoveryExcessReduction == 0.7f &&
            g.RecoveryExcessTimeoutSeconds == 0.4f && g.BlipSettleSeconds == 0.2f && g.BlipTargetMarginRpm == 60f && g.BlipSpanRpm == 500f &&
            g.BlipMatchToleranceRpm == 120f && g.BlipOpenSeconds == 0.03f && g.BlipCloseSeconds == 0.02f &&
            g.ClutchCloseSeconds == 0.04f && g.ClutchOpenSeconds == 0.01f && g.DogEngageSeconds == 0.02f &&
            g.MatchToleranceBaseRpm == 250f && g.MatchToleranceFraction == 0.1f && g.SynchronizerTorqueLimitNm == 90f && g.BlipTargetMarginFraction == 0.02f && g.BlipMatchToleranceFraction == 0.03f &&
            g.BlipSensorSeconds == 0.015f && g.BlipRetardFraction == 0.4f && g.BlipRetardOnsetFraction == 0.7f, "tuning de la boîte lu du manifeste");
        TurboTuning t = specs.Turbo.Tune;
        Require(t.RestrictorReferenceDiameterMm == 30f && t.RestrictorLossCeiling == 0.5f && t.RestrictorOnsetFullBoostRatio == 1.2f &&
            t.BoostLoadExponent == 0.9f, "tuning du turbo lu du manifeste");
        Require(specs.FrontDifferential.ClutchRampLockFraction == 0.4f && specs.FrontDifferential.CenterLockFraction == 0.25f, "fraction de rampe de l'essieu avant lue, les autres gardent leur défaut");
        Require(specs.CenterDifferential.CenterLockFraction == 0.35f && specs.CenterDifferential.CenterSpeedGain == 0.05f &&
            specs.CenterDifferential.CenterSpeedCorrectionMax == 0.3f, "constantes du différentiel central lues");

        foreach ((string label, Action<JsonObject> edit) in new (string, Action<JsonObject>)[]
        {
            ("boîte : réduction > 1", r => Gearbox(r)["shiftDynamics"]!["tuning"] = new JsonObject { ["recoveryExcessReduction"] = 1.5 }),
            ("turbo : exposant nul", r => ((JsonObject)r["physics"]!["engine"]!)["turbo"] = new JsonObject { ["tuning"] = new JsonObject { ["boostLoadExponent"] = 0 } }),
            ("différentiel : fraction négative", r => ((JsonObject)r["physics"]!["differentials"]!)["front"] = new JsonObject { ["clutchRampLockFraction"] = -0.1 }),
        })
        {
            bool refused = false;
            try { Load(Edit(porscheManifest, edit)).ToVehicleSpecs(); }
            catch (InvalidDataException) { refused = true; }
            Require(refused, $"{label} doit être refusé");
        }
        Console.WriteLine("  Constantes de pilotage : défauts attendus, lecture du manifeste (boîte, turbo, différentiels), 3 refus.");
    }

    /// <summary>Le régime de route à l'engagement utilise le rayon des roues motrices (avant en traction), pas toujours le rayon arrière.</summary>
    public static void GearboxDrivenRadius(string porscheManifest)
    {
        VehicleSpecs specs = Load(Edit(porscheManifest, _ => { })).ToVehicleSpecs();
        float rear = specs.WheelRadiusMeters;
        specs.Drivetrain = Drivetrain.Fwd;
        specs.FrontWheelRadiusMeters = 2f * rear;
        Near(specs.DrivenWheelRadiusMeters, 2f * rear, "rayon moteur en traction");
        specs.Drivetrain = Drivetrain.Rwd;
        Near(specs.DrivenWheelRadiusMeters, rear, "rayon moteur en propulsion");
        specs.Drivetrain = Drivetrain.Awd;
        Near(specs.DrivenWheelRadiusMeters, 2f / (1f / rear + 1f / (2f * rear)), "rayon moteur en quatre roues motrices");
        specs.Drivetrain = Drivetrain.Fwd;

        float cut = 8000f;
        float ratio = GearboxModel.GearRatio(in specs, 2) * specs.FinalDriveRatio;
        // Au rayon arrière le régime de route vaut 1,5 fois la coupure ; au rayon avant (double), 0,75 fois.
        float speed = 1.5f * cut * rear / (PowertrainModel.RpmPerRadPerSecond * ratio);
        GearboxModel gearbox = new();
        gearbox.Configure(in specs);
        gearbox.Reset(1);
        GearboxInputs inputs = new(2, false, false, 0f, 5000f, cut, new Vector3(speed, 0f, 0f), Quaternion.Identity);
        gearbox.Update(in specs, in inputs, 0f, Dt);
        GearChangeTelemetry read = gearbox.Read(2);
        Require(read.Refusal == GearEngagementRefusal.None && gearbox.ShiftPhase != GearShiftPhase.Idle,
            $"traction à grands pneus avant : rapport accepté à 0,75 fois la coupure (refus {read.Refusal}, phase {gearbox.ShiftPhase})");
        Console.WriteLine("  Boîte : régime de route au rayon des roues motrices (traction, rayon avant double : rapport accepté).");
    }

    /// <summary>Assistance de direction : T_barre + A(T_barre) = T_colonne, le couple publié est T_barre ; sans bloc, T_barre = T_colonne.</summary>
    public static void SteeringAssist(string porscheManifest)
    {
        const double knee = 8, low = .6, high = .2;
        // La GT3 R livrée porte désormais une assistance : le témoin sans assistance la retire.
        VehicleSpecs plainSpecs = Load(Edit(porscheManifest, r => ((JsonObject)r["physics"]!["steering"]!).Remove("assist"))).ToVehicleSpecs();
        VehicleSpecs assistedSpecs = Load(Edit(porscheManifest, r => ((JsonObject)r["physics"]!["steering"]!)["assist"] =
            new JsonObject { ["kneeNm"] = knee, ["lowSlope"] = low, ["highSlope"] = high })).ToVehicleSpecs();
        Require(plainSpecs.Steering!.Value.Assist is null && assistedSpecs.Steering!.Value.Assist is { } a &&
            a.KneeNm == 8f && a.LowSlope == .6f && a.HighSlope == .2f, "le bloc assist se charge, son absence donne une direction sans assistance");

        VehicleSimulator plain = Drive(plainSpecs, out float column, out float plainLateral);
        VehicleSimulator assisted = Drive(assistedSpecs, out float bar, out float assistedLateral);
        Require(MathF.Abs(column) > 2f, $"le couple colonne de l'essai doit être mesurable ({column:F2} N·m)");
        double assistTorque = SteeringDynamics.Assist(bar, knee, low, high);
        Require(Math.Abs(bar + assistTorque - column) <= 1e-3,
            $"T_barre + A(T_barre) = T_colonne : {bar:F4} + {assistTorque:F4} contre {column:F4}");
        Require(Math.Abs(bar) < Math.Abs(column) && Math.Sign(bar) == Math.Sign(column), $"le couple publié {bar:F3} est inférieur au couple colonne {column:F3}");
        Require(Math.Abs(assistedLateral) < Math.Abs(plainLateral), "la partition latérale suit le couple publié");
        GC.KeepAlive(plain); GC.KeepAlive(assisted);
        Console.WriteLine($"  Assistance de direction : T_colonne {column:F3} N·m → T_barre {bar:F3} N·m (assistance {assistTorque:F3} N·m).");

        bool refused = false;
        try { Load(Edit(porscheManifest, r => ((JsonObject)r["physics"]!["steering"]!)["assist"] = new JsonObject { ["kneeNm"] = 8, ["lowSlope"] = -1, ["highSlope"] = .2 })).ToVehicleSpecs(); }
        catch (InvalidDataException) { refused = true; }
        Require(refused, "une pente d'assistance négative doit être refusée");

        static VehicleSimulator Drive(VehicleSpecs specs, out float torque, out float lateral)
        {
            VehicleSimulator car = new(new SimulationSetup(specs, Flat));
            float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
                specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
            car.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity, 2));
            Array.Fill(Wheels(car), 25f / specs.WheelRadiusMeters);
            Velocity(car) = new Vector3(25f, 0f, 0f);
            DriverInputs inputs = new() { SteeringWheelAngleRad = .6f, Throttle = .3f, RequestedGear = 3 };
            VehicleFrame frame = default;
            for (int i = 0; i < 400; i++) frame = car.Step(Dt, inputs);
            ForceFeedbackOutput output = frame.ForceFeedback.GetValueOrDefault();
            torque = output.SteeringWheelTorqueNm;
            lateral = output.LateralNm;
            return car;
        }
    }

    private static JsonObject Gearbox(JsonObject root) => (JsonObject)root["physics"]!["gearbox"]!;

    private static JsonObject Edit(string manifest, Action<JsonObject> edit)
    {
        JsonObject root = (JsonObject)JsonNode.Parse(File.ReadAllText(manifest))!;
        edit(root);
        return root;
    }

    private static VehicleConfiguration Load(JsonObject root)
    {
        string path = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-audit-transmission-") + ".json");
        try
        {
            File.WriteAllText(path, root.ToJsonString());
            return VehicleConfigLoader.LoadPackage(path).Physics;
        }
        finally { File.Delete(path); }
    }

    private static void Near(float actual, float expected, string label) =>
        Require(MathF.Abs(actual - expected) <= 1e-3f * MathF.Max(1f, MathF.Abs(expected)), $"{label} : {actual:R} au lieu de {expected:R}");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
