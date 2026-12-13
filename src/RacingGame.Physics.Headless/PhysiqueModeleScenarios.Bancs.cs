using System.Globalization;
using System.Numerics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Simulation;
using RacingGame.Physics.Suspension;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Bancs de séparation du contrat C6 : banc pneu seul (<c>RG_ONLY="physique : banc pneu"</c>) et banc train seul
/// (<c>RG_ONLY="physique : banc train"</c>). Chaque banc impose ses entrées, n'appelle que les primitives concernées (loi de brosse,
/// <see cref="TangentDynamics"/>, <see cref="AxleKinematics"/>), sans solveur, et compare ses courbes à des valeurs analytiques écrites
/// ici indépendamment du code testé. Mode historique et mode nouveau sont deux scénarios par banc. Hors périmètre faute de primitive :
/// E9 (thermique), E10 (eau), E11 (usure, plat) du banc pneu, E3 (compliance du train) et la colonne de direction (T7, T8, prompt 05).
/// </summary>
internal static partial class PhysiqueModeleScenarios
{
    private static string F(double value, string format = "G5") => value.ToString(format, CultureInfo.InvariantCulture);

    // ---- Banc pneu seul --------------------------------------------------------------------------------------------

    private static SurfacePhysicsProfile BenchProfile(double peakDegrees) =>
        new(1.3f, 1.3f, (float)(peakDegrees * Math.PI / 180), .012f, 0f, 0f, 0f, 0f)
        {
            LateralSlidingGripFraction = .8f,
            TractionSlip = new(.10f, .85f),
            SlidingVelocityScaleMps = 4f,
        };

    /// <summary>Brosse parabolique, forme fermée du contrat : <c>3λ − 3λ² + λ³</c> jusqu'à la saturation, puis plateau.</summary>
    private static double BrushAnalytic(double lambda, double plateau) => lambda < 1 ? lambda * (3 - 3 * lambda + lambda * lambda) : plateau;

    /// <summary>E1 historique : courbe Fy(α), pente initiale, pic, miroir, glissement longitudinal et combiné, par <see cref="BrushTireModel"/>.</summary>
    private static void BancPneuHistorique()
    {
        List<string> failures = [];
        const double peakDegrees = 8;
        SurfacePhysicsProfile profile = BenchProfile(peakDegrees);
        double tanPeak = Math.Tan(peakDegrees * Math.PI / 180);
        Near(failures, "pente latérale 3/tan α*", BrushTireModel.LateralSlope(in profile), 3 / tanPeak, 1e-4);
        Near(failures, "pente longitudinale 3/κ*", BrushTireModel.LongitudinalSlope(in profile, false), 3 / .10, 1e-4);
        float tiny = 1e-4f;
        Near(failures, "pente numérique de Y en zéro", BrushTireModel.Evaluate(in profile, 0, false, tiny, 0).Y / tiny, 3 / tanPeak, 1e-3);

        Console.WriteLine("  banc pneu historique, E1 : α(°) Y(brosse) Y(banc) [glissement 0 m/s | 100 m/s]");
        double previous = 0;
        for (int i = 1; i <= 32; i++)
        {
            double alphaDegrees = i * .5, tan = Math.Tan(alphaDegrees * Math.PI / 180), lambda = tan / tanPeak;
            double kinetic = .8, slow = BrushAnalytic(lambda, 1);
            double fast = lambda < 1 ? slow : kinetic + (1 - kinetic) * Math.Exp(-100 * (1 - 1 / lambda) / 4);
            BrushForce measured = BrushTireModel.Evaluate(in profile, 0, false, (float)tan, 0);
            BrushForce measuredFast = BrushTireModel.Evaluate(in profile, 0, false, (float)tan, 100);
            BrushForce mirror = BrushTireModel.Evaluate(in profile, 0, false, (float)-tan, 0);
            if (i % 4 == 0 || i == 1) Console.WriteLine($"    {F(alphaDegrees, "F1")} {F(slow, "F4")} {F(measured.Y, "F4")} | {F(fast, "F4")} {F(measuredFast.Y, "F4")}");
            if (Math.Abs(measured.Y - slow) > 2e-4) failures.Add($"α {alphaDegrees}° : Y {measured.Y:G5} au lieu de {slow:G5}");
            if (Math.Abs(measuredFast.Y - fast) > 2e-4) failures.Add($"α {alphaDegrees}° à 100 m/s : Y {measuredFast.Y:G5} au lieu de {fast:G5}");
            if (mirror.Y != -measured.Y) failures.Add($"α {alphaDegrees}° : miroir {mirror.Y:G5} ≠ −{measured.Y:G5}");
            if (alphaDegrees <= peakDegrees && measured.Y < previous) failures.Add($"α {alphaDegrees}° : courbe décroissante avant le pic");
            previous = measured.Y;
        }
        Near(failures, "Y au pic (α = α*)", BrushTireModel.Evaluate(in profile, 0, false, (float)tanPeak, 0).Y, 1, 1e-3);

        // Glissement longitudinal : λ = κ/κ*, puis forces combinées (direction portée par le rapport des glissements normalisés).
        foreach (double kappa in new[] { .02, .05, .08, .10 })
        {
            double lambda = kappa / .10;
            Near(failures, $"X(κ = {kappa})", BrushTireModel.Evaluate(in profile, (float)kappa, false, 0, 0).X, BrushAnalytic(lambda, 1), 2e-4);
        }
        BrushForce combined = BrushTireModel.Evaluate(in profile, .05f, false, (float)(.5 * tanPeak), 0);
        double combinedLambda = Math.Sqrt(.5 * .5 + .5 * .5), combinedMagnitude = BrushAnalytic(combinedLambda, 1);
        Near(failures, "forces combinées : |F|", Math.Sqrt(combined.X * combined.X + combined.Y * combined.Y), combinedMagnitude, 2e-4);
        Near(failures, "forces combinées : X/Y", combined.X / combined.Y, 1, 1e-3);
        Verify("banc pneu historique", failures);
    }

    /// <summary>E1 et E7 nouveau : brosse à carcasse en régime établi, relaxation, carrossage, sensibilité à la charge, torsion, par <see cref="TangentDynamics"/>.</summary>
    private static void BancPneuNouveau()
    {
        List<string> failures = [];
        const double fz = PhysiqueAnalytique.WheelFz, mu = PhysiqueAnalytique.WheelMu, vn = PhysiqueAnalytique.WheelVn, vr = 20, dt = 1e-3;
        CarcassStiffness stiffness = WheelStiffness();
        double cornering = PhysiqueAnalytique.WheelCornering, tanPeak = 3 * mu * fz / cornering;

        // Même courbe que l'historique quand C = 3 μ F_z / tan α* (λ = tan α / tan α*) : branche d'adhérence, plateau, miroir.
        SurfacePhysicsProfile historical = BenchProfile(Math.Atan(tanPeak) * 180 / Math.PI);
        Console.WriteLine("  banc pneu nouveau, E1 : α(°) Y(brosse) Y(banc) Y(historique)");
        for (int i = 1; i <= 24; i++)
        {
            double tan = Math.Tan(i * .5 * Math.PI / 180), lambda = tan / tanPeak, expected = BrushAnalytic(lambda, .8);
            CarcassState s = default, mirror = default;
            double fy = 0, fyMirror = 0;
            for (int n = 0; n < 500; n++)
            {
                fy = WheelStep(ref s, stiffness, 0, (vr + vn) * tan, vr, fz, mu, .8, dt).Fy;
                fyMirror = WheelStep(ref mirror, stiffness, 0, -(vr + vn) * tan, vr, fz, mu, .8, dt).Fy;
            }
            double y = fy / (mu * fz);
            double old = model(historical, tan, lambda);
            if (i % 4 == 0 || i == 1) Console.WriteLine($"    {F(i * .5, "F1")} {F(expected, "F4")} {F(y, "F4")} {F(old, "F4")}");
            if (Math.Abs(y - expected) > 1e-3) failures.Add($"α {i * .5}° : Y {y:G5} au lieu de {expected:G5}");
            if (lambda < .98 && Math.Abs(y - old) > 1e-3) failures.Add($"α {i * .5}° : écart au mode historique {y - old:G3} sous la saturation");
            if (Math.Abs(fyMirror + fy) > 1e-9 * fz) failures.Add($"α {i * .5}° : miroir non antisymétrique");
        }

        // Pente en zéro : F_y = C tan α.
        CarcassState small = default;
        double fySmall = 0;
        for (int n = 0; n < 500; n++) fySmall = WheelStep(ref small, stiffness, 0, (vr + vn) * 1e-6, vr, fz, mu, 1, dt).Fy;
        Near(failures, "pente C_α (N/rad)", fySmall / 1e-6, cornering, 1e-4);

        // Échelon de dérive à 10 et 30 m/s : retard σ/(V + v_n), valeur établie k_v v_s / c.
        double sigma = cornering / PhysiqueAnalytique.WheelC;
        foreach (double speed in new[] { 10.0, 30.0 })
        {
            CarcassState s = default;
            double slipSpeed = .05, tau = sigma / (speed + vn), steady = sigma * slipSpeed / (speed + vn), crossing = -1;
            for (int n = 1; n <= 2000; n++)
            {
                WheelStep(ref s, stiffness, 0, slipSpeed, speed, fz, mu, 1, dt);
                if (crossing < 0 && s.Ey >= (1 - Math.Exp(-1)) * steady) crossing = n * dt;
            }
            Console.WriteLine($"  banc pneu nouveau, E1 échelon à {speed} m/s : retard σ/(V + v_n) = {F(tau * 1e3, "F2")} ms, mesuré {F(crossing * 1e3, "F2")} ms, e établi {F(s.Ey * 1e3, "F3")} mm");
            if (!(Math.Abs(crossing - tau) <= 1.5 * dt)) failures.Add($"échelon à {speed} m/s : retard {crossing * 1e3:G4} ms au lieu de {tau * 1e3:G4} ms");
            Near(failures, $"échelon à {speed} m/s : e établi (m)", s.Ey, steady, 1e-6);
        }

        // Carrossage : poussée linéaire C_γ γ F_z, vers l'intérieur de la caisse, miroir ; μ_y quadratique autour de l'optimum.
        foreach (double camber in new[] { .01, .03, .05 })
        {
            double left = TangentDynamics.CamberThrust(2.5, camber, fz, true), right = TangentDynamics.CamberThrust(2.5, camber, fz, false);
            Near(failures, $"poussée de carrossage {camber} rad (N)", Math.Abs(left), 2.5 * camber * fz, 1e-12);
            if (!(left < 0 && right == -left)) failures.Add($"poussée de carrossage {camber} rad : signe ou miroir ({left:G5}, {right:G5})");
            Near(failures, $"μ_y à {camber} rad", TangentDynamics.CamberMu(1, camber, .03, 20), 1 - 20 * (camber - .03) * (camber - .03), 1e-12);
        }

        // Sensibilité à la charge : le plateau suit μ (F_z/F_z0)^−n F_z.
        foreach (double load in new[] { 1500.0, fz, 6000.0 })
        {
            double muLoad = TangentDynamics.LoadSensitiveMu(mu, load, fz, .2);
            CarcassState s = default;
            double fy = 0;
            for (int n = 0; n < 500; n++) fy = WheelStep(ref s, stiffness, 0, 20, vr, load, muLoad, 1, dt).Fy;
            Near(failures, $"plateau à F_z = {load} N", fy, muLoad * load, 1e-9);
            Near(failures, $"μ chargé à F_z = {load} N", muLoad, mu * Math.Pow(load / fz, -.2), 1e-12);
        }

        // E7 : torsion à l'arrêt, saturation 2/3 μ F_z r_e, miroir, régime linéaire c_ψ ψ.
        foreach (double load in new[] { 2000.0, fz, 5000.0 })
        {
            double psi = 0, moment = 0, mirrorPsi = 0, mirrorMoment = 0;
            for (int n = 0; n < 500; n++)
            {
                moment = TangentDynamics.TorsionStep(ref psi, 30 * Math.PI / 180 / .5, 0, .4, 2000, 0, load, mu, .06, vn, dt);
                mirrorMoment = TangentDynamics.TorsionStep(ref mirrorPsi, -30 * Math.PI / 180 / .5, 0, .4, 2000, 0, load, mu, .06, vn, dt);
            }
            double limit = 2.0 / 3 * mu * load * .06;
            Console.WriteLine($"  banc pneu nouveau, E7 : F_z {load} N, M_ψ saturé {F(moment, "F2")} N·m (analytique {F(limit, "F2")})");
            Near(failures, $"M_ψ saturé à F_z = {load} N", moment, limit, 1e-6);
            Near(failures, $"M_ψ miroir à F_z = {load} N", mirrorMoment, -limit, 1e-6);
        }
        double linearPsi = 0, linearMoment = 0;
        for (int n = 0; n < 100; n++) linearMoment = TangentDynamics.TorsionStep(ref linearPsi, .01, 0, .4, 2000, 0, fz, mu, .06, vn, dt);
        Near(failures, "régime linéaire : M_ψ = c_ψ ψ (N·m)", linearMoment, 2000 * linearPsi, 1e-9);
        Verify("banc pneu nouveau", failures);

        static double model(SurfacePhysicsProfile profile, double tan, double lambda) =>
            lambda < 1 ? BrushTireModel.Evaluate(in profile, 0, false, (float)tan, 0).Y : double.NaN;
    }

    // ---- Banc train seul -------------------------------------------------------------------------------------------

    /// <summary>Loi de ressort du contrat : <c>k x</c> plus butée progressive <c>F_b ((x/c − e)/(1 − e))^p</c> au-delà de l'engagement.</summary>
    private static double SpringAnalytic(in AxleSuspensionSpecs s, double x)
    {
        double force = s.SpringRateNPerMeter * x, engagement = Math.Clamp(s.HydraulicDampers.BumpStopEngagementTravelFraction, 0, .95);
        if (s.HydraulicDampers.BumpStopForceN > 0 && x > s.TravelMeters * engagement)
        {
            double fraction = Math.Clamp((x / s.TravelMeters - engagement) / (1 - engagement), 0, 1);
            force += s.HydraulicDampers.BumpStopForceN * Math.Pow(fraction, Math.Clamp(s.HydraulicDampers.BumpStopExponent, 1, 6));
        }
        return force;
    }

    /// <summary>Coefficient d'amortisseur à deux régimes : lent jusqu'à 0,08 m/s, rapide à 0,6 m/s, détente à part.</summary>
    private static double DamperAnalytic(in AxleSuspensionSpecs s, double rate)
    {
        HydraulicDamperSpecs d = s.HydraulicDampers;
        if (d.SlowCompressionNsPerMeter <= 0 || d.FastCompressionNsPerMeter <= 0 || d.ReboundNsPerMeter <= 0) return s.DampingNsPerMeter;
        if (rate < 0) return d.ReboundNsPerMeter;
        double fastness = Math.Clamp((rate - .08) / .52, 0, 1);
        return d.SlowCompressionNsPerMeter + (d.FastCompressionNsPerMeter - d.SlowCompressionNsPerMeter) * fastness;
    }

    private static void LawChecks(List<string> failures, string axle, in AxleSuspensionSpecs spec)
    {
        for (int i = 0; i <= 10; i++)
        {
            double x = spec.TravelMeters * i / 10;
            Near(failures, $"{axle} : ressort et butée à {x * 1e3:F1} mm (N)", SpringForce(spec, x), SpringAnalytic(in spec, x), 1e-4);
        }
        double previous = -1;
        for (int i = 0; i <= 40; i++)
        {
            double force = SpringForce(spec, spec.TravelMeters * i / 40);
            if (force < previous) failures.Add($"{axle} : force de ressort décroissante à {i}/40 de la course");
            previous = force;
        }
        foreach (double rate in new[] { -.5, -.05, .01, .1, .3, .7 })
        {
            double coefficient = DamperCoefficient(spec, rate);
            Near(failures, $"{axle} : amortisseur à {rate} m/s (N·s/m)", coefficient, DamperAnalytic(in spec, rate), 1e-6);
            if (coefficient * rate * rate < 0) failures.Add($"{axle} : amortisseur actif à {rate} m/s");
        }
    }

    // Accès aux membres internes de AxleSuspensionSpecs depuis le projet headless (InternalsVisibleTo).
    private static double SpringForce(in AxleSuspensionSpecs s, double x) => s.GetSpringForce((float)x);
    private static double DamperCoefficient(in AxleSuspensionSpecs s, double rate) => s.GetDamperCoefficient((float)rate);

    /// <summary>Pincement (rad, positif vers l'axe) d'une pose : l'axe de la roue droite pointe vers −Y, sa lecture est celle de la gauche en miroir.</summary>
    private static double ToeOf(in KinematicPose pose, bool right) => Math.Atan2(pose.WheelAxis.X, right ? -pose.WheelAxis.Y : pose.WheelAxis.Y);

    /// <summary>Hauteur du centre de roulis (m) par le centre instantané de rotation de la roue dans le plan Y-Z, à partir de la vitesse du contact
    /// et de la rotation de roulis par mètre de course : <c>IC = c + (−v_z, v_y)/…</c> puis intersection de la droite contact-IC avec le plan médian.</summary>
    private static double RollCenter(Vector3 contact, Vector3 contactRate, float rollRate)
    {
        double omega = rollRate, ry = -contactRate.Z / omega, rz = contactRate.Y / omega;
        return contact.Z - contact.Y * rz / ry;
    }
}
