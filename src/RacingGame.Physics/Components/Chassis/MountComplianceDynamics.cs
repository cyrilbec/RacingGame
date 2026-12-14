namespace RacingGame.Physics.Components.Chassis;

/// <summary>
/// Compliance des silentblocs d'un train routier (contrat C5 du plan 107, plan 109 prompt 12) : <c>τ_c δ̇ + δ = C · F_moyeu</c> avec
/// <c>δ = (Δpincement, Δcarrossage, recul)</c> et <c>C</c> creuse (pincement/F_y, pincement/F_x, carrossage/F_y, recul/F_x). L'effort au
/// moyeu vient des états du début du pas (effort de contact du pas précédent), jamais de la carcasse du pneu du pas courant : aucune boucle
/// algébrique, et la souplesse latérale du pneu reste dans le seul état de carcasse <see cref="CarcassState"/>. Mise à jour exacte
/// <c>δ ← δ_ss + (δ − δ_ss) exp(−dt/τ_c)</c>, bornes du contrat (saturation et drapeau de diagnostic). Fonctions pures sans allocation.
/// Conventions : <c>Δpincement</c> positif = ouverture (la roue s'écarte de l'axe, ce qui réduit la dérive sous effort latéral vers
/// l'intérieur : le <c>C_t</c> positif du contrat), <c>Δcarrossage</c> positif = haut vers l'extérieur (<c>SteeringSpecs</c>), <c>recul</c>
/// positif = moyeu vers l'arrière.
/// </summary>
internal static class MountComplianceDynamics
{
    /// <summary>Constante de temps par défaut <c>τ_c</c> (s).</summary>
    public const double DefaultTau = .02;

    public const double MaxToe = .05, MaxCamber = .03, MaxSetback = .02;

    /// <summary>Nombre d'états par roue : pincement, carrossage, recul.</summary>
    public const int StatesPerWheel = 3;

    /// <summary>État établi <c>δ_ss = C · F</c> des trois composantes, avant saturation (le recul suit <c>−F_x</c> : un freinage pousse le moyeu vers l'arrière).</summary>
    public static (double Toe, double Camber, double Setback) Steady(in MountComplianceCoefficients c, double inwardLateralForce, double longitudinalForce) =>
        (c.ToePerLateral * inwardLateralForce + c.ToePerLongitudinal * longitudinalForce,
         c.CamberPerLateral * inwardLateralForce,
         -c.SetbackPerLongitudinal * longitudinalForce);

    /// <summary>
    /// Mise à jour exacte d'une roue (<paramref name="state"/> : trois flottants dans l'ordre pincement, carrossage, recul), puis saturation aux
    /// bornes du contrat. Retourne vrai si une composante a saturé (drapeau de diagnostic).
    /// </summary>
    public static bool Step(Span<float> state, in MountComplianceCoefficients c, double inwardLateralForce, double longitudinalForce, double dt)
    {
        (double toe, double camber, double setback) = Steady(in c, inwardLateralForce, longitudinalForce);
        double decay = Math.Exp(-dt / c.TimeConstant);
        bool saturated = false;
        state[0] = (float)Relax(state[0], toe, decay, MaxToe, ref saturated);
        state[1] = (float)Relax(state[1], camber, decay, MaxCamber, ref saturated);
        state[2] = (float)Relax(state[2], setback, decay, MaxSetback, ref saturated);
        return saturated;
    }

    /// <summary>Retour exact vers 0 d'une roue hors contact (même constante <c>τ_c</c>, effort nul).</summary>
    public static void Release(Span<float> state, in MountComplianceCoefficients c, double dt)
    {
        double decay = Math.Exp(-dt / c.TimeConstant);
        for (int i = 0; i < StatesPerWheel; i++) state[i] = (float)(state[i] * decay);
    }

    private static double Relax(double state, double steady, double decay, double limit, ref bool saturated)
    {
        double next = steady + (state - steady) * decay;
        if (Math.Abs(next) <= limit) return next;
        saturated = true;
        return Math.Clamp(next, -limit, limit);
    }
}

/// <summary>Coefficients de compliance d'un essieu (SI) : rad/N, rad/N, rad/N, m/N, et constante de temps <c>τ_c</c> (s).</summary>
internal readonly record struct MountComplianceCoefficients(double ToePerLateral, double ToePerLongitudinal, double CamberPerLateral,
    double SetbackPerLongitudinal, double TimeConstant)
{
    /// <summary>Vrai si l'essieu n'a aucune compliance déclarée (<c>C = 0</c>) : le solveur ne lit ni n'écrit rien.</summary>
    public bool IsZero => ToePerLateral == 0d && ToePerLongitudinal == 0d && CamberPerLateral == 0d && SetbackPerLongitudinal == 0d;
}
