namespace RacingGame.Physics.Components.Tires;

/// <summary>Lois de pression du pneu (MF-Tyre 6.1, contrat-pression du plan 123). Fonctions pures.</summary>
internal static class TirePressureLaw
{
    /// <summary>Plancher des facteurs de raideur : un pneu à plat (pression relative 0, dp = -1) garde au moins 20 % de la raideur
    /// nominale, le flanc et la jante portent la charge. Ne joue que si <c>1 + p dp</c> passe sous 0,2.</summary>
    private const double FlatFloor = .2d;

    /// <summary><c>(p - p0) / p0</c>, pressions en bar.</summary>
    internal static double PressureRatio(double pressureBar, double nominalBar) => (pressureBar - nominalBar) / nominalBar;

    /// <summary><c>nominal (1 + p_fz1 dp)</c>.</summary>
    internal static double RadialStiffness(double nominal, double dp, double pfz1) => nominal * Math.Max(FlatFloor, 1d + pfz1 * dp);

    /// <summary><c>nominal (1 + p_cf3 dp)</c>.</summary>
    internal static double CarcassStiffness(double nominal, double dp, double pcf3) => nominal * Math.Max(FlatFloor, 1d + pcf3 * dp);

    /// <summary><c>max(0, 1 + p_p3 dp + p_p4 dp²)</c>.</summary>
    internal static double GripFactor(double dp, double pp3, double pp4) => Math.Max(0d, 1d + pp3 * dp + pp4 * dp * dp);
}
