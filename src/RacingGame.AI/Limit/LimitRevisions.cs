namespace RacingGame.AI.Limit;

/// <summary>
/// Révisions du code qui produit une ligne « pilote à la limite » (<c>contrat-fichiers.md</c>, § 4). Une révision monte dès qu'un changement modifie le résultat
/// de sa famille de sources ; le test de garde <c>LimitRevisionTests</c> refuse un changement sans révision.
/// </summary>
/// <param name="Probe">Sonde de l'enveloppe, régulateur de glissement et choix de rapport.</param>
/// <param name="Optimizer">Optimiseur de ligne, chemin, profil et couloir.</param>
/// <param name="Pilot">Pilotage à la limite, cours, confiance dans le virage et réglages.</param>
public readonly record struct LimitRevisions(int Probe, int Optimizer, int Pilot)
{
    /// <summary>Révisions du code livré.</summary>
    public static LimitRevisions Current { get; } = new(1, 1, 4);
}
