namespace RacingGame.Physics.Headless;

/// <summary>
/// Références analytiques du plan 109 (contrats C3 et C5 de docs/plans/etudes/migration-physique, matrice de
/// docs/plans/109-migration-parc-physique/contrat-parc.md). Formules fermées, sans appel au solveur : elles fixent les
/// valeurs attendues des scénarios « parc : » et sont contrôlées contre les chiffres figés des contrats (ou, pour les
/// fixtures ajoutées par le prompt 01, contre un calcul indépendant du dépôt) avant toute mesure. Fichier intouchable pour
/// les prompts 02 à 08 : une valeur ou une tolérance ne se modifie jamais, la mesure se corrige à la source.
/// </summary>
internal static class ParcAnalytique
{
    // ---- Trains indépendants (prompt 02) -----------------------------------------------------------------------------------

    /// <summary>
    /// TR1 pushrod/pullrod : le ressort suit le basculeur. Course de la tringle par course de roue 0,85, bras de tringle 50 mm,
    /// bras de ressort 40 mm, ressort 80 kN/m : <c>MR_s = 0,85 × 40/50 = 0,68</c>, raideur à la roue <c>k_s MR_s² = 36 992 N/m</c>.
    /// </summary>
    internal static void TR1()
    {
        PhysiqueAnalytique.Ecarts e = new("TR1");
        const double ks = 80e3, pushPerWheel = .85, pushArm = .050, springArm = .040;
        double mr = pushPerWheel * springArm / pushArm;
        e.Near("rapport de levier MR_s", mr, .68, 1e-9);
        e.Near("raideur à la roue (N/m)", ks * mr * mr, 36992, 1e-6);
        e.Verify();
    }

    /// <summary>TR2 MacPherson : le ressort est coaxial à la jambe inclinée de 12° sur la course de roue, <c>MR_s = cos 12°</c>.</summary>
    internal static void TR2()
    {
        PhysiqueAnalytique.Ecarts e = new("TR2");
        const double ks = 150e3;
        double mr = Math.Cos(12 * Math.PI / 180);
        e.Near("rapport de levier MR_s", mr, .97815, 1e-5);
        e.Near("raideur à la roue (N/m)", ks * mr * mr, 143516, 1e-5);
        e.Verify();
    }

    /// <summary>
    /// TR3 multibras (K&amp;C paramétrique) : double triangle dont les bras convergent à l'intérieur. Bras inférieur
    /// (0,20 ; 0,14) → (0,70 ; 0,10), bras supérieur (0,30 ; 0,30) → (0,62 ; 0,34) en (latéral ; hauteur) depuis l'axe, contact au sol à
    /// 0,75 m : centre instantané (−0,5195 ; 0,1976), centre de roulis à 0,1167 m (droite contact → centre instantané coupée à l'axe).
    /// </summary>
    internal static void TR3()
    {
        PhysiqueAnalytique.Ecarts e = new("TR3");
        (double x, double y) ic = Intersection((.20, .14), (.70, .10), (.30, .30), (.62, .34));
        e.Near("centre instantané : latéral (m)", ic.x, -.5195, 1e-3);
        e.Near("centre instantané : hauteur (m)", ic.y, .1976, 1e-3);
        double rollCenter = 0 + (ic.y - 0) * (0 - .75) / (ic.x - .75);
        e.Near("centre de roulis (m)", rollCenter, .1167, 5e-3);
        e.Verify();
    }

    private static (double X, double Y) Intersection((double X, double Y) a1, (double X, double Y) a2, (double X, double Y) b1, (double X, double Y) b2)
    {
        double d = (a1.X - a2.X) * (b1.Y - b2.Y) - (a1.Y - a2.Y) * (b1.X - b2.X);
        double ca = a1.X * a2.Y - a1.Y * a2.X, cb = b1.X * b2.Y - b1.Y * b2.X;
        return ((ca * (b1.X - b2.X) - (a1.X - a2.X) * cb) / d, (ca * (b1.Y - b2.Y) - (a1.Y - a2.Y) * cb) / d);
    }

    /// <summary>TR4 anti-cabrage (traction arrière, bras tirés de ε = 3°) : <c>AS = tan ε × (l / h) × 1,0</c> = 29,5 %.</summary>
    internal static void TR4()
    {
        PhysiqueAnalytique.Ecarts e = new("TR4");
        double antiSquat = Math.Tan(3 * Math.PI / 180) * (2.7 / .48) * 1.0;
        e.Near("anti-cabrage (%)", antiSquat * 100, 29.48, 1e-3);
        e.Verify();
    }

    /// <summary>TR5 effort de levage : <c>F_j = F_y h_rc / t</c> pour 6 000 N sur l'essieu, centre de roulis à 80 mm, voie 1,6 m = 300 N.</summary>
    internal static void TR5()
    {
        PhysiqueAnalytique.Ecarts e = new("TR5");
        e.Near("effort de levage (N)", 6000 * .08 / 1.6, 300, 1e-9);
        e.Verify();
    }

    /// <summary>
    /// TR6 amortisseur asymétrique à quatre pentes (E12) : compression 3 000 / 1 200 N·s/m, détente 6 000 / 2 400 N·s/m,
    /// vitesse de coude 0,05 m/s. À 0,2 m/s : <c>3 000 × 0,05 + 1 200 × 0,15</c> = 330 N et <c>6 000 × 0,05 + 2 400 × 0,15</c> = 660 N.
    /// </summary>
    internal static void TR6()
    {
        PhysiqueAnalytique.Ecarts e = new("TR6");
        static double Force(double v, double low, double high, double knee) => Math.Min(v, knee) * low + Math.Max(0, v - knee) * high;
        e.Near("compression à 0,2 m/s (N)", Force(.2, 3000, 1200, .05), 330, 1e-9);
        e.Near("détente à 0,2 m/s (N)", Force(.2, 6000, 2400, .05), 660, 1e-9);
        e.Near("continuité au coude, compression (N)", Force(.05, 3000, 1200, .05), 150, 1e-9);
        e.Is("détente plus raide que la compression", Force(.2, 6000, 2400, .05) > Force(.2, 3000, 1200, .05));
        e.Verify();
    }

    // ---- Trains liés (prompt 11) -------------------------------------------------------------------------------------------

    /// <summary>K2 poutre : <c>k_t (q_G − q_D) / t²</c> = 45 000 × 0,010 / 2,25 = 200 N par roue, sens opposés ; nulle à débattements égaux.</summary>
    internal static void K2()
    {
        PhysiqueAnalytique.Ecarts e = new("K2");
        const double kt = 45000, t = 1.5;
        e.Near("effort par roue (N)", kt * .010 / (t * t), 200, 1e-9);
        e.Near("effort à débattements égaux (N)", kt * 0 / (t * t), 0, 1e-9);
        e.Verify();
    }

    /// <summary>
    /// K3 Panhard incliné : extrémités à 0,28 m (essieu) et 0,34 m (caisse), longueur 1,2 m. Centre de roulis = hauteur moyenne
    /// 0,31 m ; déplacement latéral par pompage = (écart de projection à +50 mm moins écart à −50 mm) / 2 = 2,5 mm (signe : vers le
    /// côté de la caisse).
    /// </summary>
    internal static void K3()
    {
        PhysiqueAnalytique.Ecarts e = new("K3");
        const double length = 1.2, axleHeight = .28, bodyHeight = .34;
        static double Span(double dh) => length * Math.Cos(Math.Asin((bodyHeight - (axleHeight + dh)) / length));
        e.Near("centre de roulis (m)", (axleHeight + bodyHeight) / 2, .31, 1e-9);
        e.Near("déplacement latéral par ±50 mm de pompage (mm)", (Span(.05) - Span(-.05)) / 2 * 1e3, 2.5, 3e-3);
        e.Verify();
    }

    /// <summary>
    /// KL1 compatibilité du débattement de part et d'autre : <c>|q_G − q_D| ≤ torsion maximale</c> ; pour un maximum de 25 mm, une
    /// demande de 40 mm est ramenée à 25 mm (butée par impulsion), une demande de 10 mm est conservée.
    /// </summary>
    internal static void KL1()
    {
        PhysiqueAnalytique.Ecarts e = new("KL1");
        static double Clamp(double d, double max) => Math.Clamp(d, -max, max);
        e.Near("demande de 40 mm (mm)", Clamp(.040, .025) * 1e3, 25, 1e-9);
        e.Near("demande de 10 mm (mm)", Clamp(.010, .025) * 1e3, 10, 1e-9);
        e.Near("demande de −40 mm (mm)", Clamp(-.040, .025) * 1e3, -25, 1e-9);
        e.Verify();
    }

    // ---- Compliance (prompt 12) --------------------------------------------------------------------------------------------

    /// <summary>K4 compliance : <c>δ_ss = C_t F_y</c> = 3,5e-6 × 4 000 = 0,014 rad (0,80°), 63,2 % à τ_c = 20 ms, saturation à 0,05 rad.</summary>
    internal static void K4()
    {
        PhysiqueAnalytique.Ecarts e = new("K4");
        double ss = 3.5e-6 * 4000;
        e.Near("δ_ss (rad)", ss, .014, 1e-9);
        e.Near("δ_ss (°)", ss * 180 / Math.PI, .80, 5e-3);
        e.Near("δ(τ_c) / δ_ss", 1 - Math.Exp(-1), .632, 1e-3);
        e.Near("δ à Fy = 0", 0, 0, 1e-9);
        e.Is("saturation du pincement de 0,05 rad hors d'atteinte à 4 000 N", ss < .05);
        e.Near("effort saturant le pincement (N)", .05 / 3.5e-6, 14285.7, 1e-4);
        e.Verify();
    }

    // ---- Phénomènes étendus (prompts 03 et 04) -----------------------------------------------------------------------------

    /// <summary>P1 un nœud : <c>τ = C/G</c> = 20 s, <c>T_∞ = T_air + P/G</c> = 35 °C, <c>ΔT(20 s) = 15 (1 − e⁻¹)</c> = 9,482 °C.</summary>
    internal static void P1()
    {
        PhysiqueAnalytique.Ecarts e = new("P1");
        const double c = 2000, g = 100, power = 1500, air = 20;
        e.Near("τ (s)", c / g, 20, 1e-9);
        e.Near("T_∞ (°C)", air + power / g, 35, 1e-9);
        e.Near("ΔT(20 s) (°C)", power / g * (1 - Math.Exp(-1)), 9.482, 1e-3);
        e.Verify();
    }

    /// <summary>P2 système isolé : <c>T_eq = Σ C T / Σ C</c> = (2 000 × 100 + 14 000 × 20) / 16 000 = 30 °C.</summary>
    internal static void P2()
    {
        PhysiqueAnalytique.Ecarts e = new("P2");
        double sum = 2000 * 100 + 6000 * 20 + 8000 * 20, capacity = 16000;
        e.Near("T_eq (°C)", sum / capacity, 30, 1e-9);
        e.Verify();
    }

    /// <summary>P3 pression : <c>p = p_0 (T_g + 273,15)/(T_0 + 273,15)</c> avec <c>p_0</c> absolue = 1,8 + 1,01325 bar.</summary>
    internal static void P3()
    {
        PhysiqueAnalytique.Ecarts e = new("P3");
        const double p0 = 1.8 + 1.01325;
        static double Gauge(double gas) => p0 * (gas + 273.15) / (20 + 273.15) - 1.01325;
        e.Near("gaz à 80 °C (bar)", Gauge(80), 2.376, 1e-3);
        e.Near("pneu froid à 35 °C (bar)", Gauge(35), 1.944, 1e-3);
        e.Near("gaz à 20 °C (bar)", Gauge(20), 1.8, 1e-9);
        e.Verify();
    }

    /// <summary>P4 plat : <c>profondeur = min(taux × énergie, plafond)</c> avec 10 mm/MJ et 3 mm : 2,0 mm à 0,2 MJ, 3,0 mm à 0,5 MJ.</summary>
    internal static void P4()
    {
        PhysiqueAnalytique.Ecarts e = new("P4");
        static double Depth(double mj) => Math.Min(10 * mj, 3);
        e.Near("0,2 MJ (mm)", Depth(.2), 2.0, 1e-9);
        e.Near("0,5 MJ (mm)", Depth(.5), 3.0, 1e-9);
        double stepwise = 0;
        for (int i = 0; i < 1000; i++) stepwise += .2 / 1000;
        e.Near("somme des pas = énergie totale (MJ)", stepwise, .2, 1e-6);
        e.Verify();
    }

    /// <summary>
    /// P5 aquaplanage : <c>v_on = 1,76 √p</c> (p = 240 kPa) = 27,27 m/s ; <c>h_eff = max(0, h − k_d φ_v d_t)</c> pour h = 2 mm, k_d = 1,
    /// φ_v = 0,2, d_t = 6 mm : 0,8 mm (slick : 2,0 mm) ; facteurs à λ_h = 0,5 : adhérence 0,575, chasse 0,6.
    /// </summary>
    internal static void P5()
    {
        PhysiqueAnalytique.Ecarts e = new("P5");
        e.Near("v_on (m/s)", 1.76 * Math.Sqrt(240), 27.27, 1e-3);
        e.Near("h_eff pneu pluie (mm)", Math.Max(0, 2 - 1 * .2 * 6), .8, 1e-9);
        e.Near("h_eff slick (mm)", Math.Max(0, 2 - 1 * .2 * 0), 2.0, 1e-9);
        e.Near("facteur d'adhérence", 1 - .85 * .5, .575, 1e-9);
        e.Near("facteur de chasse", 1 - .8 * .5, .6, 1e-9);
        e.Verify();
    }

    /// <summary>
    /// P6 sable sec (Wong) : <c>τ = (c + σ tan φ)(1 − e^(−j/K))</c> = 46,87 kPa ; Bekker <c>z = (p / (k_c/b + k_φ))^(1/n)</c> = 83,7 mm ;
    /// traînée de compactage <c>R_c = p b z / (n + 1)</c> = 1 195 N par roue de 0,3 m de large (traînée dissipative, ajoutée par la fixture).
    /// </summary>
    internal static void P6()
    {
        PhysiqueAnalytique.Ecarts e = new("P6");
        const double c = 1.04, phi = 28 * Math.PI / 180, k = .025, sigma = 100, j = .05;
        const double n = 1.1, kc = .99, kPhi = 1528.43, b = .3, p = 100;
        e.Near("τ (kPa)", (c + sigma * Math.Tan(phi)) * (1 - Math.Exp(-j / k)), 46.87, 1e-3);
        double z = Math.Pow(p / (kc / b + kPhi), 1 / n);
        e.Near("z (mm)", z * 1e3, 83.7, 1e-3);
        e.Near("traînée de compactage (N)", p * 1e3 * b * z / (n + 1), 1195, 1e-3);
        e.Verify();
    }

    /// <summary>
    /// SU2 film variable (zéro à 3 mm) : <c>h_eff</c> croît avec le film, vaut 0 à film nul (résultat égal au sec) et le facteur
    /// d'adhérence <c>1 − 0,85 λ_h</c> décroît de 1 à 0,15 de λ_h = 0 à 1.
    /// </summary>
    internal static void SU2()
    {
        PhysiqueAnalytique.Ecarts e = new("SU2");
        double previous = -1;
        foreach (double h in new[] { 0, .0005, .001, .002, .003 })
        {
            double heff = Math.Max(0, h - 1 * .2 * .006);
            e.Is($"h_eff croissant à {h * 1e3:F1} mm", heff >= previous);
            previous = heff;
        }
        e.Near("h_eff à film nul (m)", Math.Max(0, 0 - 1 * .2 * .006), 0, 1e-12);
        e.Near("adhérence à λ_h = 1", 1 - .85 * 1, .15, 1e-9);
        e.Verify();
    }

    /// <summary>
    /// SU4 neige et glace : bornes publiées du coefficient de pneu (littérature de la glace et de la neige tassée) :
    /// glace de 0,03 à 0,15 près de 0 °C et croissante vers le froid ; neige de 0,10 à 0,35. Estimation (confiance <c>estimate</c>).
    /// </summary>
    internal static (double Min, double Max) IceNearZero => (.03, .15);

    internal static (double Min, double Max) Snow => (.10, .35);

    // ---- Capteurs de montes (prompt 05 à 07) -------------------------------------------------------------------------------

    /// <summary>
    /// MO1 diagonaux : carcasse plus souple que le radial à même taille (<c>c_py</c> plus faible), donc longueur de relaxation
    /// <c>σ = C_α / c_y</c> plus longue ; poussée de carrossage plus forte. Rapport relatif imposé à la fixture : <c>c_y</c> du diagonal =
    /// 0,6 × radial ; σ du diagonal = σ du radial / 0,6.
    /// </summary>
    internal static void MO1()
    {
        PhysiqueAnalytique.Ecarts e = new("MO1");
        const double ca = 99.98e3, cyRadial = 250e3, ratio = .6;
        double sigmaRadial = ca / cyRadial, sigmaDiagonal = ca / (cyRadial * ratio);
        e.Near("σ radial (m)", sigmaRadial, .39992, 1e-4);
        e.Near("σ diagonal / σ radial", sigmaDiagonal / sigmaRadial, 1 / ratio, 1e-9);
        e.Verify();
    }
}
