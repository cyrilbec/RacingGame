namespace RacingGame.Physics.Components.Tires;

/// <summary>État de carcasse d'une roue (contrat C4) : déflexions longitudinale et latérale de l'empreinte (m) et torsion autour de la normale (rad).</summary>
internal struct CarcassState
{
    public double Ex, Ey, Psi;
}

/// <summary>Raideurs de la carcasse d'une roue : glissement <c>C</c> (N par unité de glissement) et carcasse <c>c</c> (N/m), amortissement <c>d</c> (N·s/m), par axe.</summary>
internal readonly record struct CarcassStiffness(double Cx, double Cy, double CarcassX, double CarcassY, double DampingX, double DampingY);

/// <summary>
/// Primitives du tangent du mode de calcul « nouveau » (contrat C4 du plan 107, étape 4 du pas de C2) : raideurs dérivées, carcasse à
/// états en mise à jour exacte (aucune itération), adhérence de brosse avec forces combinées sur l'ellipse, post-pic, torsion à l'arrêt,
/// sensibilité à la charge, carrossage et compliance de direction. Fonctions pures et sans allocation : le solveur et les scénarios
/// « physique : T… » appellent les mêmes lignes. ISO 8855 : +X avant, +Y gauche ; <c>v_sx = ω r_e − V_x</c>, <c>v_sy = −V_cy</c>.
/// </summary>
internal static class TangentDynamics
{
    /// <summary>Vitesse de régularisation <c>v_n</c> (m/s) du contrat, plage 0,05 à 0,3.</summary>
    public const double DefaultVn = .1;

    /// <summary>Constante <c>τ_c</c> (s) de retour de <c>e</c> et de <c>ψ</c> vers 0 sur une roue déchargée ; 20 ms, valeur du cas K4 de C5 (C6 n'en fixe pas d'autre).</summary>
    public const double UnloadedTau = .02;

    /// <summary>Demi-longueur d'empreinte <c>a = √(2 r ρ)</c> (rayon de roue et écrasement radial).</summary>
    public static double ContactHalfLength(double wheelRadius, double radialCompression) => Math.Sqrt(2d * wheelRadius * radialCompression);

    /// <summary>Raideur de glissement dérivée <c>C = 2 c_p a²</c> (<c>c_p</c> : raideur surfacique de la bande, N/m²).</summary>
    public static double SlipStiffness(double surfaceStiffness, double halfLength) => 2d * surfaceStiffness * halfLength * halfLength;

    /// <summary>Chasse nominale <c>t₀ = a / 3</c>.</summary>
    public static double NominalTrail(double halfLength) => halfLength / 3d;

    /// <summary>Longueur de relaxation <c>σ = C / c</c>.</summary>
    public static double RelaxationLength(double slipStiffness, double carcassStiffness) => slipStiffness / carcassStiffness;

    /// <summary>Angle de saturation <c>tan α* = 3 μ F_z / C_α</c>, dérivé, jamais saisi.</summary>
    public static double SaturationTangent(double mu, double fz, double corneringStiffness) => 3d * mu * fz / corneringStiffness;

    /// <summary><c>μ (F_z / F_z0)^−n</c> : sensibilité à la charge, multiplie <c>μ</c> avant l'étape de brosse.</summary>
    public static double LoadSensitiveMu(double mu, double fz, double nominalFz, double exponent) => mu * Math.Pow(fz / nominalFz, -exponent);

    /// <summary><c>μ_y (γ) = μ (1 − k_γ (γ − γ_opt)²)</c>, carrossage rentrant en rad.</summary>
    public static double CamberMu(double mu, double inwardCamber, double optimumCamber, double camberLoss)
    {
        double offset = inwardCamber - optimumCamber;
        return mu * Math.Max(0d, 1d - camberLoss * offset * offset);
    }

    /// <summary>Poussée de carrossage latérale <c>C_γ γ F_z</c> sur +Y : vers l'intérieur de la caisse, donc négative sur la roue gauche pour un carrossage rentrant positif.</summary>
    public static double CamberThrust(double thrustPerRad, double inwardCamber, double fz, bool leftWheel) =>
        (leftWheel ? -1d : 1d) * thrustPerRad * inwardCamber * fz;

    /// <summary>
    /// Couple d'alignement de carrossage <c>M_z = ∓ k_γ γ F_z (1 − s)</c> (ISO 8855, +Z vers le haut), <c>s</c> la saturation de l'empreinte (forme MF :
    /// le terme de carrossage s'efface quand la zone de glissement envahit l'empreinte). La poussée de carrossage s'applique derrière le centre
    /// de l'empreinte, comme l'effort latéral : sur la roue gauche (poussée vers −Y pour un carrossage rentrant) le couple est positif, sur la
    /// roue droite négatif, donc symétrique entre les deux côtés.
    /// </summary>
    public static double CamberAligningMoment(double armMeters, double inwardCamber, double fz, bool leftWheel, double saturation) =>
        (leftWheel ? 1d : -1d) * armMeters * inwardCamber * fz * (1d - Math.Clamp(saturation, 0d, 1d));

    /// <summary>Raideur de glissement effective sous compliance de direction : <c>C / (1 + C_t C)</c> ; <c>σ_eff</c> en suit le même facteur. L'état <c>δ</c> reste hors de <see cref="CarcassState"/>.</summary>
    public static double ComplianceCornering(double corneringStiffness, double steeringCompliance) =>
        corneringStiffness / (1d + steeringCompliance * corneringStiffness);

    /// <summary>Pincement effectif <c>toe + δ</c> (le recul et l'orientation seuls ; la souplesse latérale vit dans <c>e</c>).</summary>
    public static double EffectiveToe(double toe, double complianceDeflection) => toe + complianceDeflection;

    /// <summary>
    /// Mise à jour exacte d'une déflexion : <c>k_v = C/(V_r + v_n)</c>, <c>τ = (k_v + d)/c</c>, <c>e_ss = k_v v_s / c</c>,
    /// <c>e ← e_ss + (e − e_ss) exp(−dt/τ)</c>. Indépendante du pas pour une vitesse de glissement constante.
    /// </summary>
    public static double RelaxDeflection(double deflection, double slipSpeed, double rollingSpeed, double slipStiffness, double carcass,
        double damping, double vn, double dt)
    {
        double kv = slipStiffness / (rollingSpeed + vn), tau = (kv + damping) / carcass, steady = kv * slipSpeed / carcass;
        return steady + (deflection - steady) * Math.Exp(-dt / tau);
    }

    /// <summary>Roue déchargée : <c>e</c> (et <c>ψ</c>) revient vers 0 avec la constante <paramref name="unloadedTau"/> (C6).</summary>
    public static double ReleaseDeflection(double deflection, double unloadedTau, double dt) => deflection * Math.Exp(-dt / unloadedTau);

    /// <summary>Courbe d'adhérence normalisée <c>3u − 3u² + u³</c> pour <c>0 ≤ u ≤ 1</c>.</summary>
    public static double BrushCurve(double u) => u * (3d + u * (u - 3d));

    /// <summary>
    /// Étape 4 d'une roue : relaxe <c>e_x</c>, <c>e_y</c>, évalue <c>F_lin = c e + d ė</c>, puis la brosse combinée. <c>u &lt; 1</c> : adhérence,
    /// effort <c>μ F_z (3u − 3u² + u³)</c> porté par la direction de <c>F_lin</c> normalisée sur l'ellipse. <c>u ≥ 1</c> : glissement,
    /// <c>e ← e / u</c> et effort <c>μ_glissant F_z</c> (<paramref name="slidingFraction"/> × μ) le long de cette direction. Sortie : <c>(F_x, F_y)</c>.
    /// </summary>
    public static (double Fx, double Fy) Step(ref CarcassState state, in CarcassStiffness k, double slipSpeedX, double slipSpeedY,
        double rollingSpeed, double fz, double muX, double muY, double slidingFraction, double vn, double dt) =>
        Step(ref state, in k, slipSpeedX, slipSpeedY, rollingSpeed, fz, muX, muY, slidingFraction, vn, dt, out _);

    /// <summary>Même calcul que la surcharge sans <c>saturation</c>, avec en plus la saturation <c>min(u, 1)</c> (0 en adhérence pure, 1 en glissement) pour la chasse pneumatique.</summary>
    public static (double Fx, double Fy) Step(ref CarcassState state, in CarcassStiffness k, double slipSpeedX, double slipSpeedY,
        double rollingSpeed, double fz, double muX, double muY, double slidingFraction, double vn, double dt, out double saturation) =>
        Step(ref state, in k, slipSpeedX, slipSpeedY, rollingSpeed, fz, muX, muY, slidingFraction, slidingFraction, 0d, 0d, vn, dt, out saturation);

    /// <summary>
    /// Même calcul avec le post-pic existant (<c>BrushTireModel</c>) : au-delà de <c>u = 1</c> le frottement ne tombe pas d'un coup à la
    /// fraction glissante, il y descend avec la vitesse de glissement en excès <c>v_exc = v_glis (1 − 1/u)</c> :
    /// <c>μ_g = κ + (1 − κ) exp(−v_exc / v_ref)</c>, <c>κ</c> mélangeant la fraction latérale et la fraction longitudinale (blocage, patinage)
    /// selon la part de <c>F_lin</c> le long de x. Le pic reste continu en <c>u = 1</c>. <paramref name="velocityScale"/> ≤ 0 : fraction constante.
    /// </summary>
    public static (double Fx, double Fy) Step(ref CarcassState state, in CarcassStiffness k, double slipSpeedX, double slipSpeedY,
        double rollingSpeed, double fz, double muX, double muY, double slidingFraction, double longitudinalSlidingFraction,
        double slideSpeed, double velocityScale, double vn, double dt, out double saturation)
    {
        double oldX = state.Ex, oldY = state.Ey;
        state.Ex = RelaxDeflection(oldX, slipSpeedX, rollingSpeed, k.Cx, k.CarcassX, k.DampingX, vn, dt);
        state.Ey = RelaxDeflection(oldY, slipSpeedY, rollingSpeed, k.Cy, k.CarcassY, k.DampingY, vn, dt);
        double linX = k.CarcassX * state.Ex + k.DampingX * (state.Ex - oldX) / dt;
        double linY = k.CarcassY * state.Ey + k.DampingY * (state.Ey - oldY) / dt;
        double nx = linX / (3d * muX * fz), ny = linY / (3d * muY * fz);
        double u = Math.Sqrt(nx * nx + ny * ny);
        saturation = Math.Min(u, 1d);
        if (u <= 0d) return (0d, 0d);
        if (u < 1d)
        {
            double g = BrushCurve(u) / u;
            return (muX * fz * g * nx, muY * fz * g * ny);
        }
        state.Ex /= u;
        state.Ey /= u;
        double kinetic = slidingFraction;
        if (velocityScale > 0d)
        {
            double alongX = nx * nx / (u * u);
            kinetic = slidingFraction + (longitudinalSlidingFraction - slidingFraction) * alongX;
            kinetic += (1d - kinetic) * Math.Exp(-slideSpeed * (1d - 1d / u) / velocityScale);
        }
        double slide = kinetic / u;
        return (muX * fz * slide * nx, muY * fz * slide * ny);
    }

    /// <summary>
    /// Torsion à l'arrêt : <c>ψ̇ = (k_ψ ω_ψ − c_ψ ψ) / (k_ψ + d_ψ)</c>, <c>k_ψ = c_ψ σ / (V_r + v_n)</c>, mise à jour exacte, <c>|c_ψ ψ| ≤ (2/3) μ F_z r_e</c>.
    /// Retourne <c>M_ψ = c_ψ ψ + d_ψ ψ̇</c> (limité de même).
    /// </summary>
    public static double TorsionStep(ref double psi, double patchRotationSpeed, double rollingSpeed, double relaxationLength,
        double torsionStiffness, double torsionDamping, double fz, double mu, double effectiveRadius, double vn, double dt)
    {
        double kpsi = torsionStiffness * relaxationLength / (rollingSpeed + vn);
        double tau = (kpsi + torsionDamping) / torsionStiffness, steady = kpsi * patchRotationSpeed / torsionStiffness;
        double old = psi;
        psi = steady + (psi - steady) * Math.Exp(-dt / tau);
        double limit = 2d / 3d * mu * fz * effectiveRadius;
        double maxPsi = limit / torsionStiffness;
        psi = Math.Clamp(psi, -maxPsi, maxPsi);
        return Math.Clamp(torsionStiffness * psi + torsionDamping * (psi - old) / dt, -limit, limit);
    }
}
