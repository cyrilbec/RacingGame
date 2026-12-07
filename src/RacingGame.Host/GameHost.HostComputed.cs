using System.Numerics;

namespace RacingGame.Host;

// Commandes déclarées au prompt 02 du plan 79 (contrat-champs.md), remplies par les lots 06 à 09 : d'ici là elles refusent.
public sealed partial class GameHost
{
    public SoftPartsView SettleSoftParts(Vector3 force, float seconds) =>
        DriverPublisher.Settle(force, seconds, _coordinates, _userSettings?.ViewMotionPercent ?? 100f);

    /// <summary>
    /// Mesure le pneu d'une roue sur les sommets bruts envoyés par le client et la donne à la déformation ; pneu non mesurable : géométrie
    /// remise à zéro, la roue reste au repos. La mesure est rendue même si le véhicule ne déclare pas de déformation.
    /// </summary>
    public void SetTirePoints(int wheel, ReadOnlySpan<Vector3> pointsAfd, out TireGeometryView geometry)
    {
        if ((uint)wheel > 3u) throw new ArgumentOutOfRangeException(nameof(wheel));
        geometry = HostTireGeometry.TryMeasure(pointsAfd, out float outer, out float rim, out float half)
            ? new TireGeometryView { OuterRadiusMeters = outer, RimRadiusMeters = rim, HalfWidthMeters = half, Measured = 1 }
            : default;
        _tires?.SetGeometry(wheel, geometry.OuterRadiusMeters, geometry.RimRadiusMeters, geometry.HalfWidthMeters);
    }

    public int GrassChunk(int cellX, int cellZ, Span<GrassPointView> points) => throw NotYet("rg_host_grass_chunk");

    private static NotImplementedException NotYet(string command) => new($"{command} : non implémenté.");
}
