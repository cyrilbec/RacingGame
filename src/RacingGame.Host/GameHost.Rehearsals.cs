using RacingGame.Host.Features;

namespace RacingGame.Host;

// Répétitions (outils de vérification) : l'état vit dans les modules `dashboard` et `wipers`, seuls écrivains de leurs blocs.
public sealed partial class GameHost
{
    public DashboardScreenView RehearseDashboard(in DashboardRehearsalCommand command) =>
        _dashboardPublisher?.Rehearse(in command) ?? default;

    public WiperRehearsalView RehearseWipers(in WiperRehearsalCommand command) =>
        Feature<WipersFeature>()?.Rehearse(in command) ?? default;
}
