namespace RacingGame.Session.Rollback;

/// <summary>Bornes du rollback du joueur (contrat-rollback.md, section 3), en pas. Entiers seulement : aucune erreur d'arrondi sur le plafond.</summary>
public static class RollbackBudget
{
    /// <summary>Relances d'un travail étalé avant de passer au présent.</summary>
    public const int MaxRestarts = 3;
    /// <summary>Corrections d'un même travail.</summary>
    public const int MaxCorrectionsPerWork = 8;
    /// <summary>Pas sur lesquels une correction au présent est étalée.</summary>
    public const int SpreadSteps = 10;

    /// <summary>Entrées de l'historique : <c>ceil(0,5 · Hz)</c>.</summary>
    public static int HistoryCapacity(int hz) => (hz + 1) / 2;

    /// <summary>Profondeur du rollback immédiat : 4 pas jusqu'à 1 000 Hz, 3 au-delà.</summary>
    public static int ImmediateMaxSteps(int hz) => hz <= 1000 ? 4 : 3;

    /// <summary>Profondeur maximale d'un rollback (<c>Dmax</c>) : <c>ceil(0,35 · Hz)</c>.</summary>
    public static int MaxDepthSteps(int hz) => (35 * hz + 99) / 100;
}
