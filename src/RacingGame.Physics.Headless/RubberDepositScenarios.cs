using RacingGame.Harness;
using System.Numerics;
using RacingGame.Physics.Track;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Replay;
using RacingGame.Session;
using RacingGame.Physics;
using RacingGame.Physics.Headless;

internal static class RubberDepositScenarios
{
    public static void ReplayLap(string vehicleId, VehicleSpecs specs)
    {
        StageSetup oval = SyntheticStage.Oval();
        RubberGrid initial = new(oval.Course.Road.Length, 10);
        initial.Rubber.Fill(.25f);
        ReplayLapRecorder.LapRecording lap = ReplayLapRecorder.RecordLap(oval, "ovale_synthetique", vehicleId, specs,
            "", "", .85f, initialRubber: initial);
        Require(lap.Finished, "tour enregistré complet");
        string path = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rubber-lap-") + ".replay");
        try
        {
            lap.File.Save(path);
            ReplayFile read = ReplayFile.Load(path);
            TrackRubberState rubber = new(oval.Course.Road, read.RubberStart!,
                new RubberSettings { DepositPerJoule = 1e-9f, MarblesPerJoule = 1e-9f });
            VehicleSimulator simulator = new(new SimulationSetup(specs, oval.Terrain, oval.Terrain, Rubber: rubber));
            PhysicsSession session = new(simulator, new ReplaySource(read), oval.Course, oval.Terrain);
            session.ConfigureTrackRubber(rubber, read.RubberStart);
            session.Reset(read.Spawn);
            for (int i = 0; i < read.StepCount; i++)
            {
                PublishedStep step = session.Advance();
                Require(step.Vehicle.State == lap.States[i] && step.Stage == lap.Stages[i], $"rejeu divergent au pas {i + 1}");
            }
        }
        finally { File.Delete(path); File.Delete(path + ".rubber.bin"); }
    }

    public static void Verify()
    {
        RoadAlignment road = new([new RoadFrame(0, Vector3.Zero, Vector2.UnitX, 0, 0),
            new RoadFrame(10, new Vector3(10, 0, 0), Vector2.UnitX, 0, 0)], []);
        RubberSettings settings = new() { DepositPerJoule = .00001f, MarblesPerJoule = .00001f };
        TrackRubberState state = new(road, new RubberGrid(10, 3), settings);
        byte[] empty = state.Grid.ContentHash();
        state.DepositFromWheel(1, 0, 0, 0, 1000, 0, .01f);
        Require(empty.AsSpan().SequenceEqual(state.Grid.ContentHash()), "énergie nulle");
        state.DepositFromWheel(1, 0, 0, 10000, 1000, 0, .01f);
        state.Grid.Sample(1, 0, out float rubber, out float marbles);
        Require(rubber > 0 && marbles == 0, "gomme sous la roue, aucune bille sous le seuil");
        state.Grid.Sample(1, 2, out rubber, out _);
        Require(rubber == 0, "gomme limitée à la trajectoire");
        state.DepositFromWheel(1, 0, 1, 30000, 1000, 0, .01f);
        state.Grid.Sample(1, 1.2f, out _, out float thrown);
        state.Grid.Sample(1, -1.2f, out _, out float opposite);
        Require(thrown > 0 && opposite == 0, "projection des billes du côté de la dérive");
        state.DepositFromWheel(1, 1.2f, 0, 0, 1000, 2, .01f);
        state.Grid.Sample(1, 1.2f, out _, out float swept);
        Require(swept < thrown, "balayage des billes");

        string path = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rubber-") + ".replay");
        try
        {
            ReplayFile file = new(new ReplayHeader { VehicleId = "test", StageId = "test", PhysicsHz = 400 },
                default, [], state.Grid, .5f);
            file.Save(path);
            Require(ReplayFile.Load(path).RubberStart is not null, "lecture de la grille jointe");
            File.WriteAllBytes(path + ".rubber.bin", [0]);
            bool rejected = false;
            try { ReplayFile.Load(path); } catch (InvalidDataException) { rejected = true; }
            Require(rejected, "grille jointe altérée refusée");
        }
        finally { File.Delete(path); File.Delete(path + ".rubber.bin"); }
    }

    private static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
}
