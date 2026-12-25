using RacingGame.Race.Server;
using RacingGame.Physics;
using System.Numerics;
using System.Security.Cryptography;
using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.Harness;

/// <summary>
/// Règle de grappe, portée d'accès des grilles, adversaires parallèles
/// identiques au bit à la série, zéro allocation, défaillance au plus petit indice.
/// </summary>
public static class ParallelismeScenarios
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Parallélisme : {message}.");
    }

    // ---- 1. règle de fusion ----------------------------------------------------------------------------------------

    private static WheelFootprint Car(float x, bool offGrid = false)
    {
        Vector2 p = new(x, 0f);
        return new WheelFootprint { FrontLeft = p, FrontRight = p, RearLeft = p, RearRight = p, OffGrid = offGrid };
    }

    public static void ClusterRule()
    {
        // R = 1, K = 1, dt = 0,0005, vitesses nulles : D = 2·R·K + 1 = 3 m.
        (string Name, WheelFootprint[] Cars, bool Shared, int[] Expected)[] cases =
        [
            ("sous le seuil", [Car(0), Car(2.9f)], true, [0, 0]),
            ("au-dessus", [Car(0), Car(3.1f)], true, [0, 1]),
            ("transitif", [Car(0), Car(2.5f), Car(5f)], true, [0, 0, 0]),
            ("ordre", [Car(0), Car(100f), Car(1f)], true, [0, 1, 0]),
            ("hors grille", [Car(0), Car(100f, offGrid: true), Car(200f)], true, [0, 0, 0]),
            ("sans piste partagée", [Car(0), Car(.5f)], false, [0, 1]),
        ];
        List<string> failures = [];
        foreach ((string name, WheelFootprint[] cars, bool shared, int[] expected) in cases)
        {
            int[] clusterOf = new int[cars.Length];
            float[] speeds = new float[cars.Length];
            int count = OpponentClusters.Build(cars, speeds, 1f, 1f, .0005f, shared, clusterOf);
            int expectedCount = expected.Max() + 1;
            if (count != expectedCount || !clusterOf.SequenceEqual(expected))
                failures.Add($"{name} : [{string.Join(", ", clusterOf)}] rend {count}, attendu [{string.Join(", ", expected)}] rend {expectedCount}");
        }
        if (failures.Count > 0) throw new InvalidOperationException("Grappes : " + string.Join(" ; ", failures));
    }

    // ---- 2. portée d'accès -----------------------------------------------------------------------------------------

    private const float GridLength = 1000f, GridHalfWidth = 6f, ReachSlack = 1e-3f;

    private static RoadAlignment LoopRoad() => new(
        [new RoadFrame(0, Vector3.Zero, Vector2.UnitX, 0, 0), new RoadFrame(GridLength, new Vector3(2f, 0f, 0f), Vector2.UnitX, 0, 0)], []);

    private static IEnumerable<(float Station, float Offset)> Probes()
    {
        float[] stations = [0f, .2f, 3.37f, 500f, 500.25f, GridLength - .3f, GridLength - 2f, GridLength + .4f];
        float[] offsets = [-GridHalfWidth, -GridHalfWidth + .05f, -2.3f, 0f, .1f, 1.9f, GridHalfWidth - .1f, GridHalfWidth];
        foreach (float s in stations)
            foreach (float o in offsets)
                yield return (s, o);
    }

    /// <summary>
    /// Distance en mètres de route entre une cellule et le point, mesurée par axe : la plus grande des deux écarts (station bouclée,
    /// latéral). <c>AccessReachMeters</c> borne chaque axe séparément (écritures en rectangle de cellules, <c>TrackRubberState.AccessReachMeters</c>),
    /// pas la diagonale : une mesure euclidienne dépasserait la portée à tort près des coins du rectangle.
    /// </summary>
    private static float CellDistance(int stationCell, int lateralCell, RoadGridLayout layout, float station, float offset)
    {
        float stationStep = layout.LengthMeters / layout.StationCells;
        float lateralStep = 2 * layout.HalfWidthMeters / Math.Max(1, layout.LateralCells - 1);
        float ds = MathF.Abs(stationCell * stationStep - ((station % layout.LengthMeters) + layout.LengthMeters) % layout.LengthMeters);
        ds = MathF.Min(ds, layout.LengthMeters - ds);
        float dl = MathF.Abs(-layout.HalfWidthMeters + lateralCell * lateralStep - offset);
        return MathF.Max(ds, dl);
    }

    private static float WorstDistance(float[] before, ReadOnlySpan<float> after, RoadGridLayout layout, float station, float offset)
    {
        float worst = 0f;
        for (int i = 0; i < before.Length; i++)
        {
            if (BitConverter.SingleToInt32Bits(before[i]) == BitConverter.SingleToInt32Bits(after[i])) continue;
            worst = MathF.Max(worst, CellDistance(i / layout.LateralCells, i % layout.LateralCells, layout, station, offset));
        }
        return worst;
    }

    public static void AccessReach()
    {
        List<string> failures = [];
        RoadAlignment road = LoopRoad();
        RubberGrid initial = new(GridLength, GridHalfWidth);
        for (int i = 0; i < initial.Rubber.Length; i++) { initial.Rubber[i] = .3f; initial.Marbles[i] = .3f; initial.Debris[i] = .3f; }
        TrackRubberState rubber = new(road, initial, new RubberSettings());
        TrackWaterState water = new(road, TrackDrainageMap.Uniform(TrackDrainageMap.CreateLayout(GridLength, GridHalfWidth), .02f),
            new TrackWaterSettings(), WeatherTimeline.Dry);
        water.Reset(InitialTrackWater.Soaked);
        RoadGridLayout layout = rubber.Grid.Layout;
        float rubberReach = rubber.AccessReachMeters, waterReach = water.AccessReachMeters;
        Require(rubberReach > 0f && waterReach > 0f, $"AccessReachMeters doit être positive (gomme {rubberReach}, eau {waterReach})");
        float[] widths = [.2f, .3f, .35f];
        float[] rubberBefore = new float[initial.Rubber.Length], marblesBefore = new float[rubberBefore.Length], debrisBefore = new float[rubberBefore.Length];
        foreach ((float station, float offset) in Probes())
        {
            foreach (float sign in new[] { 1f, -1f })
                foreach (float width in widths)
                {
                    initial = rubber.Grid;
                    initial.Rubber.CopyTo(rubberBefore); initial.Marbles.CopyTo(marblesBefore); initial.Debris.CopyTo(debrisBefore);
                    rubber.DepositFromWheel(station, offset, sign, 40_000f, 4000f, .5f, .001f, width, wet: sign > 0);
                    rubber.DepositDebris(station, offset, 1f);
                    rubber.ThrowDebris(station, offset, 50_000f);
                    float worst = MathF.Max(WorstDistance(rubberBefore, rubber.Grid.Rubber, layout, station, offset),
                        MathF.Max(WorstDistance(marblesBefore, rubber.Grid.Marbles, layout, station, offset),
                            WorstDistance(debrisBefore, rubber.Grid.Debris, layout, station, offset)));
                    if (worst > rubberReach + ReachSlack)
                        failures.Add($"gomme station {station} décalage {offset} largeur {width} : cellule modifiée à {worst:F3} m > {rubberReach:F3} m");
                }
            foreach (float width in widths)
            {
                float[] waterBefore = water.Depths.ToArray();
                water.ApplyWheelPass(station, offset, width, 25f, .001f);
                float worst = WorstDistance(waterBefore, water.Depths, water.Layout, station, offset);
                if (worst > waterReach + ReachSlack)
                    failures.Add($"eau station {station} décalage {offset} largeur {width} : cellule modifiée à {worst:F3} m > {waterReach:F3} m");
            }
        }
        if (failures.Count > 0) throw new InvalidOperationException("Portée d'accès : " + string.Join(" ; ", failures.Take(8)) + (failures.Count > 8 ? $" (+{failures.Count - 8})" : ""));
    }

    // ---- 3. identiques au bit à la série ---------------------------------------------------------------------------

    public const int OpponentTotal = 31, GridOpponents = 21;

    public static VehicleSpawn OnRoad(StageSetup stage, VehicleSpawn player, float station, float offset)
    {
        RoadAlignment road = stage.Course.Road;
        RoadProjection projection = road.Project(new Vector2(player.PositionMeters.X, player.PositionMeters.Y));
        RoadFrame reference = road.At(projection.Station);
        float referenceYaw = MathF.Atan2(reference.Forward.Y, reference.Forward.X);
        RoadFrame frame = road.At(Math.Clamp(station, 0f, road.Length));
        Vector3 point = frame.AtOffset(offset);
        point.Z += player.PositionMeters.Z - reference.Center.Z;
        float yaw = MathF.Atan2(frame.Forward.Y, frame.Forward.X);
        Quaternion orientation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, yaw - referenceYaw) * player.Orientation);
        return new VehicleSpawn(point, orientation, player.InitialGear);
    }

    private static ComposedSession Compose(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup dry, int hz, int workers, bool offRoad,
        Func<StageSetup, Func<int, IDriverCommandSource>>? drivers = null)
    {
        StageSetup stage = dry.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), InitialTrackWater.FromWeather, null);
        DriverCapability capability = AiDriverScenarios.CapabilityOf(vehicleId, in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        IDriverCommandSource NewDriver() => new AiDriver(in specs, line, capability, .8f);
        VehicleSpawn player = stage.GetSpawn(in specs, out _);
        float length = stage.Course.Road.Length;
        List<VehicleSpawn> spawns = [.. GridSpawns.Behind(stage, player, GridOpponents)];
        // Dix de plus, tous les 150 m : de part et d'autre de la station 0. Avec offRoad, une voiture à 30 m hors de la route : elle
        // reste hors grille, donc la série est forcée à chaque pas (un tel pas ne peut jamais être parallèle).
        spawns.Add(OnRoad(stage, player, 5f, 0f));
        spawns.Add(OnRoad(stage, player, length - 5f, 0f));
        for (int k = 1; k <= 7; k++) spawns.Add(OnRoad(stage, player, 150f * k, k % 2 == 0 ? 2f : -2f));
        if (offRoad) spawns.Add(OnRoad(stage, player, 1350f, 30f));
        int expected = offRoad ? OpponentTotal : OpponentTotal - 1;
        Require(spawns.Count == expected, $"{spawns.Count} poses au lieu de {expected}");
        OpponentRequest[] opponents = spawns.Select(s => new OpponentRequest(configuration, specs, s, null)).ToArray();
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(hz),
            DriverOverride: NewDriver(), RubberLevel: 1f, Opponents: opponents, Race: LocalRaceComposer.Attach, OpponentDriverFactory: drivers?.Invoke(stage) ?? (_ => NewDriver())));
        composed.Session.ConfigureOpponentWorkers(workers);
        composed.Session.Reset(composed.Spawn);
        return composed;
    }

    private sealed record RunResult(List<string> Publications, WaterBudget Budget, string RubberHash, long Parallel, long Serial);

    private static RunResult RunSession(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup stage, int workers, bool offRoad,
        int hz = 2000, int seconds = 3, Func<StageSetup, Func<int, IDriverCommandSource>>? drivers = null)
    {
        ComposedSession composed = Compose(configuration, vehicleId, specs, stage, hz, workers, offRoad, drivers);
        PhysicsSession session = composed.Session;
        List<string> publications = [];
        long tick = 0;
        while (tick < (long)seconds * hz)
        {
            PublishedStep step = session.AdvanceBatch(out _);
            tick = step.Tick;
            publications.Add(PasLegerScenarios.Hash(in step) + Convert.ToHexString(SHA256.HashData(PasLegerScenarios.OpponentBytes(in step))));
        }
        Require(composed.Water is not null && composed.Rubber is not null, "la pluie et la gomme doivent être actives");
        return new RunResult(publications, composed.Water!.Budget, Convert.ToHexString(composed.Rubber!.Grid.ContentHash()),
            session.ParallelOpponentSteps, session.SerialOpponentSteps);
    }

    /// <summary>Sans voiture hors route : la série et le parallèle donnent les mêmes lots, et le parallèle prend des pas parallèles.</summary>
    public static void BitIdentical(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup stage)
    {
        RunResult serial = RunSession(configuration, vehicleId, specs, stage, 0, offRoad: false);
        RunResult parallel = RunSession(configuration, vehicleId, specs, stage, 4, offRoad: false);
        SameRun(serial, parallel, "sans voiture hors route");
        Require(parallel.Parallel > 0, "ParallelOpponentSteps doit être positif (aucun pas parallèle)");
    }

    /// <summary>Avec une voiture hors route : la série est forcée à chaque pas, même avec quatre travailleurs.</summary>
    public static void BitIdenticalOffRoad(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup stage)
    {
        RunResult forcedSerial = RunSession(configuration, vehicleId, specs, stage, 0, offRoad: true);
        RunResult forcedParallel = RunSession(configuration, vehicleId, specs, stage, 4, offRoad: true);
        SameRun(forcedSerial, forcedParallel, "avec une voiture hors route");
        Require(forcedParallel.Serial > 0, "SerialOpponentSteps doit être positif (l'adversaire hors route force la série)");
        Require(forcedParallel.Parallel == 0, $"{forcedParallel.Parallel} pas parallèles avec une voiture hors route (attendu 0)");
    }

    /// <summary>
    /// Pilotes qui ne lisent l'eau que de temps en temps (ceux de <see cref="AiRoster"/>, toutes les 5 s) : leurs pas de lecture restent en série, les autres
    /// passent en grappes, et les lots, l'eau et la gomme restent ceux de la série sur 7 s (deux lectures par voiture).
    /// </summary>
    public static void BitIdenticalWaterReaders(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup stage,
        Func<StageSetup, Func<int, IDriverCommandSource>> drivers)
    {
        RunResult serial = RunSession(configuration, vehicleId, specs, stage, 0, offRoad: false, hz: 1000, seconds: 7, drivers);
        RunResult parallel = RunSession(configuration, vehicleId, specs, stage, 4, offRoad: false, hz: 1000, seconds: 7, drivers);
        SameRun(serial, parallel, "pilotes qui lisent l'eau de temps en temps");
        Require(parallel.Parallel > parallel.Serial, $"les pas sans lecture doivent être parallèles ({parallel.Parallel} parallèles, {parallel.Serial} en série)");
        Require(parallel.Serial > 1, "les pas de lecture de l'eau doivent rester en série");
    }

    private static void SameRun(RunResult serial, RunResult parallel, string label)
    {
        Require(serial.Publications.Count == parallel.Publications.Count, $"{label} : {serial.Publications.Count} lots en série, {parallel.Publications.Count} en parallèle");
        for (int i = 0; i < serial.Publications.Count; i++)
            Require(serial.Publications[i] == parallel.Publications[i], $"{label} : publication différente au lot {i}");
        Require(serial.Budget == parallel.Budget, $"{label} : water.Budget différent ({serial.Budget} contre {parallel.Budget})");
        Require(serial.RubberHash == parallel.RubberHash, $"{label} : grilles de gomme différentes en fin de parcours");
    }

    // ---- 4. zéro octet par lot -------------------------------------------------------------------------------------

    public static void NoAllocation(VehicleSpecs specs)
    {
        const int warmUp = 400, measured = 1000;
        var maneuver = AdversairesScenarios.Find("acceleration-en-virage-antipatinage");
        IDriverCommandSource[] opponents = new IDriverCommandSource[OpponentTotal];
        for (int i = 0; i < OpponentTotal; i++) opponents[i] = new AdversairesScenarios.ManeuverDriver(maneuver, specs.SteeringRatio);
        (PhysicsSession session, _) = AdversairesScenarios.Build(specs, new SimulationRate(1000),
            new AdversairesScenarios.ManeuverDriver(maneuver, specs.SteeringRatio), 0f, opponents, workers: 4);
        for (int i = 0; i < warmUp; i++) session.AdvanceBatch(out _);
        RequireNoAllocation(session, measured, "31 adversaires, 4 travailleurs");
        session.Dispose();
    }

    /// <summary>
    /// 0 octet sur <paramref name="batches"/> lots, compté sur les seuls fils du code testé : l'appelant (fil de simulation) et les travailleurs
    /// adverses. Le total du processus (JIT en arrière-plan, finaliseur, exécuteur de tests, restes d'autres tests) n'est qu'affiché. Échoue aussi
    /// si aucun travailleur n'a pris de grappe : leur zéro ne prouverait rien.
    /// </summary>
    internal static void RequireNoAllocation(PhysicsSession session, int batches, string label)
    {
        long clusters = session.OpponentWorkerClusters, workers = session.OpponentWorkerAllocatedBytes;
        long process = GC.GetTotalAllocatedBytes(precise: true);
        long own = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < batches; i++) session.AdvanceBatch(out _);
        own = GC.GetAllocatedBytesForCurrentThread() - own;
        workers = session.OpponentWorkerAllocatedBytes - workers;
        clusters = session.OpponentWorkerClusters - clusters;
        process = GC.GetTotalAllocatedBytes(precise: true) - process;
        Console.WriteLine($"    {label} : {own} octet(s) sur le fil de simulation, {workers} sur les travailleurs ({clusters} grappes), {process} sur le processus");
        Require(clusters > 0, $"aucune grappe prise par un travailleur sur {batches} lots ({label})");
        Require(own == 0 && workers == 0, $"{own} octet(s) alloués par le fil de simulation et {workers} par les travailleurs sur {batches} lots ({label})");
    }

    // ---- 5. défaillance au plus petit indice -----------------------------------------------------------------------

    /// <summary>Solveur d'adversaire dont le résultat n'est plus fini à partir du pas <paramref name="failFromStep"/>.</summary>
    private sealed class FaultySolver(VehicleSimulator inner, int failFromStep) : IVehicleSimulation, IVehicleStepSource
    {
        private int _steps;
        public VehicleFrame Reset(in VehicleSpawn spawn) { _steps = 0; return inner.Reset(in spawn); }
        public VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command) => inner.Step(fixedDeltaSeconds, in command);
        public VehicleFrame ReadFrame() => inner.ReadFrame();
        public void ReadFootprint(out WheelFootprint footprint) => ((IVehicleStepSource)inner).ReadFootprint(out footprint);

        public VehicleStepResult Advance(float fixedDeltaSeconds, in DriverInputs command)
        {
            VehicleStepResult result = ((IVehicleStepSource)inner).Advance(fixedDeltaSeconds, in command);
            if (failFromStep > 0 && ++_steps >= failFromStep) result = result with { State = result.State with { EngineRpm = float.NaN } };
            return result;
        }
    }

    private static string FaultMessage(VehicleSpecs specs, int workers)
    {
        const int opponents = 10, failFromStep = 200;
        DriverInputs command = new() { RequestedGear = 1, Throttle = .5f };
        PhysicsSession session = new(AdversairesScenarios.Solver(specs, opponent: false), new AdversairesScenarios.ConstantDriver(command),
            rate: new SimulationRate(400));
        for (int i = 0; i < opponents; i++)
            LocalRaceComposer.AddOpponent(session, new FaultySolver(AdversairesScenarios.Solver(specs, opponent: true), i is 7 or 3 ? failFromStep : 0),
                new AdversairesScenarios.ConstantDriver(command), AdversairesScenarios.Pose(specs, 0f, 200f * (i + 1)));
        session.ConfigureOpponentWorkers(workers);
        session.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
        // Une panne au pas 200 : jusqu'à 400 lots, un lot pouvant ne couvrir qu'un pas.
        for (int batch = 0; batch < 400; batch++)
        {
            try { session.AdvanceBatch(out _); }
            catch (SimulationFaultException fault) { return fault.Message; }
        }
        throw new InvalidOperationException("Parallélisme : aucune SimulationFaultException levée (adversaires 7 et 3 non finis).");
    }

    public static void FaultLowestIndex(VehicleSpecs specs)
    {
        string serial = FaultMessage(specs, 0), parallel = FaultMessage(specs, 4);
        Require(serial.Contains("opponent 3 "), $"en série, la défaillance doit porter sur l'adversaire 3 (« {serial} »)");
        Require(serial == parallel, $"message différent : série « {serial} », parallèle « {parallel} »");
    }
}
