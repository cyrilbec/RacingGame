using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.Physics.Headless;

/// <summary>Adversaires dans la session (plan 29, prompt 05) : solo inchangé, voitures indépendantes, eau, coût, instantané.</summary>
internal static class AdversairesScenarios
{
    private const int Hz = 400;
    private const float Spacing = 200f;
    private static readonly SimulationRate Rate = new(Hz);

    private sealed class ManeuverDriver(SolverFingerprintScenarios.Maneuver maneuver, float ratio) : IDriverCommandSource
    {
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) =>
            maneuver.Inputs((step.StepNumber - 1) / (float)Hz, ratio);
    }

    internal sealed class ConstantDriver(DriverInputs command) : IDriverCommandSource
    {
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => command;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Adversaires : {message}.");
    }

    private static SolverFingerprintScenarios.Maneuver Find(string name) =>
        SolverFingerprintScenarios.Maneuvers.First(m => m.Name == name);

    internal static VehicleSpawn Pose(VehicleSpecs specs, float x, float y, Quaternion? orientation = null)
    {
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        return new VehicleSpawn(new Vector3(x, y, specs.CenterOfMassHeightMeters - sag), orientation ?? Quaternion.Identity);
    }

    internal static VehicleSimulator Solver(VehicleSpecs specs, bool opponent) =>
        new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry), AdvancesTrackState: !opponent));

    /// <summary>Joueur en (0, <paramref name="playerY"/>), adversaires à 200 m l'un de l'autre le long de Y.</summary>
    private static (PhysicsSession Session, VehicleSimulator Player) Build(VehicleSpecs specs, IDriverCommandSource player,
        float playerY, params IDriverCommandSource[] opponents)
    {
        VehicleSimulator solver = Solver(specs, opponent: false);
        PhysicsSession session = new(solver, player, rate: Rate);
        for (int i = 0; i < opponents.Length; i++)
            session.AddOpponent(Solver(specs, opponent: true), opponents[i], Pose(specs, 0f, playerY + Spacing * (i + 1)));
        session.Reset(Pose(specs, 0f, playerY));
        return (session, solver);
    }

    private static ReadOnlySpan<byte> Bytes(in OpponentState state) =>
        MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(in state, 1));

    // ---- solo identique --------------------------------------------------------------------------------------------

    public static void SoloIdentical(VehicleConfiguration configuration, VehicleSpecs specs, StageSetup stage)
    {
        var maneuver = Find("depart-arrete-passages-montants");
        const int steps = 1200;

        (string Hash, byte[] State, int Size) Run(IReadOnlyList<OpponentRequest>? opponents)
        {
            ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, Rate,
                DriverOverride: new ManeuverDriver(maneuver, specs.SteeringRatio), Opponents: opponents));
            composed.Session.Reset(composed.Spawn);
            Require(composed.Session.OpponentCount == 0, "un adversaire est apparu sans demande");
            VehicleSimulator solver = (VehicleSimulator)composed.Solver;
            using SolverFingerprintScenarios.BitHasher hasher = new();
            for (int i = 0; i < steps; i++)
            {
                PublishedStep step = composed.Session.Advance();
                Require(step.OpponentCount == 0, "OpponentCount non nul sans adversaire");
                VehicleFrame frame = step.Vehicle;
                hasher.Frame(in frame);
                hasher.Telemetry(solver);
            }
            byte[] state = new byte[composed.Session.StateSizeBytes];
            composed.Session.SaveState(state);
            return (hasher.Finish(), state, composed.Session.StateSizeBytes);
        }

        var none = Run(null);
        var empty = Run([]);
        Require(none.Hash == empty.Hash && none.State.AsSpan().SequenceEqual(empty.State),
            "une liste d'adversaires vide change l'empreinte ou l'état de la session");
        Console.WriteLine($"    solo : {steps} pas, empreinte {none.Hash[..12]}…, état {none.Size} octets");
    }

    // ---- voitures indépendantes ------------------------------------------------------------------------------------

    public static void Independent(VehicleSpecs specs)
    {
        var maneuver = Find("acceleration-en-virage-antipatinage");
        const int steps = 2000;
        ManeuverDriver Driver() => new(maneuver, specs.SteeringRatio);

        (PhysicsSession duo, VehicleSimulator duoSolver) = Build(specs, Driver(), 0f, Driver());
        (PhysicsSession soloA, VehicleSimulator soloASolver) = Build(specs, Driver(), 0f);
        (PhysicsSession soloB, VehicleSimulator soloBSolver) = Build(specs, Driver(), Spacing);
        using SolverFingerprintScenarios.BitHasher duoHash = new(), aHash = new();
        using IncrementalHash duoOpponent = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using IncrementalHash soloOpponent = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        for (int i = 0; i < steps; i++)
        {
            PublishedStep d = duo.Advance(), a = soloA.Advance(), b = soloB.Advance();
            Require(d.OpponentCount == 1, "OpponentCount attendu 1");
            VehicleFrame duoFrame = d.Vehicle, aFrame = a.Vehicle, bFrame = b.Vehicle;
            duoHash.Frame(in duoFrame); duoHash.Telemetry(duoSolver);
            aHash.Frame(in aFrame); aHash.Telemetry(soloASolver);
            OpponentState expected = OpponentState.From(in bFrame);
            OpponentState published = d.Opponents[0];
            Require(Bytes(in published).SequenceEqual(Bytes(in expected)), $"l'adversaire diffère de la voiture seule au pas {i + 1}");
            duoOpponent.AppendData(Bytes(in published));
            soloOpponent.AppendData(Bytes(in expected));
        }
        Require(duoHash.Finish() == aHash.Finish(), "le joueur diffère de la voiture seule");
        Require(Convert.ToHexString(duoOpponent.GetHashAndReset()) == Convert.ToHexString(soloOpponent.GetHashAndReset()), "empreinte de l'adversaire");
        Require(duo.CarContactCount == 0, $"{duo.CarContactCount} contact(s) entre voitures à 200 m");
        _ = soloBSolver;
    }

    // ---- eau avancée par le seul joueur ----------------------------------------------------------------------------

    public static void WaterAdvancedByPlayerOnly(VehicleSpecs specs)
    {
        const float length = 1000f, halfWidth = 6f;
        TrackWaterState NewWater()
        {
            RoadAlignment road = new([new RoadFrame(0, Vector3.Zero, Vector2.UnitX, 0, 0), new RoadFrame(length, new(length, 0, 0), Vector2.UnitX, 0, 0)], []);
            TrackWaterState water = new(road, TrackDrainageMap.Uniform(TrackDrainageMap.CreateLayout(length, halfWidth), .02f),
                new TrackWaterSettings(), new WeatherTimeline([new(0, 50, .8f, 15f), new(1200, 50, .8f, 15f), new(1201, 0, .5f, 18f)]));
            water.Reset(InitialTrackWater.Wet);
            return water;
        }

        string Run(bool advances, bool manual)
        {
            TrackWaterState water = NewWater();
            VehicleSimulator solver = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry), Water: water, AdvancesTrackState: advances));
            solver.Reset(Pose(specs, 100f, 0f));
            DriverInputs command = new() { RequestedGear = 1, Throttle = .6f };
            double time = 0;
            float dt = 1f / Hz;
            for (int i = 0; i < 800; i++)
            {
                solver.Step(dt, in command);
                if (manual) { water.Step(time, dt); water.PublishIfDue(time); time += dt; }
            }
            return Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes<float>(water.Depths)));
        }

        string advanced = Run(true, false), skipped = Run(false, false), replaced = Run(false, true);
        Require(advanced != skipped, "AdvancesTrackState = false n'a aucun effet sur l'eau");
        Require(advanced == replaced, "l'eau avancée à la main diffère de l'eau avancée par le solveur");
    }

    // ---- coût par voiture ------------------------------------------------------------------------------------------

    public static void Cost(VehicleSpecs specs)
    {
        var maneuver = Find("acceleration-en-virage-antipatinage");
        const int warmUp = 400, measured = 2000;
        double baseline = 0;
        long baselineBytes = 0;
        foreach (int count in new[] { 0, 1, 5, 15 })
        {
            IDriverCommandSource[] opponents = new IDriverCommandSource[count];
            for (int i = 0; i < count; i++) opponents[i] = new ManeuverDriver(maneuver, specs.SteeringRatio);
            (PhysicsSession session, _) = Build(specs, new ManeuverDriver(maneuver, specs.SteeringRatio), 0f, opponents);
            for (int i = 0; i < warmUp; i++) session.Advance();
            long before = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < measured; i++) session.Advance();
            double microseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds * 1000 / measured;
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            if (count == 0) { baseline = microseconds; baselineBytes = bytes; }
            Console.WriteLine($"    {count,2} adversaire(s) : {microseconds:F2} µs/pas" +
                (count == 0 ? "" : $", {(microseconds - baseline) / count:F2} µs par adversaire") + $", {bytes} octet(s) alloué(s) sur {measured} pas");
            Require(bytes <= baselineBytes, $"{count} adversaire(s) : {bytes} octets alloués sur {measured} pas, {baselineBytes} sans adversaire");
        }
    }

    // ---- instantané de la session ----------------------------------------------------------------------------------

    public static void Snapshot(VehicleSpecs specs)
    {
        DriverInputs Command(float steering) => new() { RequestedGear = 2, Throttle = .8f, SteeringWheelAngleRad = steering * specs.SteeringRatio };
        (PhysicsSession, VehicleSimulator) New() =>
            Build(specs, new ConstantDriver(Command(.02f)), 0f, new ConstantDriver(Command(-.03f)), new ConstantDriver(Command(.05f)));

        int solo = Build(specs, new ConstantDriver(Command(.02f)), 0f).Session.StateSizeBytes;
        (PhysicsSession a, VehicleSimulator aSolver) = New();
        Require(a.StateSizeBytes - solo == 2 * Solver(specs, true).StateSizeBytes, "la taille de l'état doit compter deux solveurs adversaires de plus");
        for (int i = 0; i < 600; i++) a.Advance();
        byte[] state = new byte[a.StateSizeBytes];
        a.SaveState(state);
        string h1 = Tail(a, aSolver);

        (PhysicsSession b, VehicleSimulator bSolver) = New();
        for (int i = 0; i < 250; i++) b.Advance();
        b.LoadState(state);
        string h2 = Tail(b, bSolver);
        Require(h1 == h2, $"après LoadState, les 400 pas suivants divergent (empreinte {h1[..12]}… contre {h2[..12]}…)");

        static string Tail(PhysicsSession session, VehicleSimulator solver)
        {
            using SolverFingerprintScenarios.BitHasher player = new();
            using IncrementalHash opponents = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            for (int i = 0; i < 400; i++)
            {
                PublishedStep step = session.Advance();
                VehicleFrame frame = step.Vehicle;
                player.Frame(in frame);
                player.Telemetry(solver);
                for (int k = 0; k < step.OpponentCount; k++)
                {
                    OpponentState opponent = step.Opponents[k];
                    opponents.AppendData(Bytes(in opponent));
                }
            }
            return player.Finish() + Convert.ToHexString(opponents.GetHashAndReset());
        }
    }
}
