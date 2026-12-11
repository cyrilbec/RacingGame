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

    /// <summary>E1 historique : courbe Fy(α), pente initiale, pic, miroir, glissement longitudinal et combiné, par <see cref="BrushTireForceModel"/>.</summary>
    private static void BancPneuHistorique()
    {
        List<string> failures = [];
        const double peakDegrees = 8;
        SurfacePhysicsProfile profile = BenchProfile(peakDegrees);
        ITireForceModel model = BrushTireForceModel.Instance;
        double tanPeak = Math.Tan(peakDegrees * Math.PI / 180);
        Near(failures, "pente latérale 3/tan α*", model.LateralSlope(in profile), 3 / tanPeak, 1e-4);
        Near(failures, "pente longitudinale 3/κ*", model.LongitudinalSlope(in profile, false), 3 / .10, 1e-4);
        float tiny = 1e-4f;
        Near(failures, "pente numérique de Y en zéro", model.Evaluate(in profile, 0, false, tiny, 0).Y / tiny, 3 / tanPeak, 1e-3);

        Console.WriteLine("  banc pneu historique, E1 : α(°) Y(brosse) Y(banc) [glissement 0 m/s | 100 m/s]");
        double previous = 0;
        for (int i = 1; i <= 32; i++)
        {
            double alphaDegrees = i * .5, tan = Math.Tan(alphaDegrees * Math.PI / 180), lambda = tan / tanPeak;
            double kinetic = .8, slow = BrushAnalytic(lambda, 1);
            double fast = lambda < 1 ? slow : kinetic + (1 - kinetic) * Math.Exp(-100 * (1 - 1 / lambda) / 4);
            NormalizedTireForce measured = model.Evaluate(in profile, 0, false, (float)tan, 0);
            NormalizedTireForce measuredFast = model.Evaluate(in profile, 0, false, (float)tan, 100);
            NormalizedTireForce mirror = model.Evaluate(in profile, 0, false, (float)-tan, 0);
            if (i % 4 == 0 || i == 1) Console.WriteLine($"    {F(alphaDegrees, "F1")} {F(slow, "F4")} {F(measured.Y, "F4")} | {F(fast, "F4")} {F(measuredFast.Y, "F4")}");
            if (Math.Abs(measured.Y - slow) > 2e-4) failures.Add($"α {alphaDegrees}° : Y {measured.Y:G5} au lieu de {slow:G5}");
            if (Math.Abs(measuredFast.Y - fast) > 2e-4) failures.Add($"α {alphaDegrees}° à 100 m/s : Y {measuredFast.Y:G5} au lieu de {fast:G5}");
            if (mirror.Y != -measured.Y) failures.Add($"α {alphaDegrees}° : miroir {mirror.Y:G5} ≠ −{measured.Y:G5}");
            if (alphaDegrees <= peakDegrees && measured.Y < previous) failures.Add($"α {alphaDegrees}° : courbe décroissante avant le pic");
            previous = measured.Y;
        }
        Near(failures, "Y au pic (α = α*)", model.Evaluate(in profile, 0, false, (float)tanPeak, 0).Y, 1, 1e-3);

        // Glissement longitudinal : λ = κ/κ*, puis forces combinées (direction portée par le rapport des glissements normalisés).
        foreach (double kappa in new[] { .02, .05, .08, .10 })
        {
            double lambda = kappa / .10;
            Near(failures, $"X(κ = {kappa})", model.Evaluate(in profile, (float)kappa, false, 0, 0).X, BrushAnalytic(lambda, 1), 2e-4);
        }
        NormalizedTireForce combined = model.Evaluate(in profile, .05f, false, (float)(.5 * tanPeak), 0);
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
            lambda < 1 ? BrushTireForceModel.Instance.Evaluate(in profile, 0, false, (float)tan, 0).Y : double.NaN;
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

    /// <summary>Mode historique : roue qui coulisse sur l'axe vertical, sans bloc <c>kinematics</c> ; loi de ressort, de butée et d'amortisseur.</summary>
    private static void BancTrainHistorique(string porscheManifest)
    {
        List<string> failures = [];
        VehicleSpecs legacy = VehicleKinematicsScenarios.Legacy(porscheManifest, VehicleKinematicsScenarios.PorscheLegacy);
        foreach (bool front in new[] { true, false })
        {
            string axle = front ? "avant" : "arrière";
            if (AxleKinematics.Create(in legacy, front) is not null) failures.Add($"{axle} : le mode historique ne doit pas porter de table cinématique");
            AxleSuspensionSpecs spec = legacy.GetSuspension(front);
            LawChecks(failures, axle, in spec);
            double share = front ? legacy.FrontWeightDistribution : 1 - legacy.FrontWeightDistribution;
            double load = legacy.MassKg * VehicleSpecs.Gravity * share / 2;
            double compression = spec.EstimateStaticCompressionMeters((float)load);
            Console.WriteLine($"  banc train historique, E4 {axle} : charge {F(load, "F0")} N, compression statique {F(compression * 1e3, "F2")} mm, raideur {F(spec.SpringRateNPerMeter / 1e3, "F1")} kN/m");
            Near(failures, $"{axle} : équilibre statique (N)", SpringAnalytic(in spec, compression), load, 2e-3);
            double step = 1e-4, tangent = (SpringAnalytic(in spec, compression + step) - SpringAnalytic(in spec, compression)) / step;
            Near(failures, $"{axle} : raideur tangente (N/m)", spec.GetSpringTangent((float)compression), tangent, 2e-2);
        }
        Verify("banc train historique", failures);
    }

    /// <summary>Mode nouveau (tables) : E2 poses et gains, E4 équilibre et raideur, E5 barre antiroulis, E12 amortisseur et butée, en bump et en rebond.</summary>
    private static void BancTrainNouveau(string porscheManifest)
    {
        List<string> failures = [];
        VehicleSpecs specs = VehicleConfigLoader.LoadPackage(porscheManifest).Physics.ToVehicleSpecs();
        foreach (bool front in new[] { true, false })
        {
            string name = front ? "avant" : "arrière";
            AxleKinematics axle = AxleKinematics.Create(in specs, front) ?? throw new InvalidOperationException($"banc train nouveau : l'essieu {name} doit porter un bloc kinematics.");
            float reference = axle.ReferenceCompressionMeters;
            AxleSuspensionSpecs coil = axle.CoilOver;

            // E2 : repos, miroir gauche/droite, gains par différences finies contre les dérivées publiées.
            axle.SampleWheel(false, reference, out KinematicPose left, out Vector3 displacement);
            axle.SampleWheel(true, reference, out KinematicPose right, out Vector3 rightDisplacement);
            if (displacement.Length() > 1e-6f || rightDisplacement.Length() > 1e-6f) failures.Add($"{name} : déplacement au repos {displacement.Length():G3} m");
            if (Math.Abs(left.CamberRadians - right.CamberRadians) > 1e-6 || Math.Abs(ToeOf(left, false) - ToeOf(right, true)) > 1e-6)
                failures.Add($"{name} : carrossage ou pincement non symétriques (G {left.CamberRadians:G5} / {ToeOf(left, false):G5}, D {right.CamberRadians:G5} / {ToeOf(right, true):G5})");
            if (Math.Abs(left.Contact.Y + right.Contact.Y) > 1e-6f) failures.Add($"{name} : voie non symétrique ({left.Contact.Y:G5}, {right.Contact.Y:G5})");
            Console.WriteLine($"  banc train nouveau, E2 {name} : voie {F(2 * left.Contact.Y * 1e3, "F1")} mm, carrossage {F(left.CamberRadians * 180 / Math.PI, "F3")}°, pincement {F(left.ToeInRadians * 180 / Math.PI, "F3")}°, rapport de ressort {F(left.SpringRatio, "F4")}, rapport de barre {F(left.AntiRollRatio, "F4")}");
            Console.WriteLine("    course(mm) carrossage(°) pincement(°) voie(mm) hauteur centre de roue(mm) : lecture, gains");
            const float h = .002f;
            foreach (double travel in new[] { -.03, -.015, 0, .015, .03 })
            {
                float c = reference + (float)travel;
                axle.SampleWheel(false, c, out KinematicPose p, out Vector3 d);
                axle.SampleWheel(false, c + h, out KinematicPose up, out _);
                axle.SampleWheel(false, c - h, out KinematicPose down, out _);
                double camberGain = (up.CamberRadians - down.CamberRadians) / (2 * h), toeGain = (up.ToeInRadians - down.ToeInRadians) / (2 * h);
                double lengthGain = -(up.SpringLengthMeters - down.SpringLengthMeters) / (2 * h);
                Console.WriteLine($"    {F(travel * 1e3, "F0")} {F(p.CamberRadians * 180 / Math.PI, "F3")} {F(p.ToeInRadians * 180 / Math.PI, "F3")} {F(2 * p.Contact.Y * 1e3, "F1")} {F(d.Z * 1e3, "F2")} : gain de carrossage {F(camberGain * Math.PI / 180 * 10, "F4")}°/10 mm, de pincement {F(toeGain * Math.PI / 180 * 10, "F4")}°/10 mm");
                if (Math.Abs(camberGain - -p.RotationPerTravel.X) > 5e-3) failures.Add($"{name} {travel * 1e3:F0} mm : gain de carrossage {camberGain:G4} contre {-p.RotationPerTravel.X:G4} rad/m publié");
                if (Math.Abs(toeGain - -p.RotationPerTravel.Z) > 5e-3) failures.Add($"{name} {travel * 1e3:F0} mm : gain de pincement {toeGain:G4} contre {-p.RotationPerTravel.Z:G4} rad/m publié");
                if (Math.Abs(lengthGain - p.SpringRatio) > 5e-3) failures.Add($"{name} {travel * 1e3:F0} mm : rapport de ressort {lengthGain:G4} contre {p.SpringRatio:G4} publié");
                if (Math.Abs((up.WheelCenter.Z - down.WheelCenter.Z) / (2 * h) - p.WheelCenterPerTravel.Z) > 5e-3) failures.Add($"{name} {travel * 1e3:F0} mm : vitesse verticale du moyeu différente de la dérivée publiée");
            }

            // Centre de roulis par le centre instantané de rotation de la roue (dérivées publiées contre différences finies).
            (double published, double finite) = (RollCenter(left.Contact, left.ContactPerTravel, left.RotationPerTravel.X), 0);
            axle.SampleWheel(false, reference + h, out KinematicPose pu, out _);
            axle.SampleWheel(false, reference - h, out KinematicPose pd, out _);
            Vector3 contactRate = (pu.Contact - pd.Contact) / (2 * h);
            double rotationRate = ((double)pu.RotationPerTravel.X + pd.RotationPerTravel.X) / 2;
            finite = RollCenter(left.Contact, contactRate, (float)rotationRate);
            Console.WriteLine($"  banc train nouveau, E2 {name} : centre de roulis {F(published * 1e3, "F1")} mm (dérivées publiées), {F(finite * 1e3, "F1")} mm (différences finies)");
            if (!double.IsFinite(published) || Math.Abs(published) > .5) failures.Add($"{name} : centre de roulis {published:G4} m hors plage physique");
            if (Math.Abs(published - finite) > 5e-3) failures.Add($"{name} : centre de roulis {published * 1e3:F1} mm contre {finite * 1e3:F1} mm par différences finies");

            // Crémaillère : les deux roues braquent du même côté (pincements opposés), à rapport de levier publié.
            const float rack = .005f;
            axle.SampleWheel(false, reference, out KinematicPose lr, out _, rack);
            axle.SampleWheel(true, reference, out KinematicPose rr, out _, rack);
            double leftSteer = ToeOf(lr, false) - ToeOf(left, false), rightSteer = ToeOf(rr, true) - ToeOf(right, true);
            if (front)
            {
                Console.WriteLine($"  banc train nouveau, E2 avant : crémaillère +5 mm, pincement gauche {F(leftSteer * 180 / Math.PI, "F3")}°, droit {F(rightSteer * 180 / Math.PI, "F3")}°");
                if (!(leftSteer * rightSteer < 0)) failures.Add($"avant : les deux roues ne braquent pas du même côté ({leftSteer:G4}, {rightSteer:G4} rad)");
                if (Math.Abs(leftSteer - -(lr.RotationPerRack.Z * rack)) > 2e-4 + .05 * Math.Abs(leftSteer))
                    failures.Add($"avant : braquage gauche {leftSteer:G4} contre {-lr.RotationPerRack.Z * rack:G4} rad publié");
            }
            else if (Math.Abs(leftSteer) > 1e-6 && lr.RotationPerRack.Length() == 0) failures.Add("arrière : braquage sans crémaillère");

            // E4 : équilibre statique et raideur de roue.
            double share = front ? specs.FrontWeightDistribution : 1 - specs.FrontWeightDistribution;
            double load = specs.MassKg * VehicleSpecs.Gravity * share / 2 - (specs.GetUnsprungWheel(front)?.MassKg ?? 0f) * VehicleSpecs.Gravity;
            double staticForce = axle.SpringTravelForce(in left);
            Console.WriteLine($"  banc train nouveau, E4 {name} : charge statique {F(load, "F0")} N, force du ressort au repos {F(staticForce, "F0")} N");
            Near(failures, $"{name} : équilibre statique (N)", staticForce, load, 5e-3);
            double heaveStiffness = 0;
            foreach (float c in new[] { reference - .01f, reference, reference + .01f })
            {
                axle.SampleWheel(false, c, out KinematicPose p, out _);
                axle.TravelTangent(in p, 0, out float stiffness, out _);
                double analytic = p.SpringRatio * p.SpringRatio * (SpringAnalytic(in coil, axle.DroopLengthMeters - p.SpringLengthMeters + 5e-5) - SpringAnalytic(in coil, axle.DroopLengthMeters - p.SpringLengthMeters - 5e-5)) / 1e-4 +
                    coil.AntiRollRateNPerMeter * p.AntiRollRatio * p.AntiRollRatio;
                if (c == reference) heaveStiffness = stiffness;
                Near(failures, $"{name} : raideur de roue à {(c - reference) * 1e3:F0} mm (N/m)", stiffness, analytic, 2e-2);
            }
            Console.WriteLine($"  banc train nouveau, E4 {name} : raideur de roue au repos {F(heaveStiffness / 1e3, "F1")} kN/m (ressort seul {F(coil.SpringRateNPerMeter / 1e3, "F1")} kN/m au combiné)");

            // E5 : barre antiroulis, nulle en pompage pur, 2 k r² δ en roulis.
            float delta = .005f;
            axle.SampleWheel(false, reference, out KinematicPose pw, out _);
            axle.SampleWheel(true, reference, out KinematicPose po, out _);
            double springPart = pw.SpringRatio * SpringAnalytic(in coil, axle.DroopLengthMeters - pw.SpringLengthMeters);
            double heave = axle.TravelForce(in pw, reference, in po, reference, 0, 1e-3f, 20f) - springPart;
            axle.SampleWheel(false, reference + delta, out KinematicPose bump, out _);
            axle.SampleWheel(true, reference - delta, out KinematicPose droop, out _);
            double springBump = bump.SpringRatio * SpringAnalytic(in coil, axle.DroopLengthMeters - bump.SpringLengthMeters);
            double roll = axle.TravelForce(in bump, reference + delta, in droop, reference - delta, 0, 1e-3f, 20f) - springBump;
            double rollAnalytic = coil.AntiRollRateNPerMeter * bump.AntiRollRatio * (bump.AntiRollRatio * delta + droop.AntiRollRatio * delta);
            Console.WriteLine($"  banc train nouveau, E5 {name} : barre {F(coil.AntiRollRateNPerMeter / 1e3, "F1")} kN/m au lien, effort en pompage {F(heave, "F3")} N, en roulis ±5 mm {F(roll, "F2")} N (analytique {F(rollAnalytic, "F2")} N)");
            if (Math.Abs(heave) > 1e-2 + 1e-5 * load) failures.Add($"{name} : la barre agit en pompage pur ({heave:G4} N)");
            Near(failures, $"{name} : effort de barre en roulis (N)", roll, rollAnalytic, 1e-3);

            // E12 : amortisseur à vitesse imposée (dt court, roue lourde : l'implicite s'efface) et butée.
            foreach (double speed in new[] { -.5, -.05, .01, .1, .3, .7 })
            {
                double travelSpeed = speed;
                double total = axle.TravelForce(in pw, reference, in po, reference, (float)travelSpeed, 1e-9f, 1e6f) - springPart;
                double ratio = pw.SpringRatio, expected = DamperAnalytic(in coil, ratio * travelSpeed) * ratio * ratio * travelSpeed;
                Near(failures, $"{name} : effort d'amortisseur à {speed} m/s (N)", total, expected, 1e-3);
                if (total * speed < 0) failures.Add($"{name} : l'amortisseur fournit de l'énergie à {speed} m/s");
            }
            LawChecks(failures, $"{name} (combiné)", in coil);
        }
        Verify("banc train nouveau", failures);
    }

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
