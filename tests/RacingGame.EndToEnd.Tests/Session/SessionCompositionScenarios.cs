using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.EndToEnd.Tests;

internal static class SessionCompositionScenarios
{
    public static void Verify(VehicleConfiguration configuration, VehicleSpecs specs, StageSetup stage)
    {
        SimulationRate rate = new(400);
        SessionCompositionRequest request = new(configuration, specs, stage, rate);
        VehicleSpawn expectedSpawn = stage.GetSpawn(in specs, out float expectedSag);
        ComposedSession normal = SessionComposer.Compose(request);
        Require(normal.Driver is not null && normal.ReplaySource is null && normal.Spawn == expectedSpawn &&
            normal.StaticSagMeters == expectedSag && normal.Solver is VehicleSimulator, "composition normale");
        DriverInputs command = new() { Throttle = .6f, RequestedGear = 1 };
        ComposedSession injected = SessionComposer.Compose(request with { DriverOverride = new ScriptedDriver([command]) });
        Require(injected.Driver is null && injected.ReplaySource is null, "source injectée");
        injected.Session.Reset(in expectedSpawn);
        Require(injected.Session.Advance().SameAs(NewSession(expectedSpawn).Advance()), "commande injectée transmise au solveur");
        VehicleSpawn replaySpawn = expectedSpawn with { PositionMeters = expectedSpawn.PositionMeters + new Vector3(0f, 0f, .1f) };
        PublishedStep recorded = NewSession(replaySpawn, withRubber: false).Advance(); // le fichier de rejeu ne porte pas de grille de gomme
        ReplayFile original = new(new ReplayHeader { VehicleId = "test", StageId = "test", PhysicsHz = 400 }, replaySpawn, [command]);
        using MemoryStream stream = new();
        original.Write(stream);
        stream.Position = 0;
        ReplayFile file = ReplayFile.Read(stream);
        ComposedSession replay = SessionComposer.Compose(request with { Replay = file, DriverOverride = new ScriptedDriver([]) });
        Require(replay.Driver is null && replay.ReplaySource is not null && replay.Spawn == replaySpawn && replay.StaticSagMeters == expectedSag,
            "priorité et pose du rejeu");
        replay.Session.Reset(in replaySpawn);
        Require(replay.Session.Advance().SameAs(in recorded) && replay.ReplaySource!.StepsServed == 1, "première publication du rejeu");

        RubberGrid baseline = new(stage.Course.Road.Length, 10f);
        baseline.Rubber.Fill(.8f);
        StageSetup rubberStage = new(stage.Course, stage.Terrain, stage.PitLimitKph, baseline);
        SessionCompositionRequest rubberRequest = request with { Stage = rubberStage, RubberLevel = .5f };
        ComposedSession rubberSession = SessionComposer.Compose(rubberRequest);
        Require(rubberSession.Rubber?.Grid.Rubber[0] == .4f && baseline.Rubber[0] == .8f, "niveau de gomme de la session");
        rubberSession.Session.Reset(in expectedSpawn);
        rubberSession.Session.Advance();
        Require(rubberSession.Rubber?.Latest is not null, "publication de la gomme par la session");
        ComposedSession olderReplay = SessionComposer.Compose(rubberRequest with { Replay = file });
        Require(olderReplay.Rubber is null, "un rejeu sans grille conserve la simulation d'origine");

        try { SessionComposer.Compose(request with { SimulationFactory = _ => null! }); }
        catch (InvalidOperationException e) when (e.Message == "The simulation factory returned no solver.") { return; }
        throw new InvalidOperationException("La fabrique sans solveur doit être refusée.");

        PhysicsSession NewSession(VehicleSpawn spawn, bool withRubber = true)
        {
            // Mêmes entrées que le compositeur : la gomme, la température des pneus et celle de la route agissent sur l'adhérence locale dès le premier pas.
            RubberGrid? initial = withRubber ? stage.RubberBaseline?.Clone() : null;
            initial?.Scale(Math.Clamp(request.RubberLevel, 0f, 1f));
            TrackRubberState? rubber = initial is null ? null : new(stage.Course.Road, initial, stage.RubberSettings);
            TireStartConditions tires = new(stage.Weather.Evaluate(0).AirTemperatureC, stage.TireBlanketC, stage.TireBlanketC);
            PhysicsSession session = new(new VehicleSimulator(new SimulationSetup(specs, stage.Terrain, stage.Terrain, PitLimitKph: stage.PitLimitKph,
                Rubber: rubber, Damage: request.Damage, Tires: tires)), new ScriptedDriver([command]), stage.Course, stage.Terrain, rate);
            if (rubber is not null) session.ConfigureTrackRubber(rubber, null);
            if (stage.TireBarriers.Length > 0) session.ConfigureTireBarriers(stage.TireBarriers);
            if (stage.MobileObjects.Length > 0) session.ConfigureMobileObjects(stage.MobileObjects, stage.Terrain);
            session.ConfigureTireAmbient(stage.Weather);
            session.Reset(in spawn);
            return session;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Composition de session : {message}.");
    }
}
