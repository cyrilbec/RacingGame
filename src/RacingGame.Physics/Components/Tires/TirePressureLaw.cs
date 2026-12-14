namespace RacingGame.Physics.Components.Tires;

/// <summary>Lois de pression du pneu (MF-Tyre 6.1, contrat-pression du plan 123). Fonctions pures.</summary>
internal static class TirePressureLaw
{
    /// <summary><c>(p - p0) / p0</c>, pressions en bar.</summary>
    internal static double PressureRatio(double pressureBar, double nominalBar) => (pressureBar - nominalBar) / nominalBar;

    /// <summary><c>nominal (1 + p_fz1 dp)</c>.</summary>
    internal static double RadialStiffness(double nominal, double dp, double pfz1) => nominal * (1d + pfz1 * dp);

    /// <summary><c>nominal (1 + p_cf3 dp)</c>.</summary>
    internal static double CarcassStiffness(double nominal, double dp, double pcf3) => nominal * (1d + pcf3 * dp);

    /// <summary><c>max(0, 1 + p_p3 dp + p_p4 dp²)</c>.</summary>
    internal static double GripFactor(double dp, double pp3, double pp4) => Math.Max(0d, 1d + pp3 * dp + pp4 * dp * dp);
}
