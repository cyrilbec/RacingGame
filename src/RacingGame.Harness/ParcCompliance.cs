using RacingGame.Physics;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Chassis;
using RacingGame.Physics.Components.Tires;

namespace RacingGame.Harness;

/// <summary>
/// Mesures du prompt 12 du plan 109 : compliance des silentblocs (K4 de C5, T4 de C4). Banc de roue seule : la mise à jour exacte
/// <see cref="MountComplianceDynamics"/> pilotée par l'effort du pas précédent, bouclée sur la carcasse <see cref="TangentDynamics.Step"/>
/// (gain et longueur de relaxation effectifs à deux vitesses de roulement, absence de double comptage). Solveur complet : le bloc
/// <c>physicsModel</c> d'un manifeste porte les coefficients, <c>δ</c> suit l'effort de contact du pas précédent, le miroir est respecté,
/// une compliance nulle laisse les bits inchangés et le pas n'alloue rien. Les références restent celles de <see cref="ParcAnalytique.K4"/>.
/// </summary>
public static class ParcCompliance
{
    private const double C = PhysiqueAnalytique.WheelCornering, Ct = 3.5e-6;
    private static readonly int[] RatesHz = [400, 1000, 2000];

    private static readonly string Axle = "{" +
        "\"brushStiffnessLongitudinalNPerM2\":7000000,\"brushStiffnessLateralNPerM2\":6900000,\"carcassLongitudinalStiffnessNPerM\":250000," +
        "\"carcassLateralStiffnessNPerM\":250000,\"carcassTorsionalStiffnessNmPerRad\":600,\"brakeMount\":\"outboard\"";

    public static void K4(string packagesDirectory)
    {
        PhysiqueAnalytique.Ecarts e = new("K4 (mesure)");
        Banc(e);
        Solveur(e, Path.Combine(packagesDirectory, "2024_porsche_992_gt3_r", "vehicle.json"));
        e.Verify();
    }

    // ---- banc de roue seule -------------------------------------------------------------------------------------------------

    private static void Banc(PhysiqueAnalytique.Ecarts e)
    {
        // Échelon d'effort de 4 000 N : δ_ss = C_t F, 63,2 % à τ_c = 20 ms, indépendant de la cadence (mise à jour exacte).
        MountComplianceCoefficients mount = new(Ct, 0, 0, 0, .02);
        foreach (int hz in RatesHz)
        {
            float[] state = new float[3];
            double dt = 1d / hz;
            int steps = (int)Math.Round(.02 / dt);
            for (int i = 0; i < steps; i++) MountComplianceDynamics.Step(state, in mount, 4000, 0, dt);
            e.Near($"banc {hz} Hz : δ à τ_c / δ_ss", state[0] / (Ct * 4000), 1 - Math.Exp(-1), 1e-3);
            for (int i = 0; i < 20 * hz; i++) MountComplianceDynamics.Step(state, in mount, 4000, 0, dt);
            e.Near($"banc {hz} Hz : δ établi (rad)", state[0], .014, 1e-3);
            e.Near($"banc {hz} Hz : δ établi (°)", state[0] * 180 / Math.PI, .80, 5e-3);
            for (int i = 0; i < 20 * hz; i++) MountComplianceDynamics.Step(state, in mount, 0, 0, dt);
            e.Is($"banc {hz} Hz : pas de dérive à F_y = 0 ({state[0]:G3} rad)", Math.Abs(state[0]) < 1e-7);
            e.Is($"banc {hz} Hz : carrossage et recul sans coefficient restent nuls", state[1] == 0f && state[2] == 0f);
        }
        // Saturation aux bornes du contrat, drapeau de diagnostic ; 4 000 N n'y touche pas.
        float[] saturated = new float[3];
        MountComplianceCoefficients all = new(Ct, 1e-6, 4e-6, 2e-6, .02);
        bool flag = false;
        for (int i = 0; i < 2000; i++) flag = MountComplianceDynamics.Step(saturated, in all, 30000, -15000, .001);
        e.Is("saturation : drapeau levé à 30 000 N", flag);
        e.Near("saturation : pincement (rad)", saturated[0], MountComplianceDynamics.MaxToe, 1e-6);
        e.Near("saturation : carrossage (rad)", saturated[1], MountComplianceDynamics.MaxCamber, 1e-6);
        e.Near("saturation : recul (m)", saturated[2], MountComplianceDynamics.MaxSetback, 1e-6);
        float[] light = new float[3];
        for (int i = 0; i < 2000; i++) flag = MountComplianceDynamics.Step(light, in mount, 4000, 0, .001);
        e.Is("pas de drapeau à 4 000 N (δ_ss 0,014 rad < 0,05)", !flag);
        // Signes : un freinage (F_x < 0) pousse le moyeu vers l'arrière, l'effort vers l'intérieur ouvre le pincement.
        (double toe, double camber, double setback) = MountComplianceDynamics.Steady(new(Ct, 0, 2e-6, 3e-6, .02), 1000, -2000);
        e.Is("signes : ouverture, carrossage vers l'extérieur et recul vers l'arrière", toe > 0 && camber > 0 && setback > 0);
        e.Near("recul établi (m)", setback, 3e-6 * 2000, 1e-9);

        // Réponse en braquage à deux vitesses : gain et longueur de relaxation effectifs σ/(1 + C_t C_α), bouclés sur la carcasse seule.
        double effective = TangentDynamics.ComplianceCornering(C, Ct);
        foreach (double vr in new[] { 10.0, 30.0 })
        {
            (double gain, double tauRatio, bool carcassIndependent) = WheelLoop(vr, Ct);
            Console.WriteLine($"  banc compliance {vr:F0} m/s : gain {gain:F4}, σ_eff/σ {tauRatio:F4} (référence {effective / C:F4})");
            e.Near($"{vr} m/s : gain établi", gain, effective / C, .01);
            e.Near($"{vr} m/s : σ_eff/σ", tauRatio, effective / C, .01);
            e.Is($"{vr} m/s : sans coefficient, la boucle égale la carcasse libre au bit (aucun état partagé)", carcassIndependent);
        }
    }

    /// <summary>Boucle d'un pas : δ de l'effort du pas précédent, glissement latéral réduit de l'ouverture, carcasse et brosse du tangent.</summary>
    private static (double Gain, double TauRatio, bool ZeroIsFree) WheelLoop(double rollingSpeed, double ct)
    {
        const double dt = 1e-4, slipSpeed = .005;   // domaine linéaire de la brosse (u ≈ 0,005), comme T4
        double sigma = C / PhysiqueAnalytique.WheelC, effective = TangentDynamics.ComplianceCornering(C, ct);
        CarcassStiffness stiffness = new(C, C, PhysiqueAnalytique.WheelC, PhysiqueAnalytique.WheelC, 0, 0);
        double target = (1 - Math.Exp(-1)) * effective / PhysiqueAnalytique.WheelC * slipSpeed / (rollingSpeed + PhysiqueAnalytique.WheelVn);
        // τ_c = 10 µs : δ égale son état établi à chaque pas, avec le seul retard d'un pas du contrat (effort du début du pas).
        (double fCompliant, double tau) = Run(new MountComplianceCoefficients(ct, 0, 0, 0, 1e-5), true);
        (double fRigid, _) = Run(new MountComplianceCoefficients(0, 0, 0, 0, .02), true);
        (double fFree, _) = Run(default, false);
        return (fCompliant / fFree, tau / (sigma / (rollingSpeed + PhysiqueAnalytique.WheelVn)), fRigid == fFree);

        (double Force, double Tau) Run(MountComplianceCoefficients coefficients, bool withMount)
        {
            CarcassState carcass = default;
            float[] state = new float[3];
            double force = 0, previous = 0, tauMeasured = 0;
            for (int i = 0; i < 6000; i++)
            {
                if (withMount) MountComplianceDynamics.Step(state, in coefficients, force, 0, dt);
                double slip = rollingSpeed * (slipSpeed / rollingSpeed - state[0]);
                force = TangentDynamics.Step(ref carcass, in stiffness, 0, slip, rollingSpeed, PhysiqueAnalytique.WheelFz,
                    PhysiqueAnalytique.WheelMu, PhysiqueAnalytique.WheelMu, 1, 1, 0, 0, PhysiqueAnalytique.WheelVn, dt, out _).Fy;
                if (tauMeasured == 0 && carcass.Ey >= target)
                    tauMeasured = (i + (target - previous) / (carcass.Ey - previous)) * dt;
                previous = carcass.Ey;
            }
            return (force, tauMeasured);
        }
    }

    // ---- solveur complet ---------------------------------------------------------------------------------------------------

    private sealed record Turn(double[] ToeOut, double[] Camber, double[] Setback, double[] Inward, double[] Longitudinal, double Lateral,
        long Bytes, int Saturation, string Fingerprint);

    public static VehicleSpecs Specs(string manifestPath, string? extra)
    {
        string compliance = extra is null ? "" : "," + extra;
        string axle = Axle + compliance + "}";
        JsonNode manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!;
        manifest["physicsModel"] = JsonNode.Parse($"{{\"revision\":1,\"front\":{axle},\"rear\":{axle},\"suspension\":{{\"producer\":\"tables\"}}}}");
        using MemoryStream stream = new(System.Text.Encoding.UTF8.GetBytes(manifest.ToJsonString()));
        return VehicleConfigLoader.LoadPackage(stream).Physics.ToVehicleSpecs();
    }

    private static Turn Drive(VehicleSpecs specs, int hz, float side)
    {
        SolverFingerprintScenarios.Maneuver maneuver = new("k4", 8f, (t, ratio) => new DriverInputs
        {
            RequestedGear = t < 3f ? 1 : 2, Throttle = t < 3.5f ? 1f : .6f, SteeringWheelAngleRad = t < 3.5f ? 0f : side * .08f * ratio
        });
        (VehicleSimulator solver, _) = SolverFingerprintScenarios.Create(specs, maneuver);
        float dt = 1f / hz;
        int steps = (int)(maneuver.Seconds * hz), warmUp = hz;
        long before = 0;
        double[] toe = new double[4], camber = new double[4], setback = new double[4], inward = new double[4], longitudinal = new double[4];
        double lateral = 0, count = 0;
        int saturation = 0;
        for (int i = 0; i < steps; i++)
        {
            if (i == warmUp) before = GC.GetAllocatedBytesForCurrentThread();
            DriverInputs inputs = maneuver.Inputs((float)i / hz, specs.SteeringRatio);
            solver.Step(dt, in inputs);
            saturation |= solver.ModelState!.MountComplianceSaturationMask;
            if (i < steps - hz) continue;
            PhysicsTelemetry t = solver.ReadTelemetry();
            for (int w = 0; w < 4; w++)
            {
                toe[w] += solver.ModelState!.MountCompliance[3 * w];
                camber[w] += solver.ModelState!.MountCompliance[3 * w + 1];
                setback[w] += solver.ModelState!.MountCompliance[3 * w + 2];
                WheelTelemetry wheel = w switch { 0 => t.FrontLeft, 1 => t.FrontRight, 2 => t.RearLeft, _ => t.RearRight };
                inward[w] += (w & 1) == 0 ? -wheel.LateralForceNewtons : wheel.LateralForceNewtons;
                longitudinal[w] += wheel.LongitudinalForceNewtons;
                lateral += wheel.LateralForceNewtons;
            }
            count++;
        }
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        for (int w = 0; w < 4; w++) { toe[w] /= count; camber[w] /= count; setback[w] /= count; inward[w] /= count; longitudinal[w] /= count; }
        return new Turn(toe, camber, setback, inward, longitudinal, lateral / count, bytes, saturation, Digest(solver));
    }

    private static string Digest(VehicleSimulator solver)
    {
        byte[] state = new byte[solver.StateSizeBytes];
        solver.SaveState(state);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(state));
    }

    private static void Solveur(PhysiqueAnalytique.Ecarts e, string manifest)
    {
        const string Coefficients = "\"mountToeLateralRadPerN\":3.5e-6,\"mountToeLongitudinalRadPerN\":1e-6,\"mountCamberLateralRadPerN\":2e-6," +
            "\"mountSetbackLongitudinalMPerN\":1e-6,\"mountTimeConstantSeconds\":0.02";
        VehicleSpecs plain = Specs(manifest, null), zero = Specs(manifest, "\"mountToeLateralRadPerN\":0,\"mountSetbackLongitudinalMPerN\":0"), compliant = Specs(manifest, Coefficients);
        foreach (int hz in RatesHz)
        {
            Turn rigidLeft = Drive(plain, hz, 1), zeroLeft = Drive(zero, hz, 1), left = Drive(compliant, hz, 1), right = Drive(compliant, hz, -1);
            Console.WriteLine($"  solveur compliance {hz} Hz : Fy {left.Lateral:F0} N (rigide {rigidLeft.Lateral:F0}), δ pincement roue avant droite {left.ToeOut[1] * 1e3:F3} mrad pour {left.Inward[1]:F0} N");
            e.Is($"{hz} Hz : compliance nulle, état du solveur identique au bit à l'essieu rigide", zeroLeft.Fingerprint == rigidLeft.Fingerprint);
            for (int w = 0; w < 4; w++)
            {
                // δ de l'effort du pas précédent (états du début du pas) : proportionnel à l'effort moyen, à 6 % près (τ_c = 20 ms, effort quasi établi).
                double toe = Ct * left.Inward[w] + 1e-6 * left.Longitudinal[w], camber = 2e-6 * left.Inward[w], setback = -1e-6 * left.Longitudinal[w];
                e.Near($"{hz} Hz roue {w} : pincement établi (rad)", left.ToeOut[w], toe, .06);
                e.Near($"{hz} Hz roue {w} : carrossage établi (rad)", left.Camber[w], camber, .06);
                // Plancher absolu de 0,5 µm (0,5 N) : la roue avant intérieure ne porte que quelques newtons (résistance au roulement
                // et composante du braquage presque opposées), où 6 % ne mesure plus que l'arrondi.
                e.Near($"{hz} Hz roue {w} : recul établi (m)", left.Setback[w], setback, Math.Max(.06, 5e-7 / Math.Max(Math.Abs(setback), 1e-12)));
                e.Is($"{hz} Hz roue {w} : sous les bornes du contrat", Math.Abs(left.ToeOut[w]) < MountComplianceDynamics.MaxToe && left.Saturation == 0);
                // Miroir gauche/droite : le virage à droite reproduit δ de la roue opposée du virage à gauche (même signe : δ est symétrique).
                // (groupe motopropulseur asymétrique : 15 % et 1 mrad)
                e.Is($"{hz} Hz roue {w} : miroir du pincement ({right.ToeOut[w ^ 1]:G4} contre {left.ToeOut[w]:G4} rad)",
                    Math.Abs(right.ToeOut[w ^ 1] - left.ToeOut[w]) <= .15 * Math.Max(Math.Abs(right.ToeOut[w ^ 1]), Math.Abs(left.ToeOut[w])) + 1e-3);
            }
            e.Is($"{hz} Hz : la roue extérieure s'ouvre sous effort latéral vers l'intérieur", left.ToeOut[1] > 0 && left.Inward[1] > 0);
            // La compliance agit sur la trajectoire sans la défaire : états différents de l'essieu rigide, effort latéral du même ordre.
            e.Is($"{hz} Hz : la compliance change l'état du solveur", left.Fingerprint != rigidLeft.Fingerprint);
            e.Near($"{hz} Hz : effort latéral contre l'essieu rigide (N)", left.Lateral, rigidLeft.Lateral, .25);
            e.Is($"{hz} Hz : {left.Bytes} / {right.Bytes} octets alloués après échauffement", left.Bytes == 0 && right.Bytes == 0);
        }
    }
}
