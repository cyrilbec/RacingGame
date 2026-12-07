namespace RacingGame.Host;

/// <summary>Lecture d'un signal de la vue publiée, côté hôte : le contrat n'expose que les valeurs et le masque.</summary>
internal static class DashboardViewReads
{
    internal static bool IsAvailable(this in DashboardView view, DashboardSignalId id) => (view.AvailableMask & (1UL << (int)id)) != 0;

    /// <summary>Valeur du signal et sa disponibilité ; 0 quand le signal n'est pas disponible.</summary>
    internal static bool TryGet(this in DashboardView view, DashboardSignalId id, out float value)
    {
        bool available = view.IsAvailable(id);
        value = available ? view.Values[(int)id] : 0f;
        return available;
    }
}
