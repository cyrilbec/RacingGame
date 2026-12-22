using RacingGame.Race.Server;
using RacingGame.Physics;
using RacingGame.Harness;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.Harness;

/// <summary>Adversaires dans la session : solo inchangé, voitures indépendantes, eau, coût, instantané.</summary>
public static class AdversairesScenarios
{
    private const int Hz = 400;
    private const float Spacing = 200f;
    private static readonly SimulationRate Rate = new(Hz);

    public sealed class ManeuverDriver(SolverFingerprintScenarios.Maneuver maneuver, float ratio) : IDriverCommandSource
    {
        public bool ReadsSharedTrackState => false;
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) =>
            maneuver.Inputs((step.StepNumber - 1) / (float)Hz, ratio);
    }

    public sealed class ConstantDriver(DriverInputs command) : IDriverCommandSource
    {
        public bool ReadsSharedTrackState => false;
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => command;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Adversaires : {message}.");
    }

    public static SolverFingerprintScenarios.Maneuver Find(string name) =>
        SolverFingerprintScenarios.Maneuvers.First(m => m.Name == name);

    public static VehicleSpawn Pose(VehicleSpecs specs, float x, float y, Quaternion? orientation = null)
    {
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        return new VehicleSpawn(new Vector3(x, y, specs.CenterOfMassHeightMeters - sag), orientation ?? Quaternion.Identity);
    }

    public static VehicleSimulator Solver(VehicleSpecs specs, bool opponent) =>
        new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry), AdvancesTrackState: !opponent));

    /// <summary>Joueur en (0, <paramref name="playerY"/>), adversaires à 200 m l'un de l'autre le long de Y.</summary>
    private static (PhysicsSession Session, VehicleSimulator Player) Build(VehicleSpecs specs, IDriverCommandSource player,
        float playerY, params IDriverCommandSource[] opponents) => Build(specs, Rate, player, playerY, opponents);

    public static (PhysicsSession Session, VehicleSimulator Player) Build(VehicleSpecs specs, SimulationRate rate,
        IDriverCommandSource player, float playerY, IDriverCommandSource[] opponents, int workers = 0)
    {
        VehicleSimulator solver = Solver(specs, opponent: false);
        PhysicsSession session = new(solver, player, rate: rate);
        for (int i = 0; i < opponents.Length; i++)
            LocalRaceComposer.AddOpponent(session, Solver(specs, opponent: true), opponents[i], Pose(specs, 0f, playerY + Spacing * (i + 1)));
        session.ConfigureOpponentWorkers(workers);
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
                DriverOverride: new ManeuverDriver(maneuver, specs.SteeringRatio), Opponents: opponents, Race: LocalRaceComposer.Attach));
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
        // L'adversaire est la voiture d'indice de grille 1 : sa sous-cadence thermique (4 ms) a la phase 1 mod N (C2, PhysicsSession.ScheduleIfNewMode).
        // La voiture seule de référence prend la même phase ; sans elle, l'intégration thermique tombe sur d'autres pas et diffère au dernier bit.
        soloBSolver.SetTireSubRatePhase(1, Hz);
        using SolverFingerprintScenarios.BitHasher duoHash = new(), aHash = new();
        using IncrementalHash duoOpponent = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using IncrementalHash soloOpponent = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        OpponentState lagged = default;
        for (int i = 0; i < steps; i++)
        {
            PublishedStep d = duo.Advance(), a = soloA.Advance(), b = soloB.Advance();
            Require(d.OpponentCount == 1, "OpponentCount attendu 1");
            VehicleFrame duoFrame = d.Vehicle, aFrame = a.Vehicle, bFrame = b.Vehicle;
            duoHash.Frame(in duoFrame); duoHash.Telemetry(duoSolver);
            aHash.Frame(in aFrame); aHash.Telemetry(soloASolver);
            OpponentState expected = OpponentState.From(in bFrame);
            OpponentState published = d.Opponents[0];
            // L'adversaire arrive par la connexion : l'image du pas n porte son état à la fin du pas n - 1.
            if (i > 0)
            {
                Require(Bytes(in published).SequenceEqual(Bytes(in lagged)), $"l'adversaire diffère de la voiture seule au pas {i + 1}");
                duoOpponent.AppendData(Bytes(in published));
                soloOpponent.AppendData(Bytes(in lagged));
            }
            lagged = expected;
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
            InfoTimingBench timer = InfoTimingBench.Start();
            for (int i = 0; i < measured; i++) session.Advance();
            double microseconds = timer.Microseconds / measured;
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            if (count == 0) { baseline = microseconds; baselineBytes = bytes; }
            Console.WriteLine($"  ~ {count,2} adversaire(s) : {microseconds:F2} µs/pas" +
                (count == 0 ? "" : $", {(microseconds - baseline) / count:F2} µs par adversaire"));
            Console.WriteLine($"    {count,2} adversaire(s) : {bytes} octet(s) alloué(s) sur {measured} pas");
            Require(bytes <= baselineBytes, $"{count} adversaire(s) : {bytes} octets alloués sur {measured} pas, {baselineBytes} sans adversaire");
        }
    }

    // ---- charge à 31 adversaires -----------------------------------------------------------------------------------

    public static void Load(VehicleSpecs specs)
    {
        var maneuver = Find("acceleration-en-virage-antipatinage");
        const int warmUp = 400, measured = 2000, opponentCount = 31;
        foreach (int hz in new[] { 1000, 2000 })
        {
            IDriverCommandSource[] opponents = new IDriverCommandSource[opponentCount];
            for (int i = 0; i < opponentCount; i++) opponents[i] = new ManeuverDriver(maneuver, specs.SteeringRatio);
            (PhysicsSession session, _) = Build(specs, new SimulationRate(hz), new ManeuverDriver(maneuver, specs.SteeringRatio), 0f, opponents,
                PhysicsSession.DefaultOpponentWorkers(opponentCount));
            for (int i = 0; i < warmUp; i++) session.AdvanceBatch(out _);
            long before = GC.GetAllocatedBytesForCurrentThread();
            InfoTimingBench timer = InfoTimingBench.Start();
            for (int i = 0; i < measured; i++) session.AdvanceBatch(out _);
            double microseconds = timer.Microseconds / measured;
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            Console.WriteLine($"  ~ CHARGE {hz} Hz : {microseconds:F1} µs par lot, {microseconds / 1000 * 100:F1} % du budget");
            Console.WriteLine($"    CHARGE {hz} Hz : {bytes} octet(s) sur {measured} lots");
            Require(bytes == 0, $"{bytes} octet(s) alloués sur {measured} lots à {hz} Hz");
        }
    }

    // ---- charge sur circuit ----------------------------------------------------------------------------------------

    internal static VehicleSpawn RoadPose(StageSetup stage, VehicleSpawn player, float station, float offset)
    {
        RoadAlignment road = stage.Course.Road;
        RoadFrame reference = road.At(road.Project(new Vector2(player.PositionMeters.X, player.PositionMeters.Y)).Station);
        float referenceYaw = MathF.Atan2(reference.Forward.Y, reference.Forward.X);
        RoadFrame frame = road.At(Math.Clamp(station, 0f, road.Length));
        Vector3 point = frame.AtOffset(offset);
        point.Z += player.PositionMeters.Z - reference.Center.Z;
        float yaw = MathF.Atan2(frame.Forward.Y, frame.Forward.X);
        Quaternion orientation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, yaw - referenceYaw) * player.Orientation);
        return new VehicleSpawn(point, orientation, player.InitialGear);
    }

    /// <summary>31 adversaires IA sur la spéciale de référence sous pluie, à <paramref name="hz"/> (2 000 Hz par défaut) : répartis (≈ 150 m de station) puis en peloton (deux files, 8 m entre rangs).</summary>
    /// <param name="label">« réparti » : voitures espacées sur le tour ; « peloton » : groupées devant le joueur ; « course » : comme le peloton, en course de 3 tours (directeur, feux, retenue des IA), mesurée après l'extinction des feux.</param>
    /// <param name="limit">Disposition « limite » (B1, plan 143) : les 31 IA sont les pilotes de <see cref="RacingGame.Race.Server.AiRoster"/> du couple (<see cref="IaLimiteScenarios.BenchGrid"/>), répartis comme au « réparti », sur la spéciale telle que donnée (sèche ou mouillée) ; le joueur garde le pilote historique.</param>
    public static void CircuitLoad(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup dry, string label, int hz = 2000, Func<StageSetup, Func<int, IDriverCommandSource>>? limit = null)
    {
        const int warmUp = 400, measured = 2000, opponentCount = 31;
        StageSetup stage = limit is null ? dry.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), InitialTrackWater.FromWeather, null) : dry;
        DriverCapability capability = AiDriverScenarios.CapabilityOf(vehicleId, in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        IDriverCommandSource NewDriver() => new AiDriver(in specs, line, capability, .8f);
        Func<int, IDriverCommandSource>? grid = limit?.Invoke(stage);
        VehicleSpawn player = stage.GetSpawn(in specs, out _);
        RoadAlignment road = stage.Course.Road;
        float playerStation = road.Project(new Vector2(player.PositionMeters.X, player.PositionMeters.Y)).Station;
        // Répartis : 150 m entre deux voitures, resserrés si la route est plus courte ; peloton : devant le joueur.
        float spread = MathF.Min(150f, (road.Length - 20f) / opponentCount);
        OpponentRequest[] opponents = new OpponentRequest[opponentCount];
        for (int i = 0; i < opponentCount; i++)
        {
            VehicleSpawn spawn = label is "réparti" or "limite"
                ? RoadPose(stage, player, 10f + spread * i, i % 2 == 0 ? 2f : -2f)
                : RoadPose(stage, player, playerStation + 40f + 8f * (i / 2), i % 2 == 0 ? -1.5f : 1.5f);
            opponents[i] = new OpponentRequest(configuration, specs, spawn, null);
        }
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(hz),
            DriverOverride: NewDriver(), RubberLevel: 1f, Opponents: opponents, Race: LocalRaceComposer.Attach, OpponentDriverFactory: grid ?? (_ => NewDriver()), RaceLaps: label == "course" ? 3 : 0));
        PhysicsSession session = composed.Session;
        session.Reset(composed.Spawn);
        // En course, l'échauffement va jusqu'à 1 s après l'extinction des feux (S = 7 s) : les IA roulent pendant la mesure.
        int warm = label == "course" ? (int)(8.0 * hz / session.Rate.SubStepsPerBatch) : warmUp;
        for (int i = 0; i < warm; i++) session.AdvanceBatch(out _);
        long parallelBefore = session.ParallelOpponentSteps, serialBefore = session.SerialOpponentSteps;
        long before = GC.GetAllocatedBytesForCurrentThread();
        InfoTimingBench timer = InfoTimingBench.Start();
        for (int i = 0; i < measured; i++) session.AdvanceBatch(out _);
        double microseconds = timer.Microseconds / measured;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine($"  ~ CIRCUIT {label} {hz} Hz{(stage.Weather.IsDry ? ", sec" : ", pluie")} : {microseconds:F1} µs par lot, {microseconds / 1000 * 100:F1} % du budget");
        Console.WriteLine($"    CIRCUIT {label} : {bytes} octet(s) sur {measured} lots");
        Console.WriteLine($"  ~ CIRCUIT {label} : ParallelOpponentSteps {session.ParallelOpponentSteps - parallelBefore}, SerialOpponentSteps {session.SerialOpponentSteps - serialBefore}");
        session.Dispose();
        Require(bytes == 0, $"{bytes} octet(s) alloués sur {measured} lots ({label})");
    }

    // ---- grille IA -------------------------------------------------------------------------------------------------

    /// <summary>5 adversaires à <see cref="AiDriver"/> derrière le joueur (aussi à l'IA) sur le circuit, 60 s : états finis, au moins 3 à plus de 450 m de leur départ et toutes à plus de 300 m (le sillage coûte quelques mètres ; un accrochage entre deux voitures du peloton, sensible au moindre écart d'état, en arrête deux un moment).</summary>
    public static void AiGrid(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup stage)
    {
        const int count = 5, seconds = 60;
        const float minimumTravelMeters = 450f, everyCarMeters = 300f;
        DriverCapability capability = AiDriverScenarios.CapabilityOf(vehicleId, in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        IDriverCommandSource NewDriver() => new AiDriver(in specs, line, capability, .8f);
        VehicleSpawn player = stage.GetSpawn(in specs, out _);
        VehicleSpawn[] grid = GridSpawns.Behind(stage, player, count);
        OpponentRequest[] opponents = new OpponentRequest[count];
        for (int i = 0; i < count; i++) opponents[i] = new OpponentRequest(configuration, specs, grid[i], null);

        Require(SessionComposerRefusesWithoutFactory(configuration, specs, stage, opponents), "sans fabrique de pilote, un adversaire sans pilote doit être refusé (NotSupportedException)");
        int factoryCalls = 0;
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, Rate,
            DriverOverride: NewDriver(), Opponents: opponents, Race: LocalRaceComposer.Attach, OpponentDriverFactory: index => { Require(index == factoryCalls, "ordre des appels de la fabrique"); factoryCalls++; return NewDriver(); }));
        Require(factoryCalls == count, $"la fabrique a été appelée {factoryCalls} fois pour {count} adversaires");
        PhysicsSession session = composed.Session;
        session.Reset(composed.Spawn);
        Require(session.OpponentCount == count, $"{session.OpponentCount} adversaire(s) dans la session au lieu de {count}");

        Vector3[] start = new Vector3[count];
        Vector3[] last = new Vector3[count];
        int steps = seconds * Hz;
        for (int i = 0; i < steps; i++)
        {
            PublishedStep step = session.Advance();
            VehicleState state = step.Vehicle.State;
            Require(IsFinite(state.PositionMeters) && IsFinite(state.LinearVelocityMps), $"état du joueur non fini au pas {i + 1}");
            for (int k = 0; k < count; k++)
            {
                OpponentState opponent = step.Opponents[k];
                Require(IsFinite(opponent.PositionMeters) && IsFinite(opponent.LinearVelocityMps) && IsFinite(opponent.Orientation)
                    && IsFinite(opponent.WheelSpeedsRadPerSec) && IsFinite(opponent.SuspensionMeters), $"état de l'adversaire {k} non fini au pas {i + 1}");
                if (i == 0) start[k] = opponent.PositionMeters;
                last[k] = opponent.PositionMeters;
            }
        }
        int far = 0, moving = 0;
        for (int k = 0; k < count; k++)
        {
            float travelled = Vector3.Distance(start[k], last[k]);
            if (travelled > minimumTravelMeters) far++;
            if (travelled > everyCarMeters) moving++;
            Console.WriteLine($"    adversaire {k} : {travelled:F0} m du départ");
        }
        Require(far >= count - 2 && moving == count,
            $"{far} adversaire(s) à plus de {minimumTravelMeters} m (3 attendus) et {moving} à plus de {everyCarMeters} m ({count} attendus) après {seconds} s");
    }

    private static bool SessionComposerRefusesWithoutFactory(VehicleConfiguration configuration, VehicleSpecs specs, StageSetup stage, OpponentRequest[] opponents)
    {
        try
        {
            SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, Rate, DriverOverride: new ConstantDriver(default), Opponents: opponents, Race: LocalRaceComposer.Attach));
            return false;
        }
        catch (NotSupportedException) { return true; }
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
    private static bool IsFinite(Vector4 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && float.IsFinite(v.W);
    private static bool IsFinite(Quaternion q) => float.IsFinite(q.X) && float.IsFinite(q.Y) && float.IsFinite(q.Z) && float.IsFinite(q.W);

    // ---- feu stop -------------------------------------------------------------------------------------------------

    public static void BrakeLight(VehicleSpecs specs)
    {
        const int steps = 10;
        DriverInputs Command(float brake) => new() { RequestedGear = 2, Throttle = 0f, Brake = brake };
        bool BrakeLightAfterSteps(float brake)
        {
            (PhysicsSession session, _) = Build(specs, new ConstantDriver(default), 0f, new ConstantDriver(Command(brake)));
            PublishedStep step = default;
            for (int i = 0; i < steps; i++) step = session.Advance();
            Require(step.OpponentCount == 1, "OpponentCount attendu 1");
            return step.Opponents[0].BrakeLightOn;
        }
        Require(BrakeLightAfterSteps(.5f), "feu stop éteint à frein 0,5");
        Require(!BrakeLightAfterSteps(0f), "feu stop allumé à frein 0");
    }

    // ---- instantané de la session ----------------------------------------------------------------------------------

    public static void Snapshot(VehicleSpecs specs)
    {
        DriverInputs Command(float steering) => new() { RequestedGear = 2, Throttle = .8f, SteeringWheelAngleRad = steering * specs.SteeringRatio };
        (PhysicsSession, VehicleSimulator) New() =>
            Build(specs, new ConstantDriver(Command(.02f)), 0f, new ConstantDriver(Command(-.03f)), new ConstantDriver(Command(.05f)));

        int solo = Build(specs, new ConstantDriver(Command(.02f)), 0f).Session.StateSizeBytes;
        (PhysicsSession a, VehicleSimulator aSolver) = New();
        // Mode nouveau : la session ajoute la planification à 550 Hz des adversaires à son instantané.
        Require(a.StateSizeBytes - solo == 2 * Solver(specs, true).StateSizeBytes + (a.Scheduler?.StateSizeBytes ?? 0),
            "la taille de l'état doit compter deux solveurs adversaires de plus (et leur planification)");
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
