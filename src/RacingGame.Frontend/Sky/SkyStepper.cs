namespace RacingGame.Frontend.Sky;

/// <summary>Décide quand republier le ciel (plan 90, contrat-horloge-seance.md).</summary>
public struct SkyStepper
{
    /// <summary>Vrai au premier appel, puis si l'écart angulaire est d'au moins 0,05° ou si 2 s se sont écoulées depuis la dernière publication.</summary>
    public bool ShouldPublish(double sunAzDeg, double sunElevDeg, double realSeconds) => throw new NotImplementedException();
}
