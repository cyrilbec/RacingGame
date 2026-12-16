using RacingGame.Physics;
using RacingGame.Physics.Components.Chassis;

namespace RacingGame.Harness;

/// <summary>
/// Mesures du mode nouveau pour la verticale (contrat C3, cas V1 à V8, K1, K1b) : chaque cas appelle les primitives de
/// <see cref="VerticalDynamics"/> que le solveur utilise à l'étape 9 (roue en Euler linéairement implicite, châssis en Euler
/// semi-implicite), après la référence analytique de <see cref="PhysiqueAnalytique"/>. Les fixtures sont celles du contrat.
/// </summary>
public static partial class PhysiqueModeleScenarios
{
    private const double G = PhysiqueAnalytique.G;
    private static readonly int[] RatesHz = [400, 1000, 2000];

    private static void Verify(string cas, List<string> failures)
    {
        if (failures.Count > 0) throw new InvalidOperationException($"{cas} : {string.Join(" ; ", failures)}");
    }

    private static void Near(List<string> failures, string name, double actual, double expected, double relative)
    {
        if (!(Math.Abs(actual - expected) <= relative * Math.Abs(expected)))
            failures.Add($"{name} : {actual:G6} au lieu de {expected:G6} (tolérance {relative:P2})");
    }

    /// <summary>Coin du contrat : caisse (semi-implicite) sur ressort et amortisseur, roue (implicite) sur pneu radial. Hauteurs en m, vers le haut, depuis le contact du pneu non écrasé.</summary>
    private struct Coin
    {
        public double Sprung, Unsprung, Ks, Cs, Kz, Cz;
        public double Xs, Vs, Xu, Vu;

        public static Coin Standard(double cs = PhysiqueAnalytique.CoinSpringDamping, double cz = PhysiqueAnalytique.CoinTireDamping) => new()
        {
            Sprung = PhysiqueAnalytique.CoinSprungKg, Unsprung = PhysiqueAnalytique.CoinUnsprungKg, Ks = PhysiqueAnalytique.CoinSpringN,
            Cs = cs, Kz = PhysiqueAnalytique.CoinTireN, Cz = cz
        };

        public double TireCompression => -Xu;
        public double SpringCompression => Xu - Xs;

        public void Equilibrium()
        {
            Xu = -(Sprung + Unsprung) * G / Kz;
            Xs = Xu - Sprung * G / Ks;
            Vs = Vu = 0;
        }

        public void Step(double dt)
        {
            double spring = Ks * (Xu - Xs) + Cs * (Vu - Vs);
            double tire = VerticalDynamics.TireForce(Kz, 0, Cz, -Xu, -Vu);
            bool contact = tire > 0;
            double bodyForce = spring - Sprung * G;
            double wheelForce = tire - spring - Unsprung * G;
            double stiffness = Ks + (contact ? Kz : 0), damping = Cs + (contact ? Cz : 0);
            Vu += VerticalDynamics.ImplicitSpeedChange(Unsprung, wheelForce, Vu, damping, stiffness, dt);
            Xu += dt * Vu;
            Vs += dt * bodyForce / Sprung;
            Xs += dt * Vs;
        }
    }

    public static void V1Mesure()
    {
        List<string> failures = [];
        foreach (int hz in RatesHz)
        {
            double dt = 1d / hz;
            Coin coin = Coin.Standard();
            coin.Equilibrium();
            double xuEquilibrium = coin.Xu, xsEquilibrium = coin.Xs;
            for (int i = 0; i < 5 * hz; i++) coin.Step(dt);
            Near(failures, $"équilibre tenu, pneu à {hz} Hz (mm)", coin.TireCompression * 1e3, 10.951, .01);
            Near(failures, $"équilibre tenu, ressort à {hz} Hz (mm)", coin.SpringCompression * 1e3, 19.613, .01);
            if (Math.Abs(coin.Xu - xuEquilibrium) > 1e-9 || Math.Abs(coin.Xs - xsEquilibrium) > 1e-9)
                failures.Add($"{hz} Hz : l'équilibre dérive ({coin.Xu - xuEquilibrium:E2} m)");
            // Lâchée sans précontrainte : la caisse et la roue se posent sur les valeurs statiques.
            Coin dropped = Coin.Standard();
            for (int i = 0; i < 5 * hz; i++) dropped.Step(dt);
            Near(failures, $"posée, pneu à {hz} Hz (mm)", dropped.TireCompression * 1e3, 10.951, .01);
            Near(failures, $"posée, ressort à {hz} Hz (mm)", dropped.SpringCompression * 1e3, 19.613, .01);
        }
        Verify("V1", failures);
    }

    /// <summary>Mode propre du coin non amorti (g inclus : on part de l'équilibre) : forme <c>(x_s, x_u) = (1, 1 − ω² m_s / k_s)</c>.</summary>
    private static double MeasuredPeriod(int hz, double modeHz, bool wheel)
    {
        Coin coin = Coin.Standard(cs: 0, cz: 0);
        coin.Equilibrium();
        double omega = 2 * Math.PI * modeHz, amplitude = 1e-4;
        double shapeWheel = 1 - omega * omega * coin.Sprung / coin.Ks;
        coin.Xs += amplitude; coin.Xu += amplitude * shapeWheel;
        double dt = 1d / hz, previous = 0, first = double.NaN, last = double.NaN;
        int crossings = 0, wanted = 3;
        double equilibriumWheel = coin.Xu - amplitude * shapeWheel, equilibriumBody = coin.Xs - amplitude;
        for (int i = 1; i <= 20 * hz && crossings <= wanted; i++)
        {
            coin.Step(dt);
            double signal = wheel ? coin.Xu - equilibriumWheel : coin.Xs - equilibriumBody;
            if (i > 1 && previous < 0 && signal >= 0)
            {
                double t = (i - 1 + -previous / (signal - previous)) * dt;
                if (crossings == 0) first = t; else last = t;
                crossings++;
            }
            previous = signal;
        }
        if (crossings < 3) throw new InvalidOperationException($"V2 : {crossings} passages seulement à {hz} Hz (mode {modeHz:F2} Hz).");
        return (last - first) / (crossings - 1);
    }

    public static void V2Mesure()
    {
        List<string> failures = [];
        (double low, double high) = PhysiqueAnalytique.CoinModes();
        foreach (int hz in RatesHz)
        {
            double tolerance = hz switch { 400 => .03, 1000 => .01, _ => .005 };
            Near(failures, $"période basse à {hz} Hz (ms)", MeasuredPeriod(hz, low, wheel: false) * 1e3, 346.43, tolerance);
            Near(failures, $"période haute à {hz} Hz (ms)", MeasuredPeriod(hz, high, wheel: true) * 1e3, 55.05, tolerance);
        }
        Verify("V2", failures);
    }

    public static void V3Mesure()
    {
        List<string> failures = [];
        const double mass = 15, stiffness = 2.4e6;
        foreach ((int hz, double expected) in new[] { (1000, 0.2267), (2000, 0.6756) })
        {
            double dt = 1d / hz, q = 1e-3, v = 0, e0 = .5 * stiffness * q * q, previous = e0;
            bool increased = false;
            for (int i = 0; i < 10; i++)
            {
                v += VerticalDynamics.ImplicitSpeedChange(mass, -stiffness * q, v, 0, stiffness, dt);
                q += dt * v;
                double energy = .5 * mass * v * v + .5 * stiffness * q * q;
                increased |= energy > previous;
                previous = energy;
            }
            Near(failures, $"énergie après 10 pas à {hz} Hz", previous / e0, expected, .001);
            if (increased) failures.Add($"l'énergie croît à {hz} Hz");
        }
        Verify("V3", failures);
    }

    public static void V4Mesure()
    {
        List<string> failures = [];
        const double mass = 20, kz = 300e3, drop = .05;
        foreach (int hz in new[] { 400, 1000 })
        {
            double dt = 1d / hz, x = drop, v = 0, e0 = mass * G * drop;
            double fallTime = double.NaN, impact = double.NaN, entry = double.NaN, contactTime = double.NaN, minForce = 0, apex = double.NaN;
            bool inContact = false, left = false;
            for (int i = 0; i < 2 * hz; i++)
            {
                double tire = VerticalDynamics.TireForce(kz, 0, 0, -x, -v);
                if (tire > 0 && !inContact) { inContact = true; fallTime = i * dt; impact = -v; }
                minForce = Math.Min(minForce, tire);
                v += VerticalDynamics.ImplicitSpeedChange(mass, tire - mass * G, v, 0, tire > 0 ? kz : 0, dt);
                double before = x;
                x += dt * v;
                // Entrée et sortie du contact : passage de x par 0, interpolé linéairement dans le pas.
                if (double.IsNaN(entry) && before > 0 && x <= 0) entry = (i + before / (before - x)) * dt;
                else if (!double.IsNaN(entry) && !left && before <= 0 && x > 0) { contactTime = (i + -before / (x - before)) * dt - entry; left = true; }
                if (left && v <= 0) { apex = mass * G * x; break; }
            }
            double tolerance = hz == 1000 ? 1e-3 : 2.5e-3;
            if (!(Math.Abs(fallTime - .10098) <= tolerance)) failures.Add($"{hz} Hz : chute {fallTime * 1e3:F2} ms au lieu de 100,98 ms (± {tolerance * 1e3:F1})");
            Near(failures, $"vitesse d'impact à {hz} Hz (m/s)", impact, 0.990, .03);
            Near(failures, $"durée de contact à {hz} Hz (ms)", contactTime * 1e3, 25.65, .12);
            if (minForce < 0) failures.Add($"{hz} Hz : Fz négatif ({minForce})");
            if (!(apex <= e0)) failures.Add($"{hz} Hz : l'énergie après rebond ({apex:F4} J) dépasse l'énergie initiale ({e0:F4} J)");
        }
        Verify("V4", failures);
    }

    /// <summary>Train lié sur appui rigide : pompage et barre couplent les deux roues (matrice <c>[[kd, ko], [ko, kd]]</c>).</summary>
    private static (double Left, double Right) PairSettled(double ks, double kh, double ka, double mrs, double mrh, double mra,
        double forceLeft, double forceRight, double dt)
    {
        const double mass = 20, damping = 2000;
        double diagonal = mrs * mrs * ks + mrh * mrh * kh / 4 + mra * mra * ka, off = mrh * mrh * kh / 4 - mra * mra * ka;
        double qLeft = 0, qRight = 0, vLeft = 0, vRight = 0;
        for (int i = 0; i < (int)(3 / dt); i++)
        {
            double fLeft = forceLeft - diagonal * qLeft - off * qRight - damping * vLeft;
            double fRight = forceRight - diagonal * qRight - off * qLeft - damping * vRight;
            (double dLeft, double dRight) = VerticalDynamics.ImplicitPairSpeedChange(mass, fLeft, fRight, vLeft, vRight, damping, diagonal, off, dt);
            vLeft += dLeft; vRight += dRight;
            qLeft += dt * vLeft; qRight += dt * vRight;
        }
        return (qLeft, qRight);
    }

    public static void V5Mesure()
    {
        List<string> failures = [];
        Near(failures, "K_h (kN/m)", VerticalDynamics.HeaveStiffness(150e3, 1, 50e3, 1) / 1e3, 175, .001);
        Near(failures, "K_r (kN/m)", VerticalDynamics.RollStiffness(150e3, 1, 60e3, .8) / 1e3, 226.8, .001);
        foreach (int hz in new[] { 1000, 2000 })
        {
            double dt = 1d / hz;
            (double heave, _) = PairSettled(150e3, 50e3, 60e3, 1, 1, .8, 1000, 1000, dt);
            (double rollLeft, double rollRight) = PairSettled(150e3, 50e3, 60e3, 1, 1, .8, 1000, -1000, dt);
            Near(failures, $"pompage à {hz} Hz (mm)", heave * 1e3, 5.714, .001);
            Near(failures, $"roulis à {hz} Hz (mm)", rollLeft * 1e3, 4.409, .001);
            Near(failures, $"roulis, roue opposée à {hz} Hz (mm)", -rollRight * 1e3, 4.409, .001);
            // Cause attendue d'un chemin incomplet : sans élément de pompage, K_h retombe à k_s.
            (double withoutHeave, _) = PairSettled(150e3, 0, 60e3, 1, 1, .8, 1000, 1000, dt);
            if (Math.Abs(withoutHeave * 1e3 - 1000d / 150e3 * 1e3) > 1e-3 * 6.667)
                failures.Add($"{hz} Hz : sans pompage, déflexion {withoutHeave * 1e3:F3} mm au lieu de 6,667 mm");
        }
        Verify("V5", failures);
    }

    public static void V6Mesure()
    {
        List<string> failures = [];
        Near(failures, "butée à 5 mm (N)", VerticalDynamics.BumpStopForce(2e5, 5e9, 0, .005, 0), 1625, .001);
        Near(failures, "terme linéaire (N)", VerticalDynamics.BumpStopForce(2e5, 0, 0, .005, 0), 1000, .001);
        Near(failures, "terme cubique (N)", VerticalDynamics.BumpStopForce(0, 5e9, 0, .005, 0), 625, .001);
        if (VerticalDynamics.BumpStopForce(2e5, 5e9, 50, -.001, 0) != 0) failures.Add("la butée pousse avant d'être atteinte");
        if (VerticalDynamics.BumpStopForce(2e5, 5e9, 1e6, .005, -10) != 0) failures.Add("la butée tire (effort négatif)");
        double numeric = (VerticalDynamics.BumpStopForce(2e5, 5e9, 0, .005 + 1e-7, 0) - VerticalDynamics.BumpStopForce(2e5, 5e9, 0, .005 - 1e-7, 0)) / 2e-7;
        Near(failures, "tangente (N/m)", VerticalDynamics.BumpStopTangent(2e5, 5e9, .005), numeric, 1e-4);
        Verify("V6", failures);
    }

    public static void V7Mesure()
    {
        List<string> failures = [];
        double downforce = VerticalDynamics.Downforce(1.225, 3.0, 60);
        Near(failures, "appui (N)", downforce, 6615, .005);
        foreach (int hz in new[] { 1000, 2000 })
        {
            double perWheel = downforce * .45 / 2;
            (double compression, _) = PairSettled(150e3, 50e3, 60e3, 1, 1, .8, perWheel, perWheel, 1d / hz);
            Near(failures, $"compression avant à {hz} Hz (mm)", compression * 1e3, 8.505, .005);
        }
        Verify("V7", failures);
    }

    /// <summary>Aéro lue sur la pose du début du pas : l'appui dépend de la hauteur de caisse <c>h_n</c> et de la vitesse du pas.</summary>
    private static double AeroForceAtStepStart(double rideHeightAtStart, double speed) =>
        VerticalDynamics.Downforce(1.225, 3.0 * (1 + 2 * (.05 - rideHeightAtStart)), speed);

    public static void V8Mesure()
    {
        List<string> failures = [];
        foreach (int hz in new[] { 1000, 2000 })
        {
            double dt = 1d / hz;
            double[] forces = new double[2];
            double[] poses = new double[2];
            for (int run = 0; run < 2; run++)
            {
                double height = .05, velocity = 0, speed = 0, damping = 3000, stiffness = 175e3 * 2, mass = run == 0 ? 300 : 900;
                for (int step = 0; step < 200; step++)
                {
                    if (step == 100) speed = 60;
                    double force = AeroForceAtStepStart(height, speed);
                    if (step == 100) forces[run] = force;
                    velocity += dt * (-force - stiffness * (height - .05) - damping * velocity) / mass;
                    height += dt * velocity;
                    if (step == 100) poses[run] = height;
                }
            }
            if (forces[0] != forces[1]) failures.Add($"{hz} Hz : l'effort du pas de l'échelon dépend de la pose de fin de pas ({forces[0]:F3} contre {forces[1]:F3} N)");
            if (poses[0] == poses[1]) failures.Add($"{hz} Hz : les deux essais n'ont pas la même pose de fin de pas, l'essai ne distingue rien");
            Near(failures, $"effort de l'échelon à {hz} Hz (N)", forces[0], AeroForceAtStepStart(.05, 60), 1e-12);
        }
        Verify("V8", failures);
    }

    public static void K1Mesure()
    {
        List<string> failures = [];
        double epsilon = 4 * Math.PI / 180;
        Near(failures, "anti-plongée outboard (%)", VerticalDynamics.AntiDive(epsilon, 2.7, .48, .62) * 100, 24.4, .01);
        Near(failures, "anti-plongée symétrique (%)", VerticalDynamics.AntiDive(-epsilon, 2.7, .48, .62) * 100, -24.4, .01);
        Verify("K1", failures);
    }

    public static void K1bMesure()
    {
        List<string> failures = [];
        double epsilon = 4 * Math.PI / 180;
        const double torque = 1850;
        (double outUpright, double outChassis) = VerticalDynamics.BrakeTorqueReaction(torque, inboard: false);
        (double inUpright, double inChassis) = VerticalDynamics.BrakeTorqueReaction(torque, inboard: true);
        Near(failures, "somme des réactions outboard (N·m)", outUpright + outChassis, torque, .001);
        Near(failures, "somme des réactions inboard (N·m)", inUpright + inChassis, torque, .001);
        if (outChassis != 0 || inUpright != 0) failures.Add("couple compté deux fois (une composante devrait être nulle)");
        double outboard = VerticalDynamics.AntiDive(epsilon, 2.7, .48, .62);
        double inboard = VerticalDynamics.AntiDiveInboard(epsilon, 2.7, .48, .62, .33);
        double part = Math.Tan(epsilon) * (.33 / .48) * .62;
        Near(failures, "anti-plongée inboard (%)", inboard * 100, (outboard - part) * 100, .001);
        if (!(inboard < outboard)) failures.Add("le frein embarqué ne retranche aucune part du couple");
        Verify("K1b", failures);
    }
}
