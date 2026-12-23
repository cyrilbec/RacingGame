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

    /// <summary>Échelle du pivotement dû au lacet de l'empreinte (vitesse de lacet de la caisse projetée sur la normale du sol) : 1 = physique complète, 0 = aucun. 0 à 2.</summary>
    public float SpinSlipScale { get; init; } = 1f;

    /// <summary>
    /// Échelle de la rotation propre du pneu penché (Ω sin γ) : 1 = brosse pure, qui donne une poussée de carrossage d'environ 2,7 à 3,3 Fz par rad
    /// sur les GT3 (calcul fermé, de l'ordre du dixième de la raideur de dérive, ce que donne la littérature), soit dix fois la valeur empirique
    /// <c>camberThrustPerRad</c> = 0,3 sur laquelle les voitures sont réglées. Les manifestes la calent à 0,09 à 0,11 pour que la poussée garde le
    /// niveau empirique (neutralité) ; la monter à 1 donne la physique de la brosse. Estimation. 0 à 2.
    /// </summary>
    public float CamberSpinScale { get; init; } = 1f;

    /// <summary>
    /// Hauteur de sol par bande (troisième vague, chantier « vibreurs ») : le sol est lu au centre de chaque bande (maillage de contact, dents de
    /// vibreur) et non plus une seule fois au centre du contact ; la charge verticale du pneu est la somme des appuis des bandes qui touchent,
    /// la brosse répartit charge, demi-longueur et adhérence selon la surface réellement sous chaque bande, et le décalage latéral du centre de
    /// poussée donne le moment de renversement de la roue et, par la géométrie de direction, le couple au volant. Faux ou absent : l'ancien calcul
    /// au bit près. Sans effet sur sol plan (le travail par bande ne se fait que près d'un vibreur ou d'une marche latérale). Requiert au moins 3 bandes.
    /// </summary>
    public bool GroundHeightPerRib { get; init; }

    internal bool IsMultiBand => Ribs > 1;
}

/// <summary>
/// Adhérence locale d'un essieu (clé <c>physicsModel.&lt;essieu&gt;.localFriction</c>) : le μ de chaque élément dépend de sa vitesse de
/// glissement locale et de sa température de contact (température de surface de la bande + échauffement éclair accumulé le long de
/// l'empreinte) : <c>μ_i = μ · T(T_contact - ΔT_WLF(v)) · g(v_i)</c>, avec <c>g</c> la chute au glissement bornée par κ de l'ancien calcul,
/// évaluée avec la vitesse locale de l'élément, et <c>T(·)</c> le facteur de température du pneu (fenêtre optimale, pertes à froid et à chaud).
/// Remplace la chute commune <c>g(v)</c> et le facteur <c>TireTemperatureGrip</c> global. Valeurs : voir chaque champ.
/// </summary>
internal sealed class PhysicsModelLocalFrictionSpecs
{
    /// <summary>Constante <c>C1</c> de la loi WLF (Williams, Landel et Ferry, 1955), valeur « universelle » référée à Tg + 50 K : 8,86.</summary>
    public float WlfC1 { get; init; } = 8.86f;

    /// <summary>Constante <c>C2</c> de la loi WLF (K), valeur « universelle » : 101,6.</summary>
    public float WlfC2Kelvin { get; init; } = 101.6f;

    /// <summary>
    /// Vitesse de glissement locale (m/s) en deçà de laquelle la fenêtre de température est celle du pneu (neutralité) : 2 m/s, ordre de grandeur de la
    /// vitesse de glissement des éléments arrière à l'angle de pic à 17 m/s. Au-delà, la courbe maîtresse glisse : la température optimale monte de
    /// <c>ΔT = C2 L / (C1 - L)</c>, <c>L = log10(v / v0)</c> (loi WLF : un décade de vitesse vaut environ 13 K), si bien que la gomme glissant vite
    /// veut être plus chaude, et que la température de contact entre dans le facteur de température du pneu à <c>T - ΔT</c>. Estimation.
    /// </summary>
    public float ReferenceSlipSpeedMps { get; init; } = 2f;

    /// <summary>Décalage maximal de la fenêtre de température (K) : borne numérique, la loi WLF n'est valable que près de sa référence. Estimation.</summary>
    public float MaxShiftKelvin { get; init; } = 25f;

    /// <summary>Échelle de l'échauffement éclair (1 = diffusion semi-infinie, effusivité de la gomme de <c>TireEmissionModel</c>, 0 = pas d'échauffement local). 0 à 2.</summary>
    public float FlashScale { get; init; } = 1f;

    /// <summary>Plafond de l'échauffement éclair (K) : garde numérique. Estimation.</summary>
    public float MaxFlashKelvin { get; init; } = 120f;
}
