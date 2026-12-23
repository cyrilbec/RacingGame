namespace RacingGame.Audio;

/// <summary>
/// Réglages des sons de conduite synthétisés (vibreur, turbo, frein moteur, buffeting). Aucune de ces valeurs n'est mesurée : ce sont
/// des estimations de départ, à régler à l'oreille en jeu. Elles valent pour toutes les voitures ; le réglage de l'utilisateur est
/// <see cref="AudioSettings.DrivingSoundVolumeDb"/>. Hors manifeste : aucune clé de <c>vehicle.json</c>.
/// </summary>
public sealed record DrivingSoundSpec
{
    /// <summary>Pas des dents d'un vibreur (m). Estimation ; la vraie valeur est celle de <c>kerbs.json</c> du circuit (à mesurer).</summary>
    public float RumbleToothPitchMeters { get; init; } = .12f;
    /// <summary>Niveau du claquement des dents en pleine charge sur le vibreur.</summary>
    public float RumbleGain { get; init; } = .5f;
    /// <summary>Part du vibreur entendue en vue intérieure : la vibration de caisse (<see cref="CabinVibrationSynth"/>, sous 380 Hz) porte déjà l'essentiel.</summary>
    public float RumbleInteriorShare { get; init; } = .35f;
    /// <summary>Fréquence centrale (Hz) et surtension du claquement : au-dessus de la bande de la vibration de caisse, pour ne pas la doubler.</summary>
    public float RumbleBandHz { get; init; } = 900f;
    public float RumbleBandQ { get; init; } = 1.6f;
    /// <summary>Charge de roue (N) du claquement maximal : la charge statique d'une roue de voiture légère.</summary>
    public float RumbleReferenceLoadNewtons { get; init; } = 3000f;

    /// <summary>Niveau du sifflement du turbo à la pleine suralimentation.</summary>
    public float TurboWhistleGain { get; init; } = .035f;
    /// <summary>Fréquence du sifflement au ralenti du turbo et à la pleine suralimentation (Hz).</summary>
    public float TurboWhistleLowHz { get; init; } = 1800f;
    public float TurboWhistleHighHz { get; init; } = 5200f;
    /// <summary>Niveau du soufflement de la soupape de décharge, à la levée de pied en pleine suralimentation.</summary>
    public float BlowOffGain { get; init; } = .12f;
    /// <summary>Durée de décroissance du soufflement (s).</summary>
    public float BlowOffSeconds { get; init; } = .35f;
    /// <summary>Seuil de suralimentation (0 à 1) sous lequel la soupape ne souffle pas.</summary>
    public float BlowOffMinimumBoost01 { get; init; } = .2f;

    /// <summary>Niveau du grondement du frein moteur à pleine retenue.</summary>
    public float EngineBrakeGain { get; init; } = .06f;
    /// <summary>Coupure du grondement (Hz).</summary>
    public float EngineBrakeLowPassHz { get; init; } = 220f;
    /// <summary>Nombre d'explosions par tour du moteur qui module le grondement ; 2 : quatre cylindres. Estimation neutre.</summary>
    public float EngineBrakePulsesPerRevolution { get; init; } = 2f;

    /// <summary>Vitesse de l'air (m/s) du buffeting plein : environ 250 km/h.</summary>
    public float BuffetReferenceAirSpeedMps { get; init; } = 70f;
    /// <summary>Niveau du souffle à la vitesse de référence.</summary>
    public float BuffetGain { get; init; } = .16f;
    /// <summary>Coupure du souffle (Hz) : basse fréquence, ressentie plus qu'entendue.</summary>
    public float BuffetLowPassHz { get; init; } = 55f;
    /// <summary>Part du souffle entendue en vue extérieure.</summary>
    public float BuffetExteriorShare { get; init; } = .15f;
}
