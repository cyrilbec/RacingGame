namespace RacingGame.Physics.Components.Steering;

/// <summary>
/// Primitives de la direction mécanique du mode de calcul « nouveau » (contrat C4 du plan 107, section « Retour de force »), appelées
/// par le solveur et par les scénarios « physique : T7 » et « physique : T8 ». Le couple colonne est le travail virtuel des efforts
/// mécaniques de contact sur la crémaillère (une seule contribution par effort) ; l'assistance se résout par au plus deux itérations
/// de Newton. Aucune entrée de présentation ou d'audio : seuls des efforts de contact entrent. Sans allocation.
/// </summary>
internal static class SteeringDynamics
{
    /// <summary>Itérations de Newton maximales de l'assistance (contrat C4).</summary>
    public const int MaxAssistIterations = 2;

    /// <summary>Résidu admis <c>|T_bt + A(T_bt) − T_col|</c> (N·m).</summary>
    public const double AssistResidual = 1e-4;

    /// <summary>
    /// Contribution d'une roue directrice au couple colonne (N·m) : <c>(∂s/∂θ_col) (∂θ_roue/∂s) (M_z + F_y t_m)</c>, soit le travail
    /// virtuel du moment d'auto-alignement et de la force latérale au bras mécanique <c>t_m</c> sur la crémaillère.
    /// </summary>
    public static double WheelColumnTorque(double rackPerColumn, double wheelPerRack, double alignmentMoment, double lateralForce, double mechanicalTrail) =>
        ColumnTorque(rackPerColumn * wheelPerRack, alignmentMoment + lateralForce * mechanicalTrail);

    /// <summary>
    /// Même travail virtuel pour un moment déjà projeté sur l'axe de pivot (le solveur projette tous les efforts de contact, pas seulement
    /// <c>M_z</c> et <c>F_y t_m</c>) : <c>(∂θ_roue/∂θ_col) M_pivot</c>. Seule voie de calcul du couple colonne, pour le total et pour
    /// chaque partition (verticale, longitudinale).
    /// </summary>
    public static double ColumnTorque(double wheelPerColumn, double pivotMoment) => wheelPerColumn * pivotMoment;

    /// <summary>Courbe d'assistance linéaire par morceaux <c>A(T)</c> : pente <paramref name="lowSlope"/> jusqu'à <paramref name="knee"/>, puis <paramref name="highSlope"/>, impaire.</summary>
    public static double Assist(double torque, double knee, double lowSlope, double highSlope)
    {
        double magnitude = Math.Abs(torque);
        double value = magnitude <= knee ? lowSlope * magnitude : lowSlope * knee + highSlope * (magnitude - knee);
        return torque < 0 ? -value : value;
    }

    /// <summary>Pente <c>A'(T)</c> de la courbe d'assistance.</summary>
    public static double AssistSlope(double torque, double knee, double lowSlope, double highSlope) => Math.Abs(torque) <= knee ? lowSlope : highSlope;

    /// <summary>
    /// Couple à la barre de torsion <c>T_bt = T_col − A(T_bt)</c>, par Newton à partir de <c>T_0 = T_col / (1 + A'(0))</c>, au plus
    /// <see cref="MaxAssistIterations"/> itérations. Retourne le nombre d'itérations effectuées ; <c>A = 0</c> si <paramref name="assisted"/> est faux.
    /// </summary>
    public static int SolveAssist(double columnTorque, bool assisted, double knee, double lowSlope, double highSlope, out double barTorque, out double assist)
    {
        if (!assisted)
        {
            barTorque = columnTorque;
            assist = 0;
            return 0;
        }
        double torque = columnTorque / (1 + lowSlope);
        int iterations = 0;
        while (iterations < MaxAssistIterations && Math.Abs(torque + Assist(torque, knee, lowSlope, highSlope) - columnTorque) > AssistResidual)
        {
            torque -= (torque + Assist(torque, knee, lowSlope, highSlope) - columnTorque) / (1 + AssistSlope(torque, knee, lowSlope, highSlope));
            iterations++;
        }
        barTorque = torque;
        assist = Assist(torque, knee, lowSlope, highSlope);
        return iterations;
    }
}
