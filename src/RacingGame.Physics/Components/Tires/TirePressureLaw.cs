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

    /// <summary>
    /// Plancher du facteur d'adhérence : <b>estimation</b>, pas une mesure. La loi quadratique <c>1 + p_p3 dp + p_p4 dp²</c> de MF-Tyre 6.1 n'est
    /// identifiée que pour des pressions proches du nominal (de l'ordre de ±30 %) ; avec les termes des GT3 (0,06 et -1,0) elle s'annule en
    /// latéral à <c>dp = -0,94</c> et vaut exactement 0 (puis négatif) à pression relative 0, hors de son domaine. Un pneu à plat n'a pas
    /// une adhérence nulle : la carcasse s'écrase, le flanc et le talon de gomme se posent sur la route, l'empreinte s'élargit et frotte
    /// encore, très au-dessous du pneu gonflé. On retient 0,15, valeur de la loi longitudinale des GT3 à <c>dp = -1</c> (1 - 0,05 - 0,8), qui
    /// est donc la seule valeur hors domaine déjà admise par les fiches ; le même plancher s'applique aux deux axes. Sans effet tant que la loi
    /// vaut plus de 0,15 (résultats inchangés au bit près pour toute pression ordinaire).
    /// </summary>
    internal const double FlatGripFloor = .15d;

    /// <summary><c>max(<see cref="FlatGripFloor"/>, 1 + p_p3 dp + p_p4 dp²)</c> ; la loi n'est valable que près du nominal, le plancher est une estimation.</summary>
    internal static double GripFactor(double dp, double pp3, double pp4) => Math.Max(FlatGripFloor, 1d + pp3 * dp + pp4 * dp * dp);
}
