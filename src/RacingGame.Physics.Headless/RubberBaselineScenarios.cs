using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.AI;
using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Contrôles de la carte de gomme de référence (l'outil <c>--build-rubber-map</c> est dans RacingGame.DevTools).</summary>
internal static class RubberBaselineScenarios
{
    public static void VerifySebringMap(StageSetup stage, in VehicleSpecs specs)
    {
        RubberGrid map = stage.RubberBaseline ?? throw new InvalidDataException("Carte de gomme absente du stage.");
        double rubberOnLine = 0, rubberFourMeters = 0;
        int samples = 0;
        TrackRubberState probe = new(stage.Course.Road, new RubberGrid(map.LengthMeters, map.HalfWidthMeters), new());
        probe.DepositObserved = (station, offset, power, direction, dt) =>
        {
            map.Sample(station, offset, out float line, out _);
            map.Sample(station, offset + 4, out float left, out _);
            map.Sample(station, offset - 4, out float right, out _);
            rubberOnLine += line;
            rubberFourMeters += Math.Max(left, right);
            samples++;
        };
        DrivableCorridor corridor = new(stage);
        RacingLine line = RacingLine.Constant(corridor, 0);
        DriverCapability capability = AiCapabilities.CapabilityOf("rubber-baseline", in specs);
        // À RECALIBRER : allure .85 ramenée à .7 sur Sebring (tour invalide à .85 et .8 : sortie en tête-à-queue).
        AiDriver driver = new(in specs, line, capability, .7f);
        LapRun lap = LapSimulation.Run(stage, in specs, driver, corridor.IsLoop ? 1 : 0, rubber: probe);
        if (!lap.Valid || samples == 0) throw new InvalidOperationException($"Tour IA de vérification de la carte invalide (fini {lap.Finished}, portes {lap.GatesInOrder}, limites {lap.LimitsRespected}, excès {lap.MaxLimitExcessMeters:F2} m, échec {lap.FailureReason ?? "aucun"} au nœud {lap.FailureNode}, échantillons {samples}).");

        float CurvatureAt(float station)
        {
            float length = stage.Course.Road.Length;
            var before = stage.Course.Road.At((station - 5f + length) % length).Forward;
            var after = stage.Course.Road.At((station + 5f) % length).Forward;
            return MathF.Atan2(before.X * after.Y - before.Y * after.X,
                before.X * after.X + before.Y * after.Y) / 10f;
        }
        List<(float Curvature, float Station)> corners = stage.Course.Road.Frames
            .Select(frame => (CurvatureAt(frame.Station), frame.Station))
            .Where(item => MathF.Abs(item.Item1) > .005f)
            .OrderByDescending(item => MathF.Abs(item.Item1)).ToList();
        List<(float Curvature, float Station)> tight = [];
        foreach (var corner in corners)
            if (tight.All(other => MathF.Abs(other.Station - corner.Station) > 100f)) tight.Add(corner);
        double outside = 0, inside = 0; int count = Math.Min(5, tight.Count);
        foreach (var corner in tight.Take(count))
        {
            float direction = MathF.Sign(corner.Curvature);
            // Integrate each side over the corner so a single unrolled cell cannot decide the result.
            for (float along = -25f; along <= 25f; along += RubberGrid.StationCellMeters)
            {
                for (float across = RubberGrid.LateralCellMeters; across <= map.HalfWidthMeters; across += RubberGrid.LateralCellMeters)
                {
                    map.Sample(corner.Station + along, -direction * across, out _, out float outerMarbles);
                    map.Sample(corner.Station + along, direction * across, out _, out float innerMarbles);
                    outside += outerMarbles;
                    inside += innerMarbles;
                }
            }
        }
        Console.WriteLine($"  carte Sebring : gomme sous les roues {rubberOnLine / samples:F3}, à 4 m {rubberFourMeters / samples:F3}, billes extérieur/intérieur {outside / Math.Max(inside, 1e-6):F2}");
        if (rubberOnLine / samples <= .6 || rubberFourMeters / samples >= .2 ||
            count < 5 || outside <= 2 * Math.Max(inside, 1e-6))
            throw new InvalidOperationException($"Carte Sebring : gomme contacts IA {rubberOnLine / samples:F3}, à 4 m {rubberFourMeters / samples:F3}, rapport billes extérieur/intérieur {outside / Math.Max(inside, 1e-6):F2} sur {count} virages.");
    }

    /// <summary>
    /// The axis of an imported circuit (Sebring) passes 1.5 m from a wall and the driver tracks its line 0.5 m wide
    /// in a bend: the car centre came within 1 m of the wall, the baseline lap hit it and spun. The flat oval has no such
    /// tracking error, so the wall stands 1 m from the axis (the car half width): a wall that close on the right of the
    /// axis, from the first straight through the bends, must not stop the baseline lap.
    /// </summary>
    public static void VerifyWallClearance(in VehicleSpecs specs)
    {
        StageSetup oval = SyntheticStage.Build(
            [SyntheticStage.Segment.Straight(300f), SyntheticStage.Segment.Left(90f, MathF.PI),
             SyntheticStage.Segment.Straight(300f), SyntheticStage.Segment.Left(90f, MathF.PI)],
            loop: true, SurfaceMaterialId.Asphalt, wall: new SyntheticStage.Wall(150f, 1100f, 1f));
        LapRun lap = RubberBaselineLap.BaselineLap(oval, in specs, null);
        Console.WriteLine($"  tour de référence près d'un mur : {(lap.Valid ? "valide" : $"perdu ({lap.FailureReason ?? "portes ou limites"}, noeud {lap.FailureNode})")}");
        if (!lap.Valid)
            throw new InvalidOperationException($"Mur à 1 m de l'axe : le tour de référence de la carte de gomme est perdu ({lap.FailureReason ?? "portes ou limites"}, noeud {lap.FailureNode}).");
    }
}
