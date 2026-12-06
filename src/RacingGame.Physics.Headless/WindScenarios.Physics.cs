using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

/// <summary>Vent dans la physique, la session et le replay : empreinte inchangée sans vent, traînée relative, dérive latérale, adversaires, rejeu au bit.</summary>
internal static partial class WindScenarios
{
    private const int Hz = 400;
    /// <summary>Pas de la mesure latérale : le lacet par girouette inverse ensuite la dérive en position, la vitesse latérale initiale suit le signe du vent.</summary>
    private const int Lateral = 600;
    private static readonly FlatTrack Flat = new(SurfaceType.TarmacDry);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_velocity")]
    private static extern ref Vector3 Velocity(VehicleSimulator simulator);

    public static void VerifyPhysics(string manifest)
    {
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(manifest).Physics;
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        StageSetup stage = SyntheticStage.Oval();
        SimulationRate rate = new(Hz);
        DriverInputs[] script = WeatherScript(3000);
        WindSettings storm = new(WindMode.Storm, 270f, 5u, true);

        // Sans Wind : empreinte identique à la composition actuelle ; calme, ActsOnCar faux : identique au bit.
        ulong reference = HashComposed(configuration, specs, stage, rate, script, null);
        Require(reference == HashComposed(configuration, specs, stage, rate, script, null), "empreinte non répétable");
        Require(reference == HashComposed(configuration, specs, stage, rate, script, storm with { ActsOnCar = false }), "ActsOnCar faux : différent du calme");
        Require(reference == HashComposed(configuration, specs, stage, rate, script, new(WindMode.Calm, 90f, 5u, true)), "vent calme : différent de l'absence de vent");
        Require(reference != HashComposed(configuration, specs, stage, rate, script, storm), "le vent Storm n'a aucun effet");

        // Traînée à vitesse égale : vent de face > calme > vent arrière (voiture vers +X, vent soufflant vers -X = de face).
        float head = Drag(specs, new(-10f, 0f, 0f)), still = Drag(specs, default), tail = Drag(specs, new(10f, 0f, 0f));
        Require(head > still + 1f && still > tail + 1f, $"traînée de face {head:F1} / calme {still:F1} / arrière {tail:F1} N");

        // Vent de travers Storm, ligne droite volant fixe : écart latéral du signe du vent (ISO 8855 : Y vers la gauche).
        float calmY = LateralAfter(specs, null, 0, out _), towardsLeft = LateralAfter(specs, new(WindMode.Storm, 270f, 5u, true), 0, out _),
            towardsRight = LateralAfter(specs, new(WindMode.Storm, 90f, 5u, true), 0, out _);
        Require(towardsLeft - calmY > .001f && towardsRight - calmY < -.001f, $"dérive latérale : calme {calmY:F4}, gauche {towardsLeft:F4}, droite {towardsRight:F4} m/s");
        Require(SideForce(specs, new(0f, 10f, 0f)) > 0f && SideForce(specs, new(0f, -10f, 0f)) < 0f, "force aéro latérale du signe du vent");

        // Adversaire : même vent que le joueur.
        float playerDelta = towardsLeft - calmY;
        float opponentCalm = LateralAfter(specs, null, 1, out _), opponentWind = LateralAfter(specs, new(WindMode.Storm, 270f, 5u, true), 1, out _);
        Require(MathF.Abs((opponentWind - opponentCalm) - playerDelta) < .2f * playerDelta, $"adversaire : écart {opponentWind - opponentCalm:F4} m/s contre joueur {playerDelta:F4} m/s");
        Require(LateralAfter(specs, storm with { ActsOnCar = false }, 1, out _) == opponentCalm, "ActsOnCar faux : adversaire non calme");

        // Enregistrement puis rejeu au bit : le vent vient de l'en-tête.
        ReplayRecorder recorder = new(new ScriptedDriver(script), script.Length);
        ComposedSession recording = SessionComposer.Compose(new(configuration, specs, stage, rate, DriverOverride: recorder, Wind: storm));
        VehicleSpawn spawn = recording.Spawn;
        recording.Session.Reset(in spawn);
        ulong recordedHash = Hash(recording.Session, script.Length, out PublishedStep last);
        ReplayConditions conditions = new(stage.Weather, stage.InitialWater, stage.TireCompound, storm);
        Require(!conditions.IsDefault, "un vent n'est pas une condition par défaut");
        ReplayHeader header = new ReplayHeader
        {
            VehicleId = "porsche", StageId = "oval", PhysicsHz = Hz, Integrity = ReplayIntegrity.FromStep(in last)
        }.With(in conditions);
        using MemoryStream stream = new();
        recorder.ToFile(header, spawn).Write(stream);
        stream.Position = 0;
        ReplayFile read = ReplayFile.Read(stream);
        Require(ReplayConditionsCodec.Read(read.Header).Wind == storm, "vent perdu à l'écriture ou à la lecture");
        ComposedSession replay = SessionComposer.Compose(new(configuration, specs, stage, rate, Replay: read));
        VehicleSpawn replaySpawn = read.Spawn;
        replay.Session.Reset(in replaySpawn);
        Require(Hash(replay.Session, script.Length, out _) == recordedHash, "rejeu avec vent : empreinte différente");
        Require(recordedHash == HashComposed(configuration, specs, stage, rate, script, storm), "enregistrement avec vent non répétable");

        // Replay sans clés : Wind null.
        ReplayHeader plain = new() { VehicleId = "porsche", StageId = "oval", PhysicsHz = Hz };
        Require(ReplayConditionsCodec.Read(plain).Wind is null && ReplayConditions.Dry.IsDefault, "replay sans clés : Wind doit être null");
        Dictionary<string, string> broken = new(header.DriverParameters) { [ReplayConditionsCodec.WindModeKey] = "Ouragan" };
        bool refused = false;
        try { ReplayConditionsCodec.Read(header with { DriverParameters = broken }); } catch (InvalidDataException) { refused = true; }
        Require(refused, "mode de vent inconnu accepté");

        // 0 allocation par pas avec le vent actif.
        PhysicsSession session = Session(specs, storm, 0, null);
        for (int i = 0; i < 400; i++) session.Advance();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) session.Advance();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(bytes == 0, $"allocations : {bytes} octets sur 1 000 pas avec vent");
        Console.WriteLine($"  traînée {head:F0}/{still:F0}/{tail:F0} N, vitesse latérale Storm {towardsLeft - calmY:+0.0000;-0.0000} m/s, empreinte rejeu {recordedHash:X16}.");
    }

    private static float Drag(VehicleSpecs specs, Vector3 wind)
    {
        VehicleSimulator sim = new(new SimulationSetup(specs, Flat));
        sim.Reset(Spawn(specs, 0f));
        Velocity(sim) = new Vector3(40f, 0f, 0f);
        sim.SetWind(wind);
        sim.Step(1f / Hz, default);
        return sim.ReadTelemetry().Aero?.DragNewtons ?? throw new InvalidOperationException("pas de télémétrie aéro");
    }

    private static float SideForce(VehicleSpecs specs, Vector3 wind)
    {
        VehicleSimulator sim = new(new SimulationSetup(specs, Flat));
        sim.Reset(Spawn(specs, 0f));
        Velocity(sim) = new Vector3(40f, 0f, 0f);
        sim.SetWind(wind);
        sim.Step(1f / Hz, default);
        return sim.ReadTelemetry().Aero?.ForceNewtons.Y ?? throw new InvalidOperationException("pas de télémétrie aéro");
    }

    private static float LateralAfter(VehicleSpecs specs, WindSettings? wind, int opponents, out PhysicsSession session)
    {
        session = Session(specs, wind, 0, opponents);
        PublishedStep last = default;
        for (int i = 0; i < Lateral; i++)
            last = session.Advance();
        return opponents == 0 ? last.Vehicle.State.LinearVelocityMps.Y : last.Opponents[0].LinearVelocityMps.Y;
    }

    private static PhysicsSession Session(VehicleSpecs specs, WindSettings? wind, float y, int? opponents)
    {
        DriverInputs[] script = WeatherScript(3000 + 1400);
        PhysicsSession session = new(new VehicleSimulator(new SimulationSetup(specs, Flat)), new ScriptedDriver(script), rate: new SimulationRate(Hz));
        if (opponents is > 0)
            session.AddOpponent(new VehicleSimulator(new SimulationSetup(specs, Flat, AdvancesTrackState: false)), new ScriptedDriver(script),
                Pose(specs, 0f, 200f));
        session.ConfigureOpponentWorkers(0);
        if (wind is { ActsOnCar: true } w) session.ConfigureWind(new WindModel(WeatherTimeline.Dry, w));
        session.Reset(Pose(specs, 0f, y));
        return session;
    }

    private static DriverInputs[] WeatherScript(int steps) => WeatherReplayScenarios.Script(steps);

    private static VehicleSpawn Spawn(VehicleSpecs specs, float height) => Pose(specs, 0f, 0f) with { };

    private static VehicleSpawn Pose(VehicleSpecs specs, float x, float y) => AdversairesScenarios.Pose(specs, x, y);

    private static ulong HashComposed(VehicleConfiguration configuration, VehicleSpecs specs, StageSetup stage, SimulationRate rate, DriverInputs[] script, WindSettings? wind)
    {
        ComposedSession composed = SessionComposer.Compose(new(configuration, specs, stage, rate, DriverOverride: new ScriptedDriver(script), Wind: wind));
        VehicleSpawn spawn = composed.Spawn;
        composed.Session.Reset(in spawn);
        return Hash(composed.Session, script.Length, out _);
    }

    private static ulong Hash(PhysicsSession session, int steps, out PublishedStep last)
    {
        ulong hash = 14695981039346656037UL;
        last = default;
        for (int i = 0; i < steps; i++)
        {
            last = session.Advance();
            var state = last.Vehicle.State;
            foreach (float value in new[] { state.PositionMeters.X, state.PositionMeters.Y, state.PositionMeters.Z, state.Orientation.X, state.Orientation.Y, state.Orientation.Z, state.Orientation.W })
                hash = (hash ^ (uint)BitConverter.SingleToInt32Bits(value)) * 1099511628211UL;
        }
        return hash;
    }
}
