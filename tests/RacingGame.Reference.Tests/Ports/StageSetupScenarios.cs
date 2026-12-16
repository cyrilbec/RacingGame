using RacingGame.Physics;
using System.Numerics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Reference.Tests;

internal static class StageSetupScenarios
{
    public static void Verify(Func<string, string> manifestPath, StageSetup stage)
    {
        const string id = "2024_porsche_992_gt3_r";
        VehiclePackageDefinition package = VehicleConfigLoader.LoadPackage(manifestPath(id));
        Require(package.SchemaVersion == 1 && package.Id == id && package.Visual.Scene == "model.tscn",
            $"le manifeste véhicule v1 de {id} doit rester lisible");
        VerifySpawn(stage, package.Physics.ToVehicleSpecs(), id);
        VerifyGeometryOwnership();
    }

    private static void VerifySpawn(StageSetup stage, in VehicleSpecs specs, string id)
    {
        VehicleSpawn spawn = stage.GetSpawn(in specs, out float sag);
        RoadFrame road = stage.Course.Road.At(stage.Course.SpawnStation);
        Require(stage.Terrain.TryQuery(road.Center, out TrackSurfaceSample ground) && ground.Surface == SurfaceType.TarmacDry,
            $"asphalte absent au départ de {id}");
        Vector3 front = Vector3.Transform(Vector3.UnitX, spawn.Orientation);
        Require(spawn.InitialGear == 1 &&
            new Vector2(spawn.PositionMeters.X, spawn.PositionMeters.Y) == road.XY &&
            MathF.Abs(spawn.PositionMeters.Z - (ground.HeightMeters + specs.CenterOfMassHeightMeters - sag + .05f)) < .001f &&
            Vector2.Dot(Vector2.Normalize(new(front.X, front.Y)), road.Forward) > .9999f,
            $"pose de départ invalide pour {id}");
        Require(!stage.Terrain.TryQueryCollision(spawn.PositionMeters, 1.1f, out _), $"départ encombré pour {id}");

        VehicleSimulator simulator = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        const int maxLaunchSteps = 2000;
        PhysicsSession session = new(simulator,
            new ScriptedDriver(Enumerable.Repeat(new DriverInputs { Throttle = .55f, RequestedGear = 1 }, maxLaunchSteps)),
            stage.Course, stage.Terrain);
        session.Reset(in spawn);
        PublishedStep step = default;
        for (int i = 0; i < maxLaunchSteps && !step.Stage.IsRunning; i++) step = session.Advance();
        PhysicsTelemetry telemetry = simulator.ReadTelemetry();
        Require(step.Stage.IsRunning && telemetry.FrontLeft.HasContact && telemetry.FrontRight.HasContact &&
            telemetry.RearLeft.HasContact && telemetry.RearRight.HasContact &&
            telemetry.FrontLeft.Surface == SurfaceType.TarmacDry && telemetry.FrontRight.Surface == SurfaceType.TarmacDry,
            $"{id} ne franchit pas l’arche en restant en appui sur l’asphalte");
        Require(session.TryReadSteeringTorque(out SteeringTorqueSample torque) && torque.IsValid &&
            torque.Attempt == step.Attempt && torque.Tick == step.Tick && float.IsFinite(torque.SteeringWheelTorqueNm),
            $"{id} doit publier un couple de direction valide au départ");
    }

    private static void VerifyGeometryOwnership()
    {
        TrackTriangle[] triangles = [new(Vector3.UnitZ, new Vector3(2f, 0f, 1f), new Vector3(0f, 2f, 1f),
            SurfaceMaterialId.Asphalt, 1f)];
        ITrackQuery surface = new FlatBvhTrackQuery(triangles);
        ITrackCollisionQuery barriers = new FlatBvhTrackQuery([], [
            new TrackBarrier(Vector3.UnitZ, new Vector3(0f, 2f, 1f))
        ]);

        triangles[0] = default;
        Vector3 probe = new(0.5f, 0.5f, 1f);
        Require(surface.TryQuery(in probe, out TrackSurfaceSample ground) && ground.HeightMeters == 1f &&
            ground.Normal == Vector3.UnitZ, "le BVH ne doit pas dépendre d’un tableau modifiable de l’appelant");
        Require(barriers.TryQueryCollision(in probe, 0.75f, out TrackCollisionSample collision) &&
            collision.PenetrationMeters == 0.25f && collision.Normal == Vector3.UnitX &&
            !barriers.TryQueryCollision(in probe, 0.25f, out _),
            "les barrières peuvent être fournies séparément de la surface");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
