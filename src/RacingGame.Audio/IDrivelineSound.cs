namespace RacingGame.Audio;

/// <summary>Boîte entendue : ce que la voix du moteur dit de l'arbre à celle de la voiture, sur le même thread de rendu.</summary>
public interface IDrivelineSound
{
    double BoxRpm { get; }
    double TorqueNm { get; }
    /// <summary>Choc des dents quand le jeu vient de se rattraper, de 0 à 1 ; nul le reste du temps.</summary>
    double Knock { get; }
}
