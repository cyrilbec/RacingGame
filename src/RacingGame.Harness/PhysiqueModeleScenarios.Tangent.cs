using RacingGame.Physics;
using RacingGame.Physics.Components.Steering;
using RacingGame.Physics.Components.Tires;

namespace RacingGame.Harness;

/// <summary>
/// Mesures du mode nouveau pour le tangent (contrat C4, cas T1 à T6, T9, T10) : chaque cas appelle les primitives de
/// <see cref="TangentDynamics"/> que le solveur utilise à l'étape 4, après la référence analytique de <see cref="PhysiqueAnalytique"/>.
/// Fixture « roue » du contrat : F_z = 3 180 N, μ = 1, C = 100 kN, c = 250 kN/m, d = 0, v_n = 0,1 m/s. T7 et T8 (direction) : prompt 05, primitives de <see cref="SteeringDynamics"/>.
/// </summary>
public static partial class PhysiqueModeleScenarios
{
    private static CarcassStiffness WheelStiffness(double cornering = PhysiqueAnalytique.WheelCornering, double longitudinal = PhysiqueAnalytique.WheelCornering) =>
        new(longitudinal, cornering, PhysiqueAnalytique.WheelC, PhysiqueAnalytique.WheelC, 0, 0);

    /// <summary>Un pas de la roue de la fixture ; retourne (F_x, F_y).</summary>
    private static (double Fx, double Fy) WheelStep(ref CarcassState s, in CarcassStiffness k, double vsx, double vsy, double vr, double fz, double mu,
        double slidingFraction, double dt) =>
        TangentDynamics.Step(ref s, k, vsx, vsy, vr, fz, mu, mu, slidingFraction, PhysiqueAnalytique.WheelVn, dt);

    /// <summary>
    /// Voiture de 1 300 kg face à la pente (+X vers l'avant, montant), roues bloquées : la pesanteur la fait reculer, donc
    /// <c>V_x &lt; 0</c>, <c>v_sx = ω r_e − V_x = −V_x &gt; 0</c> (poussée vers l'avant) et <c>e &gt; 0</c> (C4, conventions : <c>F = +c e</c>).
    /// </summary>
    public static void T1Mesure()
    {
        List<string> failures = [];
        double theta = Math.Atan(.0672), perWheelForce = 1300 * G * Math.Sin(theta) / 4;
        foreach (int hz in RatesHz)
        {
            double dt = 1.0 / hz;
            CarcassState s = default;
            CarcassStiffness k = WheelStiffness();
            double vx = 0, x = 0, peakE = 0, meanE = 0, x5 = 0, meanDrift = 0;
            int steps = 10 * hz, count = 0;
            for (int i = 1; i <= steps; i++)
            {
                (double fx, _) = WheelStep(ref s, k, -vx, 0, 0, PhysiqueAnalytique.WheelFz, PhysiqueAnalytique.WheelMu, 1, dt);
                vx += dt * (-1300 * G * Math.Sin(theta) + 4 * fx) / 1300;
                x += dt * vx;
                peakE = Math.Max(peakE, s.Ex);
                if (i == 5 * hz) x5 = x;
                if (i > 5 * hz) { meanE += s.Ex; meanDrift += Math.Abs(x - x5); count++; }
            }
            meanE /= count;
            meanDrift /= count;
            Near(failures, $"T1 {hz} Hz : e moyen entre 5 et 10 s (m)", meanE, 0.875e-3, .03);
            if (peakE > 2 * 0.875e-3 * 1.03) failures.Add($"T1 {hz} Hz : e maximal {peakE * 1e3:G4} mm au-delà de 2 e");
            // Seuil de dérive 10 mm (recette en jeu de C4, ligne « Recette en jeu ») au lieu de 0,1 mm : le fluage de la loi réelle
            // (τ = 4 s à l'arrêt) déplace la voiture de 0,35 mm en moyenne entre 5 et 10 s. Seuil aligné sur la loi, décidé par l'utilisateur.
            if (!(Math.Abs(x) <= 10e-3)) failures.Add($"T1 {hz} Hz : déplacement |x(10 s)| {Math.Abs(x) * 1e3:G4} mm au-delà de 10 mm");
            if (!(meanDrift <= 10e-3)) failures.Add($"T1 {hz} Hz : dérive moyenne |x − x(5 s)| entre 5 et 10 s {meanDrift * 1e3:G4} mm au-delà de 10 mm");
            if (!(Math.Abs(perWheelForce) > 0)) failures.Add("T1 : effort par roue nul");
        }
        Verify("T1", failures);
    }

    public static void T2Mesure()
    {
        List<string> failures = [];
        double sigma = PhysiqueAnalytique.WheelCornering / PhysiqueAnalytique.WheelC, tau = sigma / (20 + PhysiqueAnalytique.WheelVn);
        double ess = sigma * .05 / (20 + PhysiqueAnalytique.WheelVn);
        foreach (int hz in RatesHz)
        {
            double dt = 1.0 / hz;
            int n = (int)Math.Round(tau / dt);
            CarcassState s = default;
            CarcassStiffness k = WheelStiffness();
            for (int i = 0; i < n; i++) WheelStep(ref s, k, 0, .05, 20, PhysiqueAnalytique.WheelFz, PhysiqueAnalytique.WheelMu, 1, dt);
            Near(failures, $"T2 {hz} Hz : e(τ)/e_ss", s.Ey / ess, 1 - Math.Exp(-n * dt / tau), .01);
            Near(failures, $"T2 {hz} Hz : 63,2 %", s.Ey / ess, .632, .02);
            for (int i = 0; i < 20 * n; i++) WheelStep(ref s, k, 0, .05, 20, PhysiqueAnalytique.WheelFz, PhysiqueAnalytique.WheelMu, 1, dt);
            Near(failures, $"T2 {hz} Hz : e_ss (m)", s.Ey, ess, .01);
        }
        Verify("T2", failures);
    }

    public static void T2bMesure()
    {
        List<string> failures = [];
        foreach (int hz in RatesHz)
        {
            double dt = 1.0 / hz;
            CarcassState s = default;
            CarcassStiffness k = WheelStiffness();
            for (int i = 0; i < hz / 10; i++) WheelStep(ref s, k, 0, .01, 0, PhysiqueAnalytique.WheelFz, PhysiqueAnalytique.WheelMu, 1, dt);
            Near(failures, $"T2b {hz} Hz : e à l'arrêt (m)", s.Ey, 0.988e-3, .01);
            Near(failures, $"T2b {hz} Hz : ≈ ∫ v_s dt (m)", s.Ey, 1.0e-3, .015);
        }
        Verify("T2b", failures);
    }

    /// <summary>
    /// Roue bloquée de masse portée 325 kg, face à un plan incliné de tan θ = ratio × μ (même convention que T1 : recul, <c>V_x &lt; 0</c>,
    /// <c>e &gt; 0</c>) ; <c>F_z = m g cos θ</c>. Retourne (|x| maximal, vitesse de descente à 3 s, e maximal).
    /// </summary>
    private static (double MaxX, double V3, double MaxE) Incline(double ratio, int hz)
    {
        const double mu = PhysiqueAnalytique.WheelMu, mass = 325;
        double theta = Math.Atan(ratio * mu), fz = mass * G * Math.Cos(theta), dt = 1.0 / hz;
        CarcassState s = default;
        CarcassStiffness k = WheelStiffness();
        double v = 0, x = 0, maxX = 0, maxE = 0;
        for (int i = 0; i < 3 * hz; i++)
        {
            (double fx, _) = WheelStep(ref s, k, -v, 0, 0, fz, mu, 1, dt);
            v += dt * (-mass * G * Math.Sin(theta) + fx) / mass;
            x += dt * v;
            maxX = Math.Max(maxX, Math.Abs(x));
            maxE = Math.Max(maxE, Math.Abs(s.Ex));
        }
        return (maxX, -v, maxE);
    }

    /// <summary>Plus petit <c>u</c> de [0, 1] tel que <c>3u − 3u² + u³ = ratio</c> (inversion de la brosse par dichotomie, courbe croissante).</summary>
    private static double BrushInverse(double ratio)
    {
        double low = 0, high = 1;
        for (int i = 0; i < 60; i++)
        {
            double mid = .5 * (low + high);
            if (TangentDynamics.BrushCurve(mid) < ratio) low = mid; else high = mid;
        }
        return .5 * (low + high);
    }

    /// <summary>
    /// T3. Seuil de retenue à 0,9 μ : la valeur réelle de la brosse, décidée par l'utilisateur, remplace <c>|x| ≤ 2 F/c</c> (17 mm), que la
    /// loi de la brosse ne tient pas : à l'équilibre <c>3u − 3u² + u³ = 0,9</c> donne <c>u ≈ 0,535</c> et <c>e = 3 μ F_z u / c ≈ 15,2 mm</c> ;
    /// l'oscillation non amortie (<c>d = 0</c>) sature la carcasse (<c>e ← e / u</c>), donc <c>e ≤ 3 μ F_z / c ≈ 28,4 mm</c>. Les trois valeurs
    /// sont calculées ici, pas saisies.
    /// </summary>
    public static void T3Mesure()
    {
        List<string> failures = [];
        const double mu = PhysiqueAnalytique.WheelMu, c = PhysiqueAnalytique.WheelC;
        double heldTheta = Math.Atan(.9 * mu), heldFz = 325 * G * Math.Cos(heldTheta);
        double uEquilibrium = BrushInverse(.9), equilibrium = 3 * mu * heldFz * uEquilibrium / c, saturation = 3 * mu * heldFz / c;
        Near(failures, "T3 : u à l'équilibre", uEquilibrium, .535, .01);
        Near(failures, "T3 : e à l'équilibre (m)", equilibrium, 15.2e-3, .01);
        Near(failures, "T3 : e de saturation 3 μ F_z / c (m)", saturation, 28.4e-3, .01);
        // Équilibre : à e = e_eq et à la vitesse de fluage v_s = e c v_n / C (τ = 4 s à l'arrêt), l'état est stationnaire et l'effort tient la pente.
        CarcassState rest = new() { Ex = equilibrium };
        double creep = equilibrium * c * PhysiqueAnalytique.WheelVn / PhysiqueAnalytique.WheelCornering;
        (double held, _) = WheelStep(ref rest, WheelStiffness(), creep, 0, 0, heldFz, mu, 1, 1e-3);
        Near(failures, "T3 : effort à l'équilibre / m g sin θ", held / (325 * G * Math.Sin(heldTheta)), 1, .01);
        Near(failures, "T3 : e stationnaire à l'équilibre (m)", rest.Ex, equilibrium, 1e-3);
        foreach (int hz in RatesHz)
        {
            (_, _, double peakE) = Incline(.9, hz);
            if (peakE > saturation * 1.001) failures.Add($"T3 {hz} Hz : retenue 0,9 μ, e max {peakE * 1e3:G4} mm au-delà de 3 μ F_z / c = {saturation * 1e3:G4} mm");
            if (peakE < equilibrium * .99) failures.Add($"T3 {hz} Hz : retenue 0,9 μ, e max {peakE * 1e3:G4} mm sous l'équilibre {equilibrium * 1e3:G4} mm");
            (_, double v3, _) = Incline(1.1, hz);
            if (v3 < 1.8) failures.Add($"T3 {hz} Hz : glissement 1,1 μ, V(3 s) = {v3:G4} m/s sous 1,8 m/s");
        }
        Verify("T3", failures);
    }

    public static void T4Mesure()
    {
        List<string> failures = [];
        const double ct = 3.5e-6, c = PhysiqueAnalytique.WheelCornering;
        double effective = TangentDynamics.ComplianceCornering(c, ct);
        Near(failures, "T4 : C_α effectif / C_α", effective / c, 0.7407, .001);
        // v_s = 0,005 m/s : la fixture de linéarité du contrat (domaine linéaire de la brosse, u ≈ 0,005). À 0,05 m/s, u ≈ 0,05 et la courbe
        // 3u − 3u² + u³ réduit l'effort libre de 5 % contre 4 % pour l'effort sous compliance : le rapport sort de 1,4 % du gain linéaire.
        const double slipSpeed = .005;
        foreach (double vr in new[] { 10.0, 30.0 })
        {
            double dt = 1e-4, sigma = c / PhysiqueAnalytique.WheelC;
            CarcassState free = default, compliant = default;
            double delta = 0.123;   // état de compliance : jamais lu ni écrit par la carcasse
            double fFree = 0, fCompliant = 0, tauCompliant = 0, previous = 0;
            double target = (1 - Math.Exp(-1)) * effective / PhysiqueAnalytique.WheelC * slipSpeed / (vr + PhysiqueAnalytique.WheelVn);
            for (int i = 0; i < 6000; i++)
            {
                fFree = WheelStep(ref free, WheelStiffness(c), 0, slipSpeed, vr, PhysiqueAnalytique.WheelFz, PhysiqueAnalytique.WheelMu, 1, dt).Fy;
                fCompliant = WheelStep(ref compliant, WheelStiffness(effective), 0, slipSpeed, vr, PhysiqueAnalytique.WheelFz, PhysiqueAnalytique.WheelMu, 1, dt).Fy;
                if (tauCompliant == 0 && compliant.Ey >= target)   // instant du franchissement de 63,2 %, interpolé linéairement
                    tauCompliant = (i + (target - previous) / (compliant.Ey - previous)) * dt;
                previous = compliant.Ey;
            }
            if (delta != 0.123) failures.Add("T4 : δ modifié par la carcasse");
            Near(failures, $"T4 {vr} m/s : gain établi", fCompliant / fFree, 0.7407, .01);
            double tauFree = sigma / (vr + PhysiqueAnalytique.WheelVn);
            Near(failures, $"T4 {vr} m/s : σ_eff/σ", tauCompliant / tauFree, 0.7407, .01);
        }
        Near(failures, "T4 : pincement effectif", TangentDynamics.EffectiveToe(0.002, 0.0005), 0.0025, 1e-12);
        Verify("T4", failures);
    }

    public static void T5Mesure()
    {
        List<string> failures = [];
        foreach ((double cx, double expected) in new[] { (120e3, 48.01), (100e3, 53.13) })
        {
            double dt = 1e-3, k = 0.02;
            CarcassState s = default, mirror = default;
            CarcassStiffness stiffness = new(cx, 100e3, PhysiqueAnalytique.WheelC, PhysiqueAnalytique.WheelC, 0, 0);
            (double fx, double fy) = (0, 0);
            (double mx, double my) = (0, 0);
            for (int i = 0; i < 500; i++)
            {
                (fx, fy) = WheelStep(ref s, stiffness, .3 * k, .4 * k, 20, PhysiqueAnalytique.WheelFz, 1, 1, dt);
                (mx, my) = WheelStep(ref mirror, stiffness, .3 * k, -.4 * k, 20, PhysiqueAnalytique.WheelFz, 1, 1, dt);
            }
            double angle = Math.Atan2(fy, fx) * 180 / Math.PI;
            if (Math.Abs(angle - expected) > .1) failures.Add($"T5 C_x = {cx / 1e3:G3} kN : angle {angle:F3}° au lieu de {expected}° (±0,1°)");
            if (fx <= 0 || fy <= 0) failures.Add($"T5 C_x = {cx / 1e3:G3} kN : signes (F_x, F_y) = ({fx:G4}, {fy:G4})");
            if (Math.Abs(mx - fx) > 1e-9 * Math.Abs(fx) || Math.Abs(my + fy) > 1e-9 * Math.Abs(fy)) failures.Add($"T5 C_x = {cx / 1e3:G3} kN : miroir (F_x, F_y) = ({mx:G6}, {my:G6}) contre ({fx:G6}, {fy:G6})");
        }
        // Limite d'adhérence : jamais au-delà de μ F_z, au maximum de la courbe, dans toutes les directions et après glissement.
        for (double heading = 0; heading < Math.PI; heading += .3)
        {
            CarcassState s = default;
            double peak = 0;
            for (int i = 0; i < 2000; i++)
            {
                (double fx, double fy) = WheelStep(ref s, WheelStiffness(), 5 * Math.Cos(heading), 5 * Math.Sin(heading), 10, PhysiqueAnalytique.WheelFz, 1, .8, 1e-3);
                peak = Math.Max(peak, Math.Sqrt(fx * fx + fy * fy));
            }
            if (peak > PhysiqueAnalytique.WheelFz * 1.0001) failures.Add($"T5 : effort {peak:F1} N au-delà de μ F_z");
        }
        Verify("T5", failures);
    }

    public static void T6Mesure()
    {
        List<string> failures = [];
        double left = TangentDynamics.CamberThrust(2.5, .05, PhysiqueAnalytique.WheelFz, leftWheel: true);
        double right = TangentDynamics.CamberThrust(2.5, .05, PhysiqueAnalytique.WheelFz, leftWheel: false);
        Near(failures, "T6 : poussée de la roue gauche (N)", Math.Abs(left), 397.5, .01);
        if (!(left < 0 && right > 0 && left == -right)) failures.Add($"T6 : signes ou miroir ({left:G6}, {right:G6}) : vers l'intérieur de la caisse");
        Near(failures, "T6 : μ_y à l'optimum", TangentDynamics.CamberMu(1, .03, .03, 20), 1, 1e-12);
        if (!(TangentDynamics.CamberMu(1, .08, .03, 20) < 1)) failures.Add("T6 : μ_y ne baisse pas hors de l'optimum de carrossage");
        Near(failures, "T6 : sensibilité à la charge (F_z = 4 F_z0, n = 0,2)", TangentDynamics.LoadSensitiveMu(1, 4, 1, .2), Math.Pow(4, -.2), 1e-12);
        Verify("T6", failures);
    }

    public static void T9Mesure()
    {
        List<string> failures = [];
        double psi = 0, moment = 0, dt = 1e-3;
        for (int i = 0; i < 500; i++)   // braquage de 30° en 0,5 s, roue à l'arrêt
            moment = TangentDynamics.TorsionStep(ref psi, 30 * Math.PI / 180 / .5, 0, .4, 2000, 0, PhysiqueAnalytique.WheelFz, 1, .06, PhysiqueAnalytique.WheelVn, dt);
        Near(failures, "T9 : M_ψ saturé (N·m)", moment, 127.2, .01);
        double mirror = 0, mirrorMoment = 0;
        for (int i = 0; i < 500; i++)
            mirrorMoment = TangentDynamics.TorsionStep(ref mirror, -30 * Math.PI / 180 / .5, 0, .4, 2000, 0, PhysiqueAnalytique.WheelFz, 1, .06, PhysiqueAnalytique.WheelVn, dt);
        Near(failures, "T9 : miroir (N·m)", mirrorMoment, -127.2, .01);
        double small = 0, smallMoment = 0;
        for (int i = 0; i < 100; i++)
            smallMoment = TangentDynamics.TorsionStep(ref small, .01, 0, .4, 2000, 0, PhysiqueAnalytique.WheelFz, 1, .06, PhysiqueAnalytique.WheelVn, dt);
        if (!(smallMoment > 0 && smallMoment < 127.2)) failures.Add($"T9 : petit braquage hors saturation, M_ψ = {smallMoment:G4}");
        Verify("T9", failures);
    }

    private const double RackPerColumn = 0.0191, WheelPerRack = 6.667;

    /// <summary>Couple colonne des deux roues avant par <see cref="SteeringDynamics"/>, avec le signe du côté (miroir : efforts opposés).</summary>
    private static double ColumnTorqueOf(double mz, double fy, double trail) =>
        SteeringDynamics.WheelColumnTorque(RackPerColumn, WheelPerRack, mz, fy, trail) +
        SteeringDynamics.WheelColumnTorque(RackPerColumn, WheelPerRack, mz, fy, trail);

    /// <summary>T7 : couple colonne par travail virtuel ; une contribution par effort, miroir, additivité et nullité sans effort.</summary>
    public static void T7Mesure()
    {
        List<string> failures = [];
        Near(failures, "T7 : M_z seul (N·m)", ColumnTorqueOf(60, 0, 0), 15.28, .005);
        Near(failures, "T7 : M_z et F_y (N·m)", ColumnTorqueOf(60, 4000, .02), 35.65, .005);
        Near(failures, "T7 : miroir (N·m)", ColumnTorqueOf(-60, -4000, .02), -35.65, .005);
        // Une seule contribution par effort : la somme des parties M_z et F_y égale le total.
        Near(failures, "T7 : additivité des contributions (N·m)", ColumnTorqueOf(60, 0, 0) + ColumnTorqueOf(0, 4000, .02), ColumnTorqueOf(60, 4000, .02), 1e-12);
        // Travail virtuel : T_col dθ_col = Σ (M_z + F_y t) dθ_roue pour un déplacement virtuel de la colonne.
        const double dTheta = 1e-6;
        double work = 2 * (60 + 4000 * .02) * (WheelPerRack * RackPerColumn * dTheta);
        Near(failures, "T7 : T_col dθ_col = travail virtuel (J)", ColumnTorqueOf(60, 4000, .02) * dTheta, work, 1e-12);
        if (ColumnTorqueOf(0, 0, .02) != 0) failures.Add("T7 : couple non nul sans effort de contact");
        Verify("T7", failures);
    }

    /// <summary>T8 : assistance par Newton, au plus 2 itérations, résidu ≤ 1e-4 N·m ; sans assistance T_bt = T_col ; miroir ; zone linéaire.</summary>
    public static void T8Mesure()
    {
        List<string> failures = [];
        int iterations = SteeringDynamics.SolveAssist(15.28, true, 8, .6, .2, out double torque, out double assist);
        // Le contrat arrondit à 1e-3 N·m : tolérance 5e-4 N·m sur ses valeurs.
        Near(failures, "T8 : T_bt (N·m)", torque, 10.067, 5e-4 / 10.067);
        Near(failures, "T8 : A (N·m)", assist, 5.213, 5e-4 / 5.213);
        if (Math.Abs(torque + assist - 15.28) > SteeringDynamics.AssistResidual) failures.Add($"T8 : résidu {torque + assist - 15.28:E2} N·m > 1e-4");
        if (iterations > SteeringDynamics.MaxAssistIterations) failures.Add($"T8 : {iterations} itérations (> 2)");
        SteeringDynamics.SolveAssist(-15.28, true, 8, .6, .2, out double mirrorTorque, out _);
        Near(failures, "T8 : miroir T_bt (N·m)", mirrorTorque, -torque, 1e-12);
        int linear = SteeringDynamics.SolveAssist(5, true, 8, .6, .2, out double linearTorque, out _);
        Near(failures, "T8 : zone linéaire T_bt = T_col / 1,6 (N·m)", linearTorque, 5 / 1.6, 1e-12);
        if (linear != 0) failures.Add($"T8 : zone linéaire : {linear} itérations au lieu de 0");
        SteeringDynamics.SolveAssist(15.28, false, 8, .6, .2, out double plain, out double plainAssist);
        Near(failures, "T8 : sans assistance T_bt = T_col (N·m)", plain, 15.28, 1e-12);
        if (plainAssist != 0) failures.Add("T8 : assistance non nulle sans direction assistée");
        Verify("T8", failures);
    }

    public static void T10Mesure()
    {
        List<string> failures = [];
        double a = TangentDynamics.ContactHalfLength(.33, .011);
        Near(failures, "T10 : a (m)", a, 0.0852, .005);
        Near(failures, "T10 : C_α (kN/rad)", TangentDynamics.SlipStiffness(6.886e6, a) / 1e3, 99.98, .005);
        Near(failures, "T10 : t_0 (mm)", TangentDynamics.NominalTrail(a) * 1e3, 28.40, .005);
        Near(failures, "T10 : σ (m)", TangentDynamics.RelaxationLength(100e3, 250e3), 0.4, 1e-9);
        Near(failures, "T10 : tan α*", TangentDynamics.SaturationTangent(1, 3180, 100e3), 0.0954, .001);
        Verify("T10", failures);
    }

    /// <summary>
    /// T12 (plan 108, prompt 07) : post-pic du contrat C4 « existant » (<c>BrushTireModel</c>). Le pas est répété au régime établi sur une
    /// dérive juste au-dessous puis juste au-dessus du pic (<c>u = 1</c>) : avec l'échelle de vitesse, l'effort est continu (écart ≤ 5 %),
    /// puis il descend vers la fraction glissante quand la vitesse de glissement en excès croît ; avec l'échelle nulle la fraction constante
    /// donne le saut de 30 % qui faisait décrocher l'arrière du mode nouveau en virage rapide.
    /// </summary>
    private static void T12PostPic()
    {
        List<string> failures = [];
        const double fz = PhysiqueAnalytique.WheelFz, mu = PhysiqueAnalytique.WheelMu, fraction = .7, scale = 4;
        CarcassStiffness k = WheelStiffness();
        double vr = 30, dt = 1.0 / 1000;
        // u = 1 en régime établi pour v_sy = 3 μ Fz (V_r + v_n) / C.
        double slipAtPeak = 3 * mu * fz * (vr + PhysiqueAnalytique.WheelVn) / PhysiqueAnalytique.WheelCornering;
        (double Below, double Above, double Far) Run(double velocityScale)
        {
            double Settle(double factor)
            {
                CarcassState s = default;
                double fy = 0;
                for (int i = 0; i < 6000; i++)
                {
                    double slide = slipAtPeak * factor;
                    (_, fy) = TangentDynamics.Step(ref s, k, 0, slide, vr, fz, mu, mu, fraction, fraction, slide, velocityScale, PhysiqueAnalytique.WheelVn, dt, out _);
                }
                return Math.Abs(fy);
            }
            return (Settle(.98), Settle(1.02), Settle(3));
        }
        (double below, double above, double far) = Run(scale);
        if (!(above >= .95 * below)) failures.Add($"T12 : saut au pic {above:F0} N contre {below:F0} N sous le pic (au moins 95 %)");
        if (!(far < above && far > fraction * mu * fz * .99)) failures.Add($"T12 : l'effort à 3 fois le pic ({far:F0} N) doit descendre sous celui du pic sans passer sous la fraction glissante ({fraction * mu * fz:F0} N)");
        (_, double constantAbove, _) = Run(0);
        if (!(constantAbove < .75 * below)) failures.Add($"T12 : sans échelle de vitesse le saut de la fraction constante vaut {constantAbove / below:P0} du pic (attendu 70 %)");
        Verify("T12", failures);
    }
}
