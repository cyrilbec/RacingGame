using System.Numerics;

namespace RacingGame.Host;

// Commandes déclarées au prompt 02 du plan 79 (contrat-champs.md), remplies par les lots 06 à 09 : d'ici là elles refusent.
public sealed partial class GameHost
{
    public SoftPartsView SettleSoftParts(Vector3 force, float seconds) =>
        DriverPublisher.Settle(force, seconds, _coordinates, _userSettings?.ViewMotionPercent ?? 100f);

    public DashboardScreenView RehearseDashboard(in DashboardRehearsalCommand command) => throw NotYet("rg_host_rehearse_dashboard");

    public WiperRehearsalView RehearseWipers(in WiperRehearsalCommand command) => throw NotYet("rg_host_rehearse_wipers");

    public void SetTirePoints(int wheel, ReadOnlySpan<Vector3> pointsAfd, out TireGeometryView geometry) => throw NotYet("rg_host_set_tire_points");

    public int GrassChunk(int cellX, int cellZ, Span<GrassPointView> points) => throw NotYet("rg_host_grass_chunk");

    private static NotImplementedException NotYet(string command) => new($"{command} : non implémenté.");
}
