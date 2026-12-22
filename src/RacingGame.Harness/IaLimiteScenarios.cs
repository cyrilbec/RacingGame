using System.Numerics;
using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Server;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.Harness;

/// <summary>
/// Scénarios H1 à H6 du pilote à la limite hors de sa ligne (plan 143, prompt 05, <c>contrat-scenarios.md</c>) : une voiture seule, le modèle des adversaires,
/// les pneus du jeu (froids), le bloc <c>limit</c> du contenu. Les seuils sont dans <c>IaLimiteTests</c>.
/// </summary>
public sealed partial class IaLimiteScenarios
{
    /// <summary>Couples de test : circuit et voiture.</summary>
    public static readonly (string Stage, string Vehicle)[] Couples = [("sebring", "porsche_992_gt3_cup"), ("long_beach", "indycar_2026_road")];

    /// <summary>Conditions de « rejoint » : écart à la ligne, cap et durée.</summary>
    public const float JoinedMeters = 1.5f, JoinedHeadingRad = .5f, JoinedSeconds = 2f;

    private readonly StageSetup _stage;
    private readonly VehicleSpecs _specs;
    private readonly LimitLine _block;
    private readonly DrivableCorridor _corridor;
    private readonly LimitEnvelope _envelope;
    private readonly VehicleConfiguration _configuration;
    private readonly string _content;
    private AiLineSource? _lines;
    private readonly List<string> _warnings = [];

    private IaLimiteScenarios(string contentDirectory, string stageId, string vehicleId, StageSetup stage, VehicleConfiguration configuration, VehicleSpecs specs, LimitLine block, DrivableCorridor corridor, LimitEnvelope envelope)
    {
        (_content, StageId, VehicleId, _stage, _configuration, _specs, _block, _corridor, _envelope) = (contentDirectory, stageId, vehicleId, stage, configuration, specs, block, corridor, envelope);
        ReferenceLapSeconds = block.ValidationLapSeconds.Min();
    }

    public string StageId { get; }
    public string VehicleId { get; }
    public VehicleSpecs Specs => _specs;
    public StageSetup Stage => _stage;
    public DrivableCorridor Corridor => _corridor;
    public LimitLine Block => _block;
    /// <summary>T_ref : le plus petit tour de validation du bloc, en secondes.</summary>
    public double ReferenceLapSeconds { get; }

    /// <summary>Charge le bloc livré ; échoue avec la commande à lancer s'il n'est pas utilisable.</summary>
    public static IaLimiteScenarios Load(string contentDirectory, string stageId, string vehicleId)
    {
        string stages = Path.Combine(contentDirectory, "stages"), vehicleJson = Path.Combine(contentDirectory, "vehicles", vehicleId, "vehicle.json");
        string command = $"--ai-limit --import docs/mesures/ia-pilote-limite --stage {stageId} --vehicle {vehicleId}";
        LearnedLine line = LearnedLineFile.Load(LearnedLineFile.PathFor(stages, stageId, vehicleId));
        LimitLine block = line.Limit ?? throw new InvalidOperationException($"pas de bloc limit : {command}");
        StageSetup stage = HarnessLoader.LoadStage(stages, stageId);
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(vehicleJson).Physics;
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        string cache = Path.Combine(Path.GetTempPath(), "rg-ia-limite-" + Environment.ProcessId.ToString());
        LimitEnvelopeSource source = new(rel => Path.Combine(contentDirectory, rel.Replace('/', Path.DirectorySeparatorChar)), cache);
        LimitEnvelopeRecord record = source.Resolve(vehicleId, in specs, configuration, out _) ?? throw new InvalidOperationException("enveloppe introuvable");
        DrivableCorridor corridor = new(stage, block.DriveCorridor.ToOptions(in specs));
        LimitStatus status = LimitLine.Check(block, corridor, in specs, LimitFingerprint.Physics(vehicleJson), AiLineGenerator.ModelSignatureOf(vehicleId, configuration), LimitFingerprint.Envelope(record.Data));
        if (status != LimitStatus.Usable) throw new InvalidOperationException($"bloc limit {status} : {command}");
        return new IaLimiteScenarios(contentDirectory, stageId, vehicleId, stage, configuration, specs, block, corridor, new LimitEnvelope(record.Data));
    }

    /// <summary>Un pilote du bloc livré, au jeu de gains et aux pneus du jeu.</summary>
    public (LimitControl Control, AiDriver Driver) CreateDriver()
    {
        LimitControl control = _block.ToTuning().CreateControl(in _specs, _corridor, _envelope, _block.Use, _block.ToGains());
        control.StartTires(null, ColdTirePlateau.Of(VehicleId));
        AiDriver driver = new(in _specs, new RacingLine(_corridor, control.Path.NodeOffsets), new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 90f))
        { Limit = control, MaxWheelRateRadPerSec = 16f };
        return (control, driver);
    }

    /// <summary>Distance parcourue depuis l'arrêt, à 20 °C sans couvertures, au bout de laquelle les quatre pneus sont dans leur fenêtre (<c>OptimalMinC</c> de leur essieu) ;
    /// la voiture roule sur la ligne centrée du circuit avec les parts données. -1 si elle n'y arrive pas dans <paramref name="maxSeconds"/>.</summary>
    public static double WarmUpDistance(string contentDirectory, string stageId, string vehicleId, LimitUse use, float maxSeconds, bool coldGrip)
    {
        string stages = Path.Combine(contentDirectory, "stages"), vehicleJson = Path.Combine(contentDirectory, "vehicles", vehicleId, "vehicle.json");
        StageSetup stage = HarnessLoader.LoadStage(stages, stageId);
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(vehicleJson).Physics;
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        string cache = Path.Combine(Path.GetTempPath(), "rg-ia-limite-" + Environment.ProcessId.ToString());
        LimitEnvelopeSource source = new(rel => Path.Combine(contentDirectory, rel.Replace('/', Path.DirectorySeparatorChar)), cache);
        LimitEnvelopeRecord record = source.Resolve(vehicleId, in specs, configuration, out _) ?? throw new InvalidOperationException("enveloppe introuvable");
        DrivableCorridor corridor = new(stage, new CorridorOptions { EdgeMarginMeters = 1.5f });
        LimitControl control = LimitTuning.Of(RacingLine.Constant(corridor, 0f).Offsets).CreateControl(in specs, corridor, new LimitEnvelope(record.Data), use);
        if (coldGrip) control.StartTires(null);
        AiDriver driver = new(in specs, new RacingLine(corridor, control.Path.NodeOffsets), new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 90f)) { Limit = control, MaxWheelRateRadPerSec = 16f };
        TireModelSettings front = specs.GetTireModel(true), rear = specs.GetTireModel(false);
        double last = -1, meters = 0, warm = -1;
        LapSimulation.Drive(stage, in specs, driver, new LapRunOptions
        {
            OpponentModel = true, MaxSimulatedSeconds = maxSeconds, StepObserver = step =>
            {
                double now = step.SimulationTimeSeconds;
                meters += step.Vehicle.State.LinearVelocityMps.Length() * (last < 0 ? 0 : now - last);
                last = now;
                if (warm < 0 && step.Vehicle.Presentation.TireTemperatureC is Vector4 t
                    && t.X >= front.OptimalMinC && t.Y >= front.OptimalMinC && t.Z >= rear.OptimalMinC && t.W >= rear.OptimalMinC) warm = meters;
            },
        }, _ => warm >= 0);
        return warm;
    }

    /// <summary>Variation de température par tour sous laquelle les pneus sont stabilisés, en °C, et nombre de tours avant de le constater.</summary>
    public const float StableDegrees = 1f;
    public const int MinStableLaps = 4;

    /// <summary>Un tour de la mesure des pneus : températures des quatre roues à la ligne, adhérence thermique de chaque essieu (la même loi que le solveur) et temps du tour.</summary>
    public sealed record TireLap(int Lap, double Seconds, Vector4 TemperatureC, float FrontGrip, float RearGrip, float Share, bool Stable = false)
    {
        /// <summary>Plus petite adhérence thermique des deux essieux.</summary>
        public float Grip => MathF.Min(FrontGrip, RearGrip);
    }

    /// <summary>Adhérence que la température laisse à un pneu qui n'a pas atteint sa fenêtre (loi du solveur : plancher à froid à 20 °C, un à la fenêtre) ; un à la fenêtre et au-delà,
    /// la perte à chaud étant déjà dans les temps mesurés de la ligne.</summary>
    public static float ThermalGrip(float temperatureC, TireModelSettings tire) =>
        temperatureC < tire.OptimalMinC ? float.Lerp(tire.ColdGripFloor, 1f, Math.Clamp((temperatureC - 20f) / MathF.Max(1f, tire.OptimalMinC - 20f), 0f, 1f)) : 1f;

    /// <summary>Roule <paramref name="laps"/> tours depuis l'arrêt, à 20 °C sans couvertures, sur la ligne centrée, aux parts <paramref name="use"/> ; rend les pneus à chaque ligne.
    /// <paramref name="plateau"/> : palier de l'adhérence des pneus froids que le pilote lit (1 : la loi d'avant le palier).</summary>
    public static IReadOnlyList<TireLap> TireSettle(string contentDirectory, string stageId, string vehicleId, LimitUse use, int laps, float plateau)
    {
        string stages = Path.Combine(contentDirectory, "stages"), vehicleJson = Path.Combine(contentDirectory, "vehicles", vehicleId, "vehicle.json");
        StageSetup stage = HarnessLoader.LoadStage(stages, stageId);
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(vehicleJson).Physics;
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        string cache = Path.Combine(Path.GetTempPath(), "rg-ia-limite-" + Environment.ProcessId.ToString());
        LimitEnvelopeSource source = new(rel => Path.Combine(contentDirectory, rel.Replace('/', Path.DirectorySeparatorChar)), cache);
        LimitEnvelopeRecord record = source.Resolve(vehicleId, in specs, configuration, out _) ?? throw new InvalidOperationException("enveloppe introuvable");
        DrivableCorridor corridor = new(stage, new CorridorOptions { EdgeMarginMeters = 1.5f });
        LimitControl control = LimitTuning.Of(RacingLine.Constant(corridor, 0f).Offsets).CreateControl(in specs, corridor, new LimitEnvelope(record.Data), use);
        control.StartTires(null, plateau);
        AiDriver driver = new(in specs, new RacingLine(corridor, control.Path.NodeOffsets), new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 90f)) { Limit = control, MaxWheelRateRadPerSec = 16f };
        return Settle(stage, in specs, driver, control, laps);
    }

    /// <summary>Comme <see cref="TireSettle(string, string, string, LimitUse, int, float)"/> avec le pilote du bloc livré (sa ligne, ses gains, son rythme).</summary>
    public IReadOnlyList<TireLap> TireSettle(int laps, float plateau)
    {
        (LimitControl control, AiDriver driver) = CreateDriver();
        control.StartTires(null, plateau);
        return Settle(_stage, in _specs, driver, control, laps);
    }

    private static IReadOnlyList<TireLap> Settle(StageSetup stage, in VehicleSpecs specs, AiDriver driver, LimitControl control, int laps)
    {
        TireModelSettings front = specs.GetTireModel(true), rear = specs.GetTireModel(false);
        List<TireLap> result = [];
        int seen = 0;
        double lapStart = 0;
        Vector4? previous = null;
        LapSimulation.Drive(stage, in specs, driver, new LapRunOptions
        {
            OpponentModel = true, MaxSimulatedSeconds = 3600f, StepObserver = step =>
            {
                if (driver.LoopsCompleted == seen || step.Vehicle.Presentation.TireTemperatureC is not Vector4 t) return;
                seen = driver.LoopsCompleted;
                bool moving = previous is Vector4 p && Math.Max(Math.Max(MathF.Abs(t.X - p.X), MathF.Abs(t.Y - p.Y)), Math.Max(MathF.Abs(t.Z - p.Z), MathF.Abs(t.W - p.W))) >= StableDegrees;
                result.Add(new TireLap(seen, step.SimulationTimeSeconds - lapStart, t, MathF.Min(ThermalGrip(t.X, front), ThermalGrip(t.Y, front)), MathF.Min(ThermalGrip(t.Z, rear), ThermalGrip(t.W, rear)), control.TireGrip, previous is not null && !moving));
                previous = t;
                lapStart = step.SimulationTimeSeconds;
            },
        }, _ => driver.LoopsCompleted >= laps || (result.Count >= MinStableLaps && result[^1].Stable));
        return result;
    }

    // ---- Poses ----

    private VehicleSpawn Player => _stage.GetSpawn(in _specs, out _);

    /// <summary>Pose au point <paramref name="xy"/>, nez dans la direction <paramref name="yaw"/>, à la hauteur de la voiture de départ au-dessus de la route.</summary>
    public VehicleSpawn Pose(Vector2 xy, float yaw)
    {
        VehicleSpawn player = Player;
        RoadAlignment road = _stage.Course.Road;
        RoadFrame reference = road.At(road.Project(new Vector2(player.PositionMeters.X, player.PositionMeters.Y)).Station);
        float height = player.PositionMeters.Z - reference.Center.Z, referenceYaw = MathF.Atan2(reference.Forward.Y, reference.Forward.X);
        RoadFrame frame = road.At(road.Project(xy).Station);
        Vector3 point = frame.AtOffset(Vector2.Dot(xy - frame.XY, frame.Left));
        point.Z += height;
        Quaternion orientation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, yaw - referenceYaw) * player.Orientation);
        return new VehicleSpawn(point, orientation, player.InitialGear);
    }

    private (Vector2 Point, Vector2 Tangent, Vector2 Left) OnLine(int node)
    {
        IReadOnlyList<Vector2> points = new RacingLine(_corridor, _block.OffsetsMeters).Points;
        Vector2 chord = points[_corridor.Index(node + 1)] - points[_corridor.Index(node - 1)];
        Vector2 tangent = Vector2.Normalize(chord);
        return (points[node], tangent, new Vector2(-tangent.Y, tangent.X));
    }

    // ---- Essais ----

    /// <summary>Résultat d'un essai : ce qui s'est passé et ce que les seuils lisent.</summary>
    public sealed record Trial(string Name, bool Lost, int Contacts, bool Joined, double JoinSeconds, double JoinMeters, bool LapClosed, int Recoveries, double Seconds, int TurnReversals = 0)
    {
        public override string ToString() =>
            $"{Name} : perdu={Lost} murs={Contacts} rejoint={Joined} ({JoinMeters:F0} m, {JoinSeconds:F1} s) tour={LapClosed} reculs={Recoveries} marches arrière du demi-tour={TurnReversals} ({Seconds:F0} s)";
    }

    /// <summary>Un essai depuis une pose. <paramref name="wholeLap"/> : un tour de progression ; sinon jusqu'à la ligne rejointe.</summary>
    public Trial Run(string name, VehicleSpawn spawn, bool wholeLap, float maxSeconds)
    {
        (LimitControl control, AiDriver driver) = CreateDriver();
        LimitLapWatch watch = new(_specs, _stage, control, driver, 8);
        bool joined = false, lost = false, closed = false;
        double stableSince = -1, stableMeters = 0, joinSeconds = 0, joinMeters = 0, last = -1, meters = 0;
        float length = _corridor.LengthMeters;
        LapRunOptions options = new()
        {
            OpponentModel = true, Spawn = spawn, MaxSimulatedSeconds = maxSeconds,
            StepObserver = step =>
            {
                watch.See(step);
                double now = step.SimulationTimeSeconds, dt = last < 0 ? 0 : now - last;
                last = now;
                meters += step.Vehicle.State.LinearVelocityMps.Length() * dt;
                bool near = MathF.Abs(driver.OffLineMeters) < JoinedMeters && MathF.Abs(driver.HeadingErrorRad) < JoinedHeadingRad;
                if (!near) stableSince = -1;
                else if (stableSince < 0) (stableSince, stableMeters) = (now, meters);
                if (!joined && stableSince >= 0 && now - stableSince >= JoinedSeconds) (joined, joinSeconds, joinMeters) = (true, stableSince, stableMeters);
                if (joined && (MathF.Abs(driver.OffLineMeters) > 4f || MathF.Abs(driver.HeadingErrorRad) > 1.3f)) lost = true;
                if (wholeLap && driver.ProgressMeters >= length) closed = true;
            },
        };
        float seconds = LapSimulation.Drive(_stage, in _specs, driver, options, _ => lost || closed || (!wholeLap && joined));
        return new Trial(name, lost, watch.Contacts, joined, joinSeconds, joinMeters, closed, driver.RecoveryCount, seconds, control.TurnReversals);
    }

    /// <summary>H1 : les quatre premières poses de la grille, une voiture à la fois, un tour.</summary>
    public IReadOnlyList<Trial> DepartGrille()
    {
        VehicleSpawn[] grid = GridSpawns.Behind(_stage, Player, 4);
        Trial[] trials = new Trial[grid.Length];
        Parallel.For(0, grid.Length, i => trials[i] = Run($"grille {i}", grid[i], true, 400f));
        return trials;
    }

    /// <summary>H2 : arrêt à huit stations réparties, décalé de ±4 m (borné au couloir), un tour.</summary>
    public IReadOnlyList<Trial> DepartDecale()
    {
        List<(string Name, VehicleSpawn Spawn)> cases = DecaleCases();
        Trial[] trials = new Trial[cases.Count];
        Parallel.For(0, trials.Length, i => trials[i] = Run(cases[i].Name, cases[i].Spawn, true, 400f));
        return trials;
    }

    private List<(string Name, VehicleSpawn Spawn)> DecaleCases()
    {
        int count = _corridor.Count;
        List<(string Name, VehicleSpawn Spawn)> cases = [];
        for (int k = 0; k < 8; k++)
        {
            int node = k * count / 8;
            (Vector2 point, Vector2 tangent, Vector2 left) = OnLine(node);
            float along = MathF.Atan2(tangent.Y, tangent.X);
            Vector2 centre = _corridor.Centre(node);
            Vector2 chord = Vector2.Normalize(_corridor.Centre(node + 1) - _corridor.Centre(node - 1)), right = new(chord.Y, -chord.X);
            foreach (float shift in new[] { 4f, -4f })
            {
                float offset = Vector2.Dot(point - centre, right) - shift;
                offset = Math.Clamp(offset, _corridor.LowerOffset(node), _corridor.UpperOffset(node));
                cases.Add(($"décalé {node} {shift:+0;-0}", Pose(centre + right * offset, along)));
            }
        }
        return cases;
    }

    /// <summary>H3 : arrêt à quatre stations, cap à 90° puis 180° de la ligne.</summary>
    public IReadOnlyList<Trial> ContreSens()
    {
        int count = _corridor.Count;
        List<(string, VehicleSpawn)> cases = [];
        for (int k = 0; k < 4; k++)
        {
            int node = k * count / 4 + count / 8;
            (Vector2 point, Vector2 tangent, _) = OnLine(node);
            float along = MathF.Atan2(tangent.Y, tangent.X);
            foreach (float turn in new[] { MathF.PI / 2f, MathF.PI })
                cases.Add(($"contre-sens {node} {turn * 180f / MathF.PI:F0}°", Pose(point, along + turn)));
        }
        Trial[] trials = new Trial[cases.Count];
        Parallel.For(0, trials.Length, i => trials[i] = Run(cases[i].Item1, cases[i].Item2, false, 60f));
        return trials;
    }

    /// <summary>H4 : quatre stations bordées d'un mur, nez à 1 m du mur, cap à 60° de la ligne vers le mur.</summary>
    public IReadOnlyList<Trial> NezAuMur()
    {
        int count = _corridor.Count;
        float front = _specs.ChassisCollisionSpheres!.Max(s => s.CenterMeters.X + s.RadiusMeters);
        List<(int Node, float Side, float Wall)> candidates = [];
        for (int node = 0; node < count; node += 4)
        {
            (Vector2 point, _, Vector2 left) = OnLine(node);
            foreach (float side in new[] { 1f, -1f })
                if (WallDistance(point, left * side, node) is float wall) candidates.Add((node, side, wall));
        }
        if (candidates.Count < 4) throw new InvalidOperationException($"moins de 4 stations bordées d'un mur ({candidates.Count})");
        List<(string, VehicleSpawn)> cases = [];
        for (int k = 0; k < 4; k++)
        {
            (int node, float side, float wall) = candidates[(2 * k + 1) * candidates.Count / 8];
            (Vector2 point, Vector2 tangent, Vector2 left) = OnLine(node);
            float angle = MathF.PI / 3f, along = MathF.Atan2(tangent.Y, tangent.X);
            // Le nez, tourné de 60° vers le mur, se trouve à 1 m du mur : l'avant de la voiture est à front × sin 60° de son centre, vers le mur.
            float centre = wall - 1f - front * MathF.Sin(angle);
            cases.Add(($"mur {node} {(side > 0 ? "gauche" : "droite")}", Pose(point + left * side * centre, along + side * angle)));
        }
        Trial[] trials = new Trial[cases.Count];
        Parallel.For(0, trials.Length, i => trials[i] = Run(cases[i].Item1, cases[i].Item2, false, 60f));
        return trials;
    }

    /// <summary>Mesures de H6.</summary>
    public sealed record SetpointRun(bool Finished, bool Lost, double MaxPathErrorMeters, double MaxSpeedAfterBrakingMps, double CapStartSpeedMps, double Seconds)
    {
        public override string ToString() =>
            $"consignes : fini={Finished} perdu={Lost} écart au chemin décalé {MaxPathErrorMeters:F2} m, vitesse sous plafond {MaxSpeedAfterBrakingMps:F1} m/s (départ à {CapStartSpeedMps:F1}), {Seconds:F0} s";
    }

    /// <summary>H6 : tour lancé ; décalage de +1,5 m tenu 10 s, puis de −1,5 m tenu 10 s (rampe de 2,5 m/s), puis plafond de 30 m/s pendant 10 s. Le couloir ne laisse pas la place
    /// du décalage des deux côtés de suite : chaque palier part là où il y a la place pour lui (<see cref="ConsignesStart"/>), la voiture roulant sans consigne entre les paliers.</summary>
    public SetpointRun Consignes()
    {
        const float Ramp = 2.5f, Offset = 1.5f, Hold = 10f, Cap = 30f, Braking = 10f, CapFromMps = 68f;
        (LimitControl control, AiDriver driver) = CreateDriver();
        int[] startNode = [ConsignesStart(control, 1), ConsignesStart(control, -1)];
        double t0 = -1, last = -1, maxError = 0, maxSpeed = 0, capSpeed = -1;
        float shift = 0f;
        int phase = 0;
        bool lost = false, finished = false;
        LapRunOptions options = new()
        {
            OpponentModel = true, MaxSimulatedSeconds = 900f,
            StepObserver = step =>
            {
                double now = step.SimulationTimeSeconds, dt = last < 0 ? 0 : now - last;
                last = now;
                int node = driver.NodeIndex;
                if (t0 < 0 && phase < 2 && (phase > 0 || driver.LoopsCompleted >= 2) && node >= startNode[phase] && node < startNode[phase] + 20) t0 = now;
                float speed = step.Vehicle.State.LinearVelocityMps.Length(), want = 0f, cap = float.PositiveInfinity;
                if (t0 >= 0)
                {
                    double t = now - t0;
                    if (phase < 2)
                    {
                        if (t < Hold) { want = phase == 0 ? Offset : -Offset; maxError = Math.Max(maxError, Math.Abs(control.LeftOfLineMeters - shift)); }
                        // Le palier fini, la consigne revient à zéro ; le plafond ne part qu'une fois la voiture revenue sur sa ligne, lancée en ligne droite.
                        if (t >= Hold + 3 && (phase == 0 || speed >= CapFromMps)) { phase++; t0 = phase == 2 ? now : -1; }
                    }
                    if (phase == 2)
                    {
                        t = now - t0;
                        cap = Cap;
                        if (capSpeed < 0) capSpeed = speed;
                        if (t >= Math.Max(0, capSpeed - Cap) / Braking) maxSpeed = Math.Max(maxSpeed, speed);
                        if (t >= Hold) finished = true;
                    }
                }
                shift += Math.Clamp(want - shift, -Ramp * (float)dt, Ramp * (float)dt);
                if (MathF.Abs(driver.OffLineMeters) > 8f || MathF.Abs(driver.HeadingErrorRad) > 1.3f) lost = true;
                control.Impose(shift, cap);
            },
        };
        float seconds = LapSimulation.Drive(_stage, in _specs, driver, options, _ => lost || finished);
        return new SetpointRun(finished, lost, maxError, maxSpeed, capSpeed, seconds);
    }

    /// <summary>Nœud de départ d'un palier de H6 (<paramref name="side"/> : 1 décalage à gauche, −1 à droite) : parmi les départs où le couloir laisse la place du décalage pendant
    /// tout le palier (aux vitesses du profil), celui où le profil est le plus rapide sur les 6 premières secondes, donc en ligne droite ; à défaut, celui qui laisse le plus de place.</summary>
    private int ConsignesStart(LimitControl control, int side)
    {
        const float Room = 1.8f, Seconds = 11.5f;
        ReadOnlySpan<float> speeds = control.SpeedProfile;
        LimitPath path = control.Path;
        int count = path.Count, best = 0;
        float bestScore = float.NegativeInfinity;
        for (int k = 0; k < count; k += 2)
        {
            float room = float.PositiveInfinity, fast = float.PositiveInfinity, t = 0f;
            for (int i = 0; t < Seconds && i < count; i++)
            {
                int station = (k + i) % count, node = _corridor.Index((int)path.NodeAt[station]);
                float line = _block.OffsetsMeters[node];
                room = MathF.Min(room, side > 0 ? line - _corridor.LowerOffset(node) : _corridor.UpperOffset(node) - line);
                if (t < 6f) fast = MathF.Min(fast, speeds[station]);
                t += path.StepMeters / MathF.Max(speeds[station], 5f);
            }
            float score = room >= Room ? 1000f + fast : room;
            if (score > bestScore) (best, bestScore) = (k, score);
        }
        return _corridor.Index((int)path.NodeAt[best]);
    }

    /// <summary>Distance de la ligne au premier mur dans la direction donnée, ou nul s'il n'y en a pas à moins de 14 m.</summary>
    private float? WallDistance(Vector2 point, Vector2 direction, int node)
    {
        float height = _stage.Course.Road.At(_stage.Course.Road.Project(point).Station).Center.Z + .6f;
        for (float d = 1f; d <= 14f; d += .25f)
        {
            Vector2 xy = point + direction * d;
            if (_stage.Terrain.TryQueryCollision(new Vector3(xy, height), .3f, out _)) return d - .3f;
        }
        return null;
    }
}
