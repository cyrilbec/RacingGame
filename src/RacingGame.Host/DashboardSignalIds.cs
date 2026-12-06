namespace RacingGame.Host;

/// <summary>Traduit les identifiants de chaîne du manifeste (<c>dashboardLights</c>) en <see cref="DashboardSignalId"/>.</summary>
public static class DashboardSignalIds
{
    public static bool TryGetIndex(string name, out int index) => RacingGame.Physics.Dashboard.DashboardSignal.TryGetIndex(name, out index);
}
