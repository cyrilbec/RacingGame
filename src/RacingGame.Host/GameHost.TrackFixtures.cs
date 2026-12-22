using RacingGame.Frontend;
using RacingGame.Frontend.Weather;
using RacingGame.Host.Presentation;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Host;

// Fixtures de l'état de piste (gomme, eau) lues par les scènes de vérification des clients.
public sealed partial class GameHost
{
    /// <summary>
    /// Fixture de la scène tests/godot/verify_rubber_overlay.gd : peint la grille de gomme (gomme, billes, débris par décalage latéral en m),
    /// publie l'instantané et rend la texture repliée telle que la reçoit le client. Null sans état de gomme.
    /// </summary>
    public RubberFixture? PaintRubberFixture(Func<float, (float Rubber, float Marbles, float Debris)> byLateralOffset) =>
        PaintRubberFixture(offset => { (float r, float m, float d) = byLateralOffset(offset); return new RubberSample(r, m, d); });

    /// <inheritdoc cref="IGameSession.PaintRubberFixture"/>
    public RubberFixture? PaintRubberFixture(RubberByLateralOffset byLateralOffset)
    {
        if (Composed.Rubber is not { } state) return null;
        RubberGrid grid = state.Grid;
        for (int s = 0; s < grid.StationCells; s++)
            for (int l = 0; l < grid.LateralCells; l++)
            {
                float offset = -grid.HalfWidthMeters + 2 * grid.HalfWidthMeters * l / (grid.LateralCells - 1);
                int i = s * grid.LateralCells + l;
                {
                RubberSample sample = byLateralOffset(offset);
                (grid.Rubber[i], grid.Marbles[i], grid.Debris[i]) = (sample.Rubber, sample.Marbles, sample.Debris);
            }
            }
        state.RefreshDebrisPresence();
        state.PublishIfDue(0);
        if (state.Latest is not { } snapshot) return null;
        byte[] pixels = HostTextureFolding.FoldRubber(snapshot.StationCells, snapshot.LateralCells, snapshot.Rg8, snapshot.Debris8, out int width, out int height);
        return new RubberFixture(snapshot.StationCells, snapshot.LateralCells, snapshot.HalfWidthMeters, width, height, pixels, snapshot.Version,
            snapshot.Debris8.Any(value => value > 0));
    }
    /// <summary>
    /// Fixture de la scène tests/godot/verify_wet_track.gd : publie l'instantané d'eau à t = 0 et rend ses mesures et la texture repliée telle que la
    /// reçoit le client. Null sans état d'eau (piste sèche).
    /// </summary>
    public WaterFixture? PublishWaterFixture()
    {
        if (Composed.Water is not { } state) return null;
        state.PublishIfDue(0);
        if (state.Latest is not { } snapshot) return null;
        byte[] pixels = HostTextureFolding.FoldWater(snapshot.Layout.StationCells, snapshot.Layout.LateralCells, snapshot.R8, out int width, out int height);
        int deepest = 0;
        for (int i = 1; i < snapshot.R8.Length; i++) if (snapshot.R8[i] > snapshot.R8[deepest]) deepest = i;
        RoadGridLayout layout = snapshot.Layout;
        int station = deepest / layout.LateralCells, lateral = deepest % layout.LateralCells;
        return new WaterFixture(snapshot.CloudCover01, snapshot.Intensity, snapshot.OffRoadDepthMeters, width, height, pixels, snapshot.Version,
            station * layout.LengthMeters / layout.StationCells,
            -layout.HalfWidthMeters + 2 * layout.HalfWidthMeters * lateral / (layout.LateralCells - 1), snapshot.R8[deepest])
        { Look = WeatherPublisher.LookAt(snapshot.CloudCover01, snapshot.Intensity, snapshot.OffRoadDepthMeters) };
    }
}
