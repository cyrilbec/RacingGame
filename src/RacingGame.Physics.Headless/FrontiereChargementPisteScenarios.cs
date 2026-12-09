using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Track;
using RacingGame.Host;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Équivalence du chargement de la piste : longueur du parcours, points de contrôle, grilles de gomme et d'eau,
/// maillage de la superposition, météo programmée et composé de pneu de <see cref="SessionInfo"/> égalent la lecture de
/// <see cref="StageSetup"/> et <see cref="ReplayConditions"/> ; quelques valeurs de Sebring sont figées en constantes.
/// </summary>
internal static class FrontiereChargementPisteScenarios
{
    private const string VehicleId = "2024_porsche_992_gt3_r";
    private const string StageId = "sebring";

    // Références relevées sur sebring, puis figées. À RECALIBRER : valeurs d'Imola (4940,3604 m, 4 points, 9881 cellules) remplacées par celles de Sebring.
    private const float RefRoadLengthMeters = 5843.231f;
    private const int RefCheckpointCount = 2;
    private const int RefVertexCount = 1370863;
    private const int RefIndexCount = 1372002;
    private const int RefRubberStationCells = 11687;
    private const int RefRubberLateralCells = 192;

    public static void Verify()
    {
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-frontiere-piste-"));
        Directory.CreateDirectory(userData);
        try { Run(userData); }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void Run(string userData)
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        EngineCoordinates godot = new(EngineAxes.Godot);
        HostContent content = new DirectoryHostContent(clientRoot, userData, HostEngine.Godot);

        // Piste par défaut, sèche, avec état de gomme.
        using (GameHost host = GameHost.Create(new HostOptions { Content = content, VehicleId = VehicleId, StageId = StageId, RubberLevel = .5f }))
        {
            host.Compose();
            StageInfo info = host.Info.Stage;
            StageSetup stage = host.Stage;
            Require(info.Id == host.StageId && info.Id == StageId, "Stage.Id");
            Same(info.RoadLengthMeters, stage.Course.Road.Length, "RoadLengthMeters");
            Same(info.StartStation, stage.Course.StartStation, "StartStation");
            Same(info.FinishStation, stage.Course.FinishStation, "FinishStation");
            Require(info.CheckpointStations.Count == stage.Course.CheckpointStations.Length, "nombre de points de contrôle");
            for (int i = 0; i < info.CheckpointStations.Count; i++) Same(info.CheckpointStations[i], stage.Course.CheckpointStations[i], $"CheckpointStations[{i}]");

            // Grilles : gomme de l'état, eau absente en temps sec.
            Require(host.Rubber is { } rubber && info.Rubber is { } grid, "Stage.Rubber présente avec un niveau de gomme");
            RubberGridInfo g = info.Rubber!.Value;
            Require(g.StationCells == host.Rubber!.Grid.StationCells && g.LateralCells == host.Rubber.Grid.LateralCells, "Rubber : cellules");
            Same(g.HalfWidthMeters, host.Rubber.Grid.HalfWidthMeters, "Rubber.HalfWidthMeters");
            Require((info.Water is null) == (host.Water is null) && info.Water is null, "Stage.Water absente en temps sec");

            // Maillage de la superposition : même construction, convertie par le préréglage Godot.
            OverlayMeshInfo mesh = info.OverlayMesh.GetAwaiter().GetResult();
            RubberOverlayMesh expected = RubberOverlayGeometry.Build(stage.Terrain.Triangles, stage.Course.Road);
            Require(mesh.Positions.Length == expected.Positions.Length && mesh.Normals.Length == expected.Normals.Length
                && mesh.Uvs.Length == expected.Uvs.Length && mesh.Indices.Length == expected.Indices.Length, "maillage : comptes");
            Require(mesh.Indices.AsSpan().SequenceEqual(expected.Indices), "maillage : indices");
            int last = mesh.Positions.Length - 1;
            Require(mesh.Positions[0] == godot.Position(expected.Positions[0]) && mesh.Positions[last] == godot.Position(expected.Positions[last]),
                "maillage : premier et dernier sommet");
            Require(mesh.Normals[0] == godot.Direction(expected.Normals[0]) && mesh.Normals[last] == godot.Direction(expected.Normals[last]),
                "maillage : première et dernière normale");
            Require(mesh.Uvs[0] == expected.Uvs[0] && mesh.Uvs[last] == expected.Uvs[last], "maillage : UV");

            // Route : cadre au quart du parcours.
            float station = stage.Course.Road.Length * .25f;
            RoadFrame frame = stage.Course.Road.At(station);
            RoadFrameInfo at = info.RoadFrameAt(station);
            Require(at.Center == godot.Position(frame.Center) && at.Forward == godot.Direction(new Vector3(frame.Forward.X, frame.Forward.Y, 0f)),
                "RoadFrameAt");

            // Conditions par défaut : sec, composé de la voiture.
            Require(host.Info.Conditions.TireCompound is null && host.Info.Conditions.WeatherTimeScale == 1d, "Conditions par défaut");
            Require(host.Info.Conditions.Weather.Count == 1 && host.Info.Conditions.Weather[0].Intensity == 0f, "météo sèche");

            // Constantes figées.
            Same(info.RoadLengthMeters, RefRoadLengthMeters, "référence RoadLengthMeters");
            Require(info.CheckpointStations.Count == RefCheckpointCount, $"référence points de contrôle : {info.CheckpointStations.Count}");
            Require(mesh.Positions.Length == RefVertexCount, $"référence sommets : {mesh.Positions.Length}");
            Require(mesh.Indices.Length == RefIndexCount, $"référence indices : {mesh.Indices.Length}");
            Require(g.StationCells == RefRubberStationCells, $"référence gomme, cellules de station : {g.StationCells}");
            Require(g.LateralCells == RefRubberLateralCells, $"référence gomme, cellules latérales : {g.LateralCells}");
        }

        // Pluie programmée, piste détrempée, composé nommé : météo, composé et grille d'eau suivent ReplayConditions.
        HostConditions conditions = new(HostWeatherPreset.Constant, 30f, 0, 2d, HostInitialWater.Soaked, "slick");
        using (GameHost host = GameHost.Create(new HostOptions { Content = content, VehicleId = VehicleId, StageId = StageId, Conditions = conditions }))
        {
            host.Compose();
            ConditionsInfo c = host.Info.Conditions;
            ReplayConditions read = host.Conditions;
            Require(c.TireCompound == read.TireCompound && c.TireCompound == "slick", "Conditions.TireCompound");
            Require(c.WeatherTimeScale == read.Weather.TimeScale, "Conditions.WeatherTimeScale");
            Require(c.Weather.Count == read.Weather.Keys.Count, "Conditions.Weather : nombre de clés");
            for (int i = 0; i < c.Weather.Count; i++)
            {
                WeatherKey k = read.Weather.Keys[i];
                Require(c.Weather[i] == new WeatherKeyInfo(k.TimeSeconds, k.Intensity, k.CloudCover01, k.AirTemperatureC), $"Conditions.Weather[{i}]");
            }
            Require(host.Water is { } water && host.Info.Stage.Water is { } w, "Stage.Water présente sous la pluie");
            WaterGridInfo wg = host.Info.Stage.Water!.Value;
            Require(wg.StationCells == host.Water!.Layout.StationCells && wg.LateralCells == host.Water.Layout.LateralCells, "Water : cellules");
            Same(wg.HalfWidthMeters, host.Water.Layout.HalfWidthMeters, "Water.HalfWidthMeters");
            Same(wg.WetnessReferenceMeters, host.Water.Settings.WetnessReferenceMeters, "Water.WetnessReferenceMeters");
        }
    }

    private static void Same(float actual, float expected, string name) =>
        Require(BitConverter.SingleToInt32Bits(actual) == BitConverter.SingleToInt32Bits(expected), $"{name} : {actual:R} au lieu de {expected:R}");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
