namespace RacingGame.Physics.Contracts;

/// <summary>
/// Empreinte en largeur d'un essieu (clé <c>physicsModel.&lt;essieu&gt;.contactPatch</c>, chantier « empreinte » de la deuxième vague) : la
/// ligne de la brosse discrétisée devient <see cref="Ribs"/> bandes côte à côte sur la largeur du pneu. Absente, ou <c>ribs</c> = 1 sans
/// <see cref="PhysicsModelLocalFrictionSpecs"/> : l'ancien calcul, au bit près. Valeurs d'usine : des estimations, pas des mesures.
/// Internal : l'empreinte des contrats ne lit que les membres publics.
/// </summary>
internal sealed class PhysicsModelContactPatchSpecs
{
    /// <summary>Plus grand nombre de bandes.</summary>
    public const int MaxRibs = 7;

    /// <summary>Nombre de bandes, impair, 1 à 7 : la bande centrale est sur le plan médian de la roue.</summary>
    public int Ribs { get; init; } = 1;

    /// <summary>
    /// Gain de la pression : la charge de la bande à la position réduite <c>η</c> (-1 à +1 sur la largeur) est multipliée par
    /// <c>1 + k dp (1 - 3 η²) / 2</c> (profil de moyenne nulle sur la largeur). Pneu gonflé (<c>dp</c> &gt; 0) : le centre porte plus ;
    /// pneu sous-gonflé : les épaules portent plus. Estimation (pas de mesure publique de la répartition).
    /// </summary>
    public float PressureCrownPerDp { get; init; } = .5f;

    /// <summary>
    /// Exposant de sensibilité à la charge propre à chaque bande : l'adhérence de la bande est multipliée par <c>(Ribs · part)^-n</c>
    /// (part de la charge portée par la bande ; 1 si la charge est uniforme). C'est lui qui fait sortir du modèle la perte d'adhérence au
    /// carrossage (charge inégale sur la largeur), donc la part de <c>CamberMu</c> à ne pas compter deux fois. Estimation.
    /// </summary>
    public float BandLoadSensitivity { get; init; } = .15f;

    /// <summary>Part de la poussée de carrossage empirique (<c>camberThrustPerRad</c>) que les bandes produisent déjà par le pivotement de l'empreinte (0 à 1) : le terme empirique est multiplié par <c>1 - part</c>. Calée à la validation (voir docs/tire-model.md).</summary>
    public float CamberThrustEmergentShare { get; init; }

    /// <summary>Même rôle pour le moment de carrossage empirique (<c>camberAligningMomentArmMeters</c>).</summary>
    public float CamberMomentEmergentShare { get; init; }

    /// <summary>Échelle du glissement de pivotement (lacet de l'empreinte et rotation propre due au carrossage) : 1 = physique complète, 0 = aucun (bandes indépendantes du pivotement). 0 à 2.</summary>
    public float SpinSlipScale { get; init; } = 1f;

    internal bool IsMultiBand => Ribs > 1;
}

/// <summary>
/// Adhérence locale d'un essieu (clé <c>physicsModel.&lt;essieu&gt;.localFriction</c>) : le μ de chaque élément dépend de sa vitesse de
/// glissement locale et de sa température de contact (température de surface de la bande + échauffement éclair accumulé le long de
/// l'empreinte). Remplace la chute commune <c>g(v)</c> et le facteur <c>TireTemperatureGrip</c> global. Valeurs : voir chaque champ.
/// </summary>
internal sealed class PhysicsModelLocalFrictionSpecs
{
    /// <summary>Constante <c>C1</c> de la loi WLF (Williams, Landel et Ferry, 1955), valeur « universelle » référée à Tg + 50 K : 8,86.</summary>
    public float WlfC1 { get; init; } = 8.86f;

    /// <summary>Constante <c>C2</c> de la loi WLF (K), valeur « universelle » : 101,6. Référence prise à la température du milieu de la fenêtre optimale (estimation).</summary>
    public float WlfC2Kelvin { get; init; } = 101.6f;

    /// <summary>Décalage maximal de la courbe maîtresse (décades de vitesse) : borne numérique, la loi WLF n'est valable que près de sa référence. Estimation.</summary>
    public float MaxShiftDecades { get; init; } = 1f;

    /// <summary>Échelle de l'échauffement éclair (1 = diffusion semi-infinie, effusivité de la gomme de <c>TireEmissionModel</c>, 0 = pas d'échauffement local). 0 à 2.</summary>
    public float FlashScale { get; init; } = 1f;

    /// <summary>Plafond de l'échauffement éclair (K) : garde numérique. Estimation.</summary>
    public float MaxFlashKelvin { get; init; } = 120f;
}
