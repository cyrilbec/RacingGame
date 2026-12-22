using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Chassis;

/// <summary>
/// Primitives de la verticale du mode de calcul « nouveau » (contrat C3 du plan 107, étapes 3, 6, 7, 8 et 9 du pas de C2) :
/// effort radial du pneu, butée progressive, raideurs de pompage et de roulis, intégration linéairement implicite d'une roue non
/// suspendue (ou d'une paire liée par la règle de Cramer 2×2), appui aéro et réactions de frein. Fonctions pures, sans état ni
/// allocation : le solveur et les scénarios « physique : V… » appellent les mêmes lignes.
/// </summary>
internal static class VerticalDynamics
{
    /// <summary>Effort radial <c>F_z = max(0, k_z ρ + c_z ρ̇)</c> avec <c>k_z = k_z0 (1 + k_2 ρ)</c> : jamais tractif.</summary>
    public static double TireForce(double kz0, double k2, double cz, double compression, double compressionRate)
    {
        if (!(compression > 0d)) return 0d;
        return Math.Max(0d, kz0 * (1d + k2 * compression) * compression + cz * compressionRate);
    }

    /// <summary>Contact à l'instant <c>n</c> : le pneu pousse. Détermine la présence de <c>k_z</c> et <c>c_z</c> dans la tangente.</summary>
    public static bool InContact(double kz0, double k2, double cz, double compression, double compressionRate) =>
        TireForce(kz0, k2, cz, compression, compressionRate) > 0d;

    /// <summary>Raideur tangente du pneu radial : <c>k_z0 (1 + 2 k_2 ρ)</c> en contact, 0 sinon.</summary>
    public static double TireTangent(double kz0, double k2, double compression, bool contact) =>
        contact ? kz0 * (1d + 2d * k2 * compression) : 0d;

    /// <summary>Butée progressive <c>F = k_1 δ + k_3 δ³ + c_b δ̇</c> pour <c>δ = x − jeu &gt; 0</c> (nulle ailleurs, jamais tractive).</summary>
    public static double BumpStopForce(double k1, double k3, double damping, double overshoot, double overshootRate) =>
        overshoot > 0d ? Math.Max(0d, k1 * overshoot + k3 * overshoot * overshoot * overshoot + damping * overshootRate) : 0d;

    /// <summary>Tangente de la butée : <c>k_1 + 3 k_3 δ²</c> pour <c>δ &gt; 0</c>.</summary>
    public static double BumpStopTangent(double k1, double k3, double overshoot) =>
        overshoot > 0d ? k1 + 3d * k3 * overshoot * overshoot : 0d;

    /// <summary>Raideur de pompage ramenée à la roue : <c>K_h = MR_s² k_s + MR_h² k_h / 2</c>.</summary>
    public static double HeaveStiffness(double springRate, double springRatio, double heaveRate, double heaveRatio) =>
        springRatio * springRatio * springRate + heaveRatio * heaveRatio * heaveRate * .5d;

    /// <summary>Raideur de roulis ramenée à la roue : <c>K_r = MR_s² k_s + 2 MR_a² k_a</c>.</summary>
    public static double RollStiffness(double springRate, double springRatio, double barRate, double barRatio) =>
        springRatio * springRatio * springRate + 2d * barRatio * barRatio * barRate;

    /// <summary>
    /// Pas d'une roue non suspendue en Euler linéairement implicite : <c>Δq̇ = dt (Q − dt k q̇) / (m + dt c + dt² k)</c>. L'effort
    /// <paramref name="force"/> est celui du début du pas (état <c>S_n</c>, amortissement compris) ; le terme <c>−dt k q̇</c> le ramène à
    /// la position prédite <c>q + dt q̇</c>, ce qui rend le schéma passif (l'énergie d'un oscillateur ne croît jamais). Retourne <c>Δq̇</c>.
    /// </summary>
    public static double ImplicitSpeedChange(double mass, double force, double speed, double damping, double stiffness, double dt) =>
        dt * (force - dt * stiffness * speed) / (mass + dt * damping + dt * dt * stiffness);

    /// <summary>
    /// Même pas pour un amortisseur à quatre pentes (loi continue, croissante, linéaire par morceaux), résolu exactement : la vitesse de
    /// fin de pas <c>u</c> vérifie <c>A (u − q̇) + dt F(u) = dt (g − dt k q̇)</c> avec <c>A = m + dt c + dt² k</c>, <c>c</c> l'amortissement
    /// hors amortisseur (pneu, troisième ressort) et <c>g</c> l'effort SANS amortisseur. Le segment de la loi qui contient <c>u</c> est
    /// cherché depuis celui du début du pas, vers la solution (au plus quatre essais, sans itération). <paramref name="ratio"/> est le
    /// rapport de levier : la vitesse de l'amortisseur est <c>ratio·q̇</c> et l'effort ramené à la course <c>ratio·F(ratio·q̇)</c>.
    /// <paramref name="damperForce"/> est l'effort d'amortisseur de fin de pas ramené à la course : celui que la roue reçoit réellement
    /// et que la caisse doit recevoir en retour (impulsions égales et opposées). Retourne <c>Δq̇</c>.
    /// </summary>
    public static double ImplicitKneeSpeedChange(in HydraulicDamperSpecs damper, double ratio, double mass, double forceWithoutDamper,
        double speed, double damping, double stiffness, double dt, out double damperForce)
    {
        double a = mass + dt * damping + dt * dt * stiffness;
        double numerator = dt * (forceWithoutDamper - dt * stiffness * speed) + a * speed;
        double damperSpeed = ratio * speed;
        int index = damperSpeed < -damper.KneeSpeedMetersPerSecond ? 0 : damperSpeed < 0d ? 1 : damperSpeed < damper.KneeSpeedMetersPerSecond ? 2 : 3;
        double u = speed, slope = 0d, offset = 0d;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            damper.KneeSegment(index, out float lower, out float upper, out float s, out float o);
            slope = s; offset = o;
            u = (numerator - dt * ratio * offset) / (a + dt * ratio * ratio * slope);
            double end = ratio * u;
            if (end < lower && index > 0) index--;
            else if (end > upper && index < 3) index++;
            else break;
        }
        damperForce = ratio * (offset + slope * ratio * u);
        return u - speed;
    }

    /// <summary>
    /// Pas d'un train lié : deux coordonnées de même masse <paramref name="mass"/>, amortissement diagonal <paramref name="damping"/>
    /// par coordonnée et raideur tangente <c>[[kd, ko], [ko, kd]]</c> (pompage et barre couplent les deux roues), résolu par la règle de
    /// Cramer 2×2 sans itération. Retourne <c>(Δq̇_G, Δq̇_D)</c>.
    /// </summary>
    public static (double Left, double Right) ImplicitPairSpeedChange(double mass, double forceLeft, double forceRight,
        double speedLeft, double speedRight, double damping, double diagonalStiffness, double offDiagonalStiffness, double dt)
    {
        double rightHandLeft = dt * (forceLeft - dt * (diagonalStiffness * speedLeft + offDiagonalStiffness * speedRight));
        double rightHandRight = dt * (forceRight - dt * (offDiagonalStiffness * speedLeft + diagonalStiffness * speedRight));
        double diagonal = mass + dt * damping + dt * dt * diagonalStiffness, off = dt * dt * offDiagonalStiffness;
        double determinant = diagonal * diagonal - off * off;
        return ((rightHandLeft * diagonal - off * rightHandRight) / determinant, (diagonal * rightHandRight - off * rightHandLeft) / determinant);
    }

    /// <summary>
    /// Pas d'un pont rigide : deux coordonnées de roue couplées par la matrice de masse d'essieu <c>[[mass, coupling], [coupling, mass]]</c>
    /// (<c>LinkedAxle.InverseMass</c>), amortissements et raideurs tangentes diagonaux propres à chaque roue. Système
    /// <c>(M + dt C + dt² K) Δq̇ = dt (Q − dt K q̇)</c> résolu par la règle de Cramer 2×2, sans itération. Retourne <c>(Δq̇_G, Δq̇_D)</c>.
    /// </summary>
    public static (double Left, double Right) ImplicitCoupledPairSpeedChange(double mass, double coupling, double forceLeft, double forceRight,
        double speedLeft, double speedRight, double dampingLeft, double dampingRight, double stiffnessLeft, double stiffnessRight, double dt)
    {
        double rightHandLeft = dt * (forceLeft - dt * stiffnessLeft * speedLeft);
        double rightHandRight = dt * (forceRight - dt * stiffnessRight * speedRight);
        double a = mass + dt * dampingLeft + dt * dt * stiffnessLeft, d = mass + dt * dampingRight + dt * dt * stiffnessRight;
        double determinant = a * d - coupling * coupling;
        return ((rightHandLeft * d - coupling * rightHandRight) / determinant, (a * rightHandRight - coupling * rightHandLeft) / determinant);
    }

    /// <summary>Appui aéro <c>½ ρ S C_z V²</c> (N, positif vers le bas), lu sur la pose du début du pas par l'appelant.</summary>
    public static double Downforce(double airDensity, double liftArea, double speed) => .5d * airDensity * liftArea * speed * speed;

    /// <summary>Anti-plongée (fraction de la charge transférée au freinage) : <c>tan ε × (l / h) × part avant</c>.</summary>
    public static double AntiDive(double epsilonRad, double wheelbase, double centerOfGravityHeight, double frontBrakeShare) =>
        Math.Tan(epsilonRad) * (wheelbase / centerOfGravityHeight) * frontBrakeShare;

    /// <summary>
    /// Réaction du couple de frein, une seule fois : <c>outboard</c> sur le porte-moyeu (transmise par les bras), <c>inboard</c> sur le
    /// châssis. La somme des deux composantes est le couple appliqué.
    /// </summary>
    public static (double OnUpright, double OnChassis) BrakeTorqueReaction(double torque, bool inboard) =>
        inboard ? (0d, torque) : (torque, 0d);

    /// <summary>
    /// Anti-plongée d'un frein embarqué : celle du frein <c>outboard</c> moins la part du couple de frein qui ne passe plus par les bras,
    /// <c>tan ε × (r / h) × part avant</c> (le même levier, ramené au rayon de roue).
    /// </summary>
    public static double AntiDiveInboard(double epsilonRad, double wheelbase, double centerOfGravityHeight, double frontBrakeShare, double wheelRadius) =>
        AntiDive(epsilonRad, wheelbase, centerOfGravityHeight, frontBrakeShare) - Math.Tan(epsilonRad) * (wheelRadius / centerOfGravityHeight) * frontBrakeShare;
}
