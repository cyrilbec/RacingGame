namespace RacingGame.Physics.Headless;

/// <summary>
/// Valeurs de référence du plan 108 (contrats C2 à C4 de docs/plans/etudes/migration-physique) recalculées ici par des formules
/// fermées, sans appeler le solveur : elles fixent le résultat attendu des scénarios « physique : … » et sont elles-mêmes
/// contrôlées contre les chiffres figés des contrats (une erreur de formule échoue avant toute mesure du mode nouveau).
/// </summary>
internal static class PhysiqueAnalytique
{
    internal const double G = 9.80665;

    /// <summary>Collecte d'écarts : un libellé et une tolérance relative par valeur.</summary>
    internal sealed class Ecarts(string cas)
    {
        private readonly List<string> _failures = [];

        public void Near(string name, double actual, double expected, double relativeTolerance)
        {
            if (Math.Abs(actual - expected) > relativeTolerance * Math.Abs(expected))
                _failures.Add($"{name} : {actual:G6} au lieu de {expected:G6} (tolérance {relativeTolerance:P2})");
        }

        public void Is(string name, bool condition)
        {
            if (!condition) _failures.Add(name);
        }

        public void Verify()
        {
            if (_failures.Count > 0)
                throw new InvalidOperationException($"{cas} : référence analytique incohérente avec le contrat : {string.Join(" ; ", _failures)}");
        }
    }

    // ---- C3 : verticale, suspension, aéro ------------------------------------------------------------------------------

    internal const double CoinSprungKg = 300, CoinUnsprungKg = 35, CoinTireN = 300e3, CoinSpringN = 150e3, CoinSpringDamping = 4500, CoinTireDamping = 200;

    /// <summary>Modes propres du coin sans amortissement : racines de m_s m_u ω⁴ − (m_s (k_s + k_z) + m_u k_s) ω² + k_s k_z = 0.</summary>
    internal static (double LowHz, double HighHz) CoinModes()
    {
        double a = CoinSprungKg * CoinUnsprungKg;
        double b = CoinSprungKg * (CoinSpringN + CoinTireN) + CoinUnsprungKg * CoinSpringN;
        double c = CoinSpringN * CoinTireN;
        double root = Math.Sqrt(b * b - 4 * a * c);
        return (Math.Sqrt((b - root) / (2 * a)) / (2 * Math.PI), Math.Sqrt((b + root) / (2 * a)) / (2 * Math.PI));
    }

    /// <summary>
    /// Oscillateur m q̈ = −k q intégré comme le contrat C3 : Euler linéairement implicite, effort évalué à la position prédite
    /// q + dt q̇ (équivalent à l'Euler implicite, d'où la passivité). Retourne le rapport d'énergie après <paramref name="steps"/> pas.
    /// </summary>
    internal static double ImplicitEnergyRatio(double m, double k, double dt, int steps)
    {
        double q = 1e-3, v = 0, e0 = .5 * k * q * q;
        for (int i = 0; i < steps; i++)
        {
            v += dt * (-k * (q + dt * v)) / (m + dt * dt * k);
            q += dt * v;
        }
        return (.5 * m * v * v + .5 * k * q * q) / e0;
    }

    /// <summary>Même schéma, effort évalué en q seul (lecture littérale de Δq̇ = dt Q_n / (m + dt c + dt² k)) : non passif à 2 000 Hz.</summary>
    internal static double LiteralEnergyRatio(double m, double k, double dt, int steps)
    {
        double q = 1e-3, v = 0, e0 = .5 * k * q * q;
        for (int i = 0; i < steps; i++)
        {
            v += dt * (-k * q) / (m + dt * dt * k);
            q += dt * v;
        }
        return (.5 * m * v * v + .5 * k * q * q) / e0;
    }

    internal static void V1()
    {
        Ecarts e = new("V1");
        e.Near("compression du pneu (mm)", (CoinSprungKg + CoinUnsprungKg) * G / CoinTireN * 1e3, 10.951, .001);
        e.Near("compression du ressort (mm)", CoinSprungKg * G / CoinSpringN * 1e3, 19.613, .001);
        e.Verify();
    }

    internal static void V2()
    {
        Ecarts e = new("V2");
        (double low, double high) = CoinModes();
        e.Near("mode bas (Hz)", low, 2.887, .001);
        e.Near("mode haut (Hz)", high, 18.166, .001);
        e.Near("période basse (ms)", 1e3 / low, 346.43, .001);
        e.Near("période haute (ms)", 1e3 / high, 55.05, .001);
        e.Verify();
    }

    internal static void V3()
    {
        Ecarts e = new("V3");
        const double m = 15, k = 2.4e6;
        double omega = Math.Sqrt(k / m);
        e.Near("ω (rad/s)", omega, 400, 1e-9);
        e.Near("énergie à 1 000 Hz", ImplicitEnergyRatio(m, k, 1e-3, 10), 0.2267, .001);
        e.Near("énergie à 2 000 Hz", ImplicitEnergyRatio(m, k, 5e-4, 10), 0.6756, .001);
        e.Near("formule fermée à 1 000 Hz", Math.Pow(1 + Math.Pow(omega * 1e-3, 2), -10), ImplicitEnergyRatio(m, k, 1e-3, 10), 1e-9);
        e.Verify();
    }

    internal static void V4()
    {
        Ecarts e = new("V4");
        const double mass = 20, drop = .05, kz = 300e3;
        e.Near("temps de chute (ms)", Math.Sqrt(2 * drop / G) * 1e3, 100.98, .001);
        e.Near("vitesse d'impact (m/s)", Math.Sqrt(2 * G * drop), 0.990, .001);
        e.Near("durée de contact (ms)", Math.PI * Math.Sqrt(mass / kz) * 1e3, 25.65, .001);
        e.Verify();
    }

    internal static void V5()
    {
        Ecarts e = new("V5");
        const double ks = 150e3, kh = 50e3, ka = 60e3, mrs = 1, mrh = 1, mra = .8;
        double heave = mrs * mrs * ks + mrh * mrh * kh / 2;
        double roll = mrs * mrs * ks + 2 * mra * mra * ka;
        e.Near("K_h (kN/m)", heave / 1e3, 175, 1e-9);
        e.Near("K_h : déflexion sous 1 000 N (mm)", 1000 / heave * 1e3, 5.714, .001);
        e.Near("K_r (kN/m)", roll / 1e3, 226.8, 1e-9);
        e.Near("K_r : déflexion sous 1 000 N (mm)", 1000 / roll * 1e3, 4.409, .001);
        // Mise en évidence d'échec : sans élément de pompage, K_h retombe à k_s.
        e.Near("K_h sans élément de pompage (kN/m)", mrs * mrs * ks / 1e3, 150, 1e-9);
        e.Verify();
    }

    internal static void V6()
    {
        Ecarts e = new("V6");
        const double k1 = 2e5, k3 = 5e9, delta = .005;
        e.Near("terme linéaire (N)", k1 * delta, 1000, 1e-9);
        e.Near("terme cubique (N)", k3 * delta * delta * delta, 625, 1e-9);
        e.Near("butée (N)", k1 * delta + k3 * delta * delta * delta, 1625, .001);
        e.Verify();
    }

    internal static void V7()
    {
        Ecarts e = new("V7");
        double downforce = .5 * 1.225 * 3.0 * 60 * 60;
        e.Near("appui (N)", downforce, 6615, .005);
        e.Near("compression avant (mm)", downforce * .45 / 2 / 175e3 * 1e3, 8.505, .005);
        e.Verify();
    }

    internal static void K1()
    {
        Ecarts e = new("K1");
        double antiDive = Math.Tan(4 * Math.PI / 180) * (2.7 / .48) * .62;
        e.Near("anti-plongée (%)", antiDive * 100, 24.4, .01);
        e.Verify();
    }

    // ---- C4 : tangent, carcasse, retour de force ----------------------------------------------------------------------

    internal const double WheelFz = 3180, WheelMu = 1.0, WheelC = 250e3, WheelCornering = 100e3, WheelVn = .1;

    /// <summary>Courbe d'adhérence F = μ Fz (3u − 3u² + u³), inversée par bissection.</summary>
    internal static double BrushUtilisation(double force, double fz, double mu)
    {
        double low = 0, high = 1;
        for (int i = 0; i < 80; i++)
        {
            double u = (low + high) / 2;
            if (mu * fz * (3 * u - 3 * u * u + u * u * u) < force) low = u; else high = u;
        }
        return (low + high) / 2;
    }

    internal static void T1()
    {
        Ecarts e = new("T1");
        double theta = Math.Atan(.0672);
        double perWheel = 1300 * G * Math.Sin(theta) / 4;
        e.Near("θ (°)", theta * 180 / Math.PI, 3.844, .001);
        e.Near("effort par roue (N)", perWheel, 213.70, .001);
        double u = BrushUtilisation(213.70, WheelFz, WheelMu);
        e.Near("u", u, 0.02292, .005);
        e.Near("F_lin (N)", u * 3 * WheelMu * WheelFz, 218.67, .005);
        e.Near("e (mm)", u * 3 * WheelMu * WheelFz / WheelC * 1e3, 0.875, .005);
        e.Verify();
    }

    /// <summary>Déflexion de carcasse à la mise à jour exacte de C4, pour <paramref name="vr"/> et <paramref name="vs"/> constants.</summary>
    internal static double CarcassDeflection(double vr, double vs, double time, double dt, double cornering = WheelCornering)
    {
        double kv = cornering / (vr + WheelVn), tau = kv / WheelC, ess = kv * vs / WheelC, e = 0;
        int steps = (int)Math.Round(time / dt);
        for (int i = 0; i < steps; i++) e = ess + (e - ess) * Math.Exp(-dt / tau);
        return e;
    }

    internal static void T2()
    {
        Ecarts e = new("T2");
        double sigma = WheelCornering / WheelC, tau = sigma / (20 + WheelVn);
        e.Near("σ (m)", sigma, 0.4, 1e-9);
        e.Near("τ (ms)", tau * 1e3, 19.90, .001);
        e.Near("e_ss (mm)", sigma * .05 / (20 + WheelVn) * 1e3, 0.995, .001);
        foreach (int hz in new[] { 400, 1000, 2000 })
        {
            double ess = sigma * .05 / (20 + WheelVn);
            double dt = 1.0 / hz, time = Math.Round(tau / dt) * dt;
            double reached = CarcassDeflection(20, .05, time, dt) / ess;
            e.Near($"63,2 % à τ ({hz} Hz)", reached, 1 - Math.Exp(-time / tau), 1e-9);
        }
        e.Verify();
    }

    internal static void T2b()
    {
        Ecarts e = new("T2b");
        double deflection = CarcassDeflection(0, .01, .1, 1e-3);
        e.Near("e à l'arrêt (mm)", deflection * 1e3, 0.988, .01);
        e.Near("∫ v_s dt (mm)", .01 * .1 * 1e3, 1.0, 1e-9);
        e.Verify();
    }

    internal static void T3()
    {
        Ecarts e = new("T3");
        double held = Math.Atan(.9 * WheelMu), sliding = Math.Atan(1.1 * WheelMu);
        e.Near("pente retenue (°)", held * 180 / Math.PI, 41.99, .001);
        e.Near("pente glissante (°)", sliding * 180 / Math.PI, 47.73, .001);
        e.Near("V(3 s) en glissement (m/s)", G * Math.Cos(sliding) * (Math.Tan(sliding) - WheelMu) * 3, 1.98, .01);
        e.Verify();
    }

    internal static void T4()
    {
        Ecarts e = new("T4");
        double gain = 1 / (1 + 3.5e-6 * 100e3);
        e.Near("gain établi", gain, 0.7407, .001);
        e.Near("variation (%)", (gain - 1) * 100, -25.9, .01);
        e.Verify();
    }

    internal static void T5()
    {
        Ecarts e = new("T5");
        e.Near("angle C_x = 120 kN (°)", Math.Atan2(100e3 * .4, 120e3 * .3) * 180 / Math.PI, 48.01, .001);
        e.Near("angle C_x = C_y (°)", Math.Atan2(.4, .3) * 180 / Math.PI, 53.13, .001);
        e.Verify();
    }

    internal static void T6()
    {
        Ecarts e = new("T6");
        e.Near("poussée de carrossage (N)", 2.5 * .05 * WheelFz, 397.5, .001);
        e.Verify();
    }

    /// <summary>Couple colonne par travail virtuel pour deux roues avant symétriques (une contribution par effort).</summary>
    internal static double ColumnTorque(double wheelMoment, double lateralForce, double mechanicalTrail) =>
        0.0191 * 6.667 * 2 * (wheelMoment + lateralForce * mechanicalTrail);

    internal static void T7()
    {
        Ecarts e = new("T7");
        e.Near("couple colonne, M_z seul (N·m)", ColumnTorque(60, 0, 0), 15.28, .005);
        e.Near("couple colonne avec F_y (N·m)", ColumnTorque(60, 4000, .02), 35.65, .005);
        e.Near("miroir : signe inversé", ColumnTorque(-60, -4000, .02), -35.65, .005);
        e.Verify();
    }

    /// <summary>Assistance A(T) = 0,6 T jusqu'à 8 N·m puis 4,8 + 0,2 (T − 8) ; Newton partant de T_col / (1 + A'(0)).</summary>
    internal static (double Torque, double Assist, int Iterations) AssistedTorque(double columnTorque)
    {
        static double A(double t) => Math.Abs(t) <= 8 ? .6 * t : Math.Sign(t) * (4.8 + .2 * (Math.Abs(t) - 8));
        static double dA(double t) => Math.Abs(t) <= 8 ? .6 : .2;
        double torque = columnTorque / (1 + dA(0));
        int iterations = 0;
        while (iterations < 2 && Math.Abs(torque + A(torque) - columnTorque) > 1e-4)
        {
            torque -= (torque + A(torque) - columnTorque) / (1 + dA(torque));
            iterations++;
        }
        return (torque, A(torque), iterations);
    }

    internal static void T8()
    {
        Ecarts e = new("T8");
        (double torque, double assist, int iterations) = AssistedTorque(15.28);
        // Le contrat arrondit à 1e-3 N·m : tolérance 5e-4 N·m sur ses valeurs ; le résidu de Newton (1e-4) est vérifié ci-dessous.
        e.Near("T_bt (N·m)", torque, 10.067, 5e-4 / 10.067);
        e.Near("A (N·m)", assist, 5.213, 5e-4 / 5.213);
        e.Near("T_bt + A = T_col (N·m)", torque + assist, 15.28, 1e-4 / 15.28);        e.Is($"au plus 2 itérations (obtenu {iterations})", iterations <= 2);
        e.Verify();
    }

    internal static void T9()
    {
        Ecarts e = new("T9");
        e.Near("M_ψ saturé (N·m)", 2.0 / 3 * WheelMu * WheelFz * .06, 127.2, .001);
        e.Verify();
    }

    internal static void T10()
    {
        Ecarts e = new("T10");
        double a = Math.Sqrt(2 * .33 * .011);
        e.Near("a (m)", a, 0.0852, .005);
        e.Near("C_α (kN/rad)", 2 * 6.886e6 * a * a / 1e3, 99.98, .005);
        e.Near("t_0 (mm)", a / 3 * 1e3, 28.40, .005);
        e.Verify();
    }

    // ---- C2 : planification des adversaires à 550 Hz -----------------------------------------------------------------

    /// <summary>
    /// Planification entière indépendante de l'implémentation : <c>acc += F_adv ; si acc ≥ F_joueur : acc −= F_joueur, avancer</c>,
    /// phase initiale <c>(i × 618) mod F_joueur</c>. Rend, par tick, le nombre de voitures avancées et pour chacune le
    /// <c>dt</c> exact en ticks.
    /// </summary>
    internal static (int[] CarsPerTick, int[] StepsPerCar, int[] DtTicksHistogram, int MaxDtTicks) Schedule(int playerHz, int opponents, int ticks)
    {
        int rate = Math.Min(550, playerHz);
        int[] acc = new int[opponents], last = new int[opponents], steps = new int[opponents], perTick = new int[ticks];
        int[] histogram = new int[8];
        int maxDt = 0;
        for (int i = 0; i < opponents; i++) acc[i] = (int)((long)i * 618 % playerHz);
        for (int tick = 1; tick <= ticks; tick++)
            for (int i = 0; i < opponents; i++)
            {
                acc[i] += rate;
                if (acc[i] < playerHz) continue;
                acc[i] -= playerHz;
                int dt = tick - last[i];
                last[i] = tick;
                steps[i]++;
                perTick[tick - 1]++;
                histogram[Math.Min(dt, histogram.Length - 1)]++;
                maxDt = Math.Max(maxDt, dt);
            }
        return (perTick, steps, histogram, maxDt);
    }
}
