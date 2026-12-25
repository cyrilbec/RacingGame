namespace RacingGame.Audio;

/// <summary>
/// Réglages des sons de conduite synthétisés (frein moteur, buffeting). Aucune de ces valeurs n'est mesurée : ce sont
/// des estimations de départ, à régler à l'oreille en jeu. Elles valent pour toutes les voitures ; le réglage de l'utilisateur est
/// <see cref="AudioSettings.DrivingSoundVolumeDb"/>. Hors manifeste : aucune clé de <c>vehicle.json</c>.
/// </summary>
public sealed record DrivingSoundSpec
{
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
