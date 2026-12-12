namespace RacingGame.Physics.Surfaces;

/// <summary>Lois de sol meuble sans état (Wong, Theory of Ground Vehicles), unités SI : Bekker pour l'enfoncement et la traînée de
/// compactage, Janosi–Hanamoto pour le cisaillement de la motricité.</summary>
public static class SoilMechanics
{
    /// <summary>Enfoncement de Bekker <c>z = (p / (k_c/b + k_φ))^(1/n)</c>, p en Pa, k_c en Pa·m^(1−n), k_φ en Pa·m^(−n).</summary>
    public static double Sinkage(double pressurePa, double cohesiveModulus, double frictionalModulus, double widthMeters, double exponent) =>
        pressurePa <= 0 ? 0 : Math.Pow(pressurePa / (cohesiveModulus / widthMeters + frictionalModulus), 1 / exponent);

    /// <summary>Traînée de compactage dissipative par roue <c>R_c = p b z / (n + 1)</c> (travail de l'enfoncement), en N.</summary>
    public static double CompactionDrag(double pressurePa, double widthMeters, double sinkageMeters, double exponent) =>
        pressurePa * widthMeters * sinkageMeters / (exponent + 1);

    /// <summary>Cisaillement de Janosi–Hanamoto <c>τ = (c + σ tan φ)(1 − e^(−j/K))</c> en Pa ; nul sans déplacement de cisaillement.</summary>
    public static double Shear(double cohesionPa, double normalStressPa, double frictionAngleRadians, double shearDisplacementMeters, double shearModulusMeters) =>
        shearDisplacementMeters <= 0 ? 0
            : (cohesionPa + normalStressPa * Math.Tan(frictionAngleRadians)) * (1 - Math.Exp(-shearDisplacementMeters / shearModulusMeters));
}
