using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.Harness;

/// <summary>
/// Course entre IA (plans 142 et 144) : le socle des scénarios C1 à C5 (<c>docs/plans/142-ia-perception/contrat-scenarios.md</c>) et R1 à R8
/// (<c>docs/plans/144-ia-course/contrat-course.md</c>, § 7). Une grille de pilotes d'<see cref="AiRoster"/> et un « joueur » piloté par un
/// <see cref="AiDriver"/> sans <c>Tactics</c> qui reste au frein jusqu'à l'extinction des feux, composés comme le jeu (<see cref="LocalRaceComposer.Attach"/>).
/// Ce fichier : moteur de course et mesures communes. <c>IaCourseScenarios.Scenarios.cs</c> : les scénarios. Les seuils sont dans <c>IaCourseTests</c>.
/// </summary>
public sealed partial class IaCourseScenarios
{
    public const string DefaultStageId = "sebring", DefaultVehicleId = "porsche_992_gt3_cup";

    /// <summary>Emplacement de style du joueur, et niveau des IA et du joueur.</summary>
    public const int PlayerSlot = 16, Level = AiRoster.DefaultLevel;

    /// <summary>Un épisode de contact est séparé du précédent de plus de ce temps simulé, en secondes.</summary>
    public const double EpisodeGapSeconds = .5;

    /// <summary>Perte de contrôle : écart à la ligne (moins le décalage voulu), en mètres.</summary>
    public const float LossOffLineMeters = 4f;

    /// <summary>Voiture immobilisée : vitesse sous <see cref="StoppedSpeedMps"/> pendant plus de <see cref="StoppedSeconds"/>, à partir de <see cref="StoppedAfterGreenSeconds"/> après le vert.</summary>
    public const float StoppedSpeedMps = 2f;
    public const double StoppedSeconds = 3, StoppedAfterGreenSeconds = 10;

    /// <summary>Le premier virage : nœud où la vitesse cible passe sous cette part du maximum ; la fenêtre dure 3 s de plus que le passage de la dernière voiture.</summary>
    public const float FirstCornerShare = .6f;
    public const double WindowMarginSeconds = 3;

    private readonly string _content;
    private readonly Dictionary<(string Stage, string Vehicle), Context> _contexts = [];
    private readonly List<string> _warnings = [];
    private AiLineSource? _lines;

    public IaCourseScenarios(string contentDirectory)
    {
        ArgumentException.ThrowIfNullOrEmpty(contentDirectory);
        _content = contentDirectory;
    }

    /// <summary>Avertissements de la résolution des lignes.</summary>
    public IReadOnlyList<string> Warnings { get { lock (_warnings) return [.. _warnings]; } }

    private sealed record Context(StageSetup Stage, VehicleConfiguration Configuration, VehicleSpecs Specs, string StageId, string VehicleId);

    private AiLineSource Lines()
    {
        lock (_warnings)
            return _lines ??= new AiLineSource(relative => { string path = Path.Combine(_content, relative.Replace('/', Path.DirectorySeparatorChar)); return File.Exists(path) ? path : null; },
                Path.Combine(Path.GetTempPath(), "rg-ia-course-" + Environment.ProcessId.ToString()), message => { lock (_warnings) _warnings.Add(message); });
    }

    private Context ContextOf(string stageId, string vehicleId)
    {
        lock (_contexts)
        {
            if (_contexts.TryGetValue((stageId, vehicleId), out Context? known)) return known;
            string vehicles = Path.Combine(_content, "vehicles");
            VehicleConfiguration configuration = HarnessLoader.LoadConfiguration(HarnessLoader.VehicleManifest(vehicles, vehicleId));
            StageSetup stage = stageId == "oval" ? SyntheticStage.Oval() : HarnessLoader.LoadStage(Path.Combine(_content, "stages"), stageId);
            return _contexts[(stageId, vehicleId)] = new Context(stage, configuration, configuration.ToVehicleSpecs(), stageId, vehicleId);
        }
    }

    /// <summary>La grille d'<see cref="AiRoster"/> pour <paramref name="count"/> voitures du couple, avec ou sans perception ; pour <see cref="NetworkRigSetup.AiDriver"/>.</summary>
    public Func<int, IDriverCommandSource> Grid(string stageId, string vehicleId, int count, ulong seed, bool avoidance)
    {
        Context ctx = ContextOf(stageId, vehicleId);
        AiRosterCar car = new(vehicleId, ctx.Specs, ctx.Configuration);
        return new AiRoster(Lines(), Level, seed) { Avoidance = avoidance }.Factory(ctx.Stage, stageId, [.. Enumerable.Repeat(car, count)]);
    }

    /// <summary>Un pilote de la ligne du contenu, avec style (emplacement <see cref="PlayerSlot"/>), sans <c>Tactics</c> ; <paramref name="pace"/> multiplie le rythme de la ligne.</summary>
    public AiDriver HumanLikeDriver(string stageId, string vehicleId, ulong seed, float pace = 1f)
    {
        Context ctx = ContextOf(stageId, vehicleId);
        VehicleSpecs specs = ctx.Specs;
        LearnedLine line = Lines().Resolve(ctx.Stage, stageId, vehicleId, in specs, ctx.Configuration, out _);
        return new AiDriver(in specs, line.LineOn(ctx.Stage, in specs), line.Capability, line.Pace * pace, line.SpeedScale, brakeFraction: SpeedProfile.RobustBrakeFraction)
        { Style = new DriverStyle(DriverPersonality.Draw(seed, PlayerSlot), Level, seed, PlayerSlot) };
    }

    /// <summary>Tour de référence du couple (le plus court des tours de validation de la ligne), en secondes.</summary>
    public double ReferenceLapSeconds(string stageId = DefaultStageId, string vehicleId = DefaultVehicleId)
    {
        Context ctx = ContextOf(stageId, vehicleId);
        VehicleSpecs specs = ctx.Specs;
        LearnedLine line = Lines().Resolve(ctx.Stage, stageId, vehicleId, in specs, ctx.Configuration, out _);
        return line.ValidationLapSeconds.Length > 0 ? line.ValidationLapSeconds.Min() : line.RegularLapSeconds;
    }

    /// <summary>Longueur d'un tour, en mètres.</summary>
    public float LapMeters(string stageId = DefaultStageId, string vehicleId = DefaultVehicleId) => LapOf(ContextOf(stageId, vehicleId).Stage);

    private static float LapOf(StageSetup stage)
    {
        stage.Course.TryGetLapLength(out double length);
        return (float)length;
    }

    /// <summary><c>T_seul</c> : médiane des meilleurs tours de 4 relais seuls (emplacements 0 à 3, niveau 80, 1 tour d'échauffement, 2 tours lancés), en secondes. Les pilotes sont ceux de la
    /// grille (<see cref="AiRoster"/>, sans perception) et les pneus partent comme en course : c'est le tour des mêmes voitures sans trafic, pas celui du pilote historique que mène le joueur.</summary>
    public double SoloLapSeconds(ulong seed = 1, string stageId = DefaultStageId, string vehicleId = DefaultVehicleId)
    {
        const int Slots = 4;
        Context ctx = ContextOf(stageId, vehicleId);
        Func<int, IDriverCommandSource> roster = Grid(stageId, vehicleId, Slots, seed, avoidance: false);
        AiDriver[] drivers = [.. Enumerable.Range(0, Slots).Select(slot => (AiDriver)roster(slot))];
        LapRunOptions options = new() { OpponentModel = true, TireStart = new TireStartConditions(ctx.Stage.Weather.Evaluate(0).AirTemperatureC, ctx.Stage.TireBlanketC, ctx.Stage.TireBlanketC) };
        double[] best = new double[Slots];
        Parallel.For(0, Slots, slot =>
        {
            StintRun stint = LapSimulation.RunStint(ctx.Stage, ctx.Specs, drivers[slot], 1, 2, options);
            best[slot] = stint.LapSeconds.Count > 0 ? stint.LapSeconds.Min() : double.NaN;
        });
        return Median([.. best.Where(double.IsFinite)]);
    }

    // ---- moteur ----------------------------------------------------------------------------------------------------------------------------

    /// <summary>Une course de la grille.</summary>
    /// <param name="Laps">Tours du directeur de course.</param>
    /// <param name="Avoidance">Perception et évitement des IA (<see cref="AiRoster.Avoidance"/>).</param>
    /// <param name="PlayerPace">Part du rythme de la ligne que tient le « joueur ».</param>
    /// <param name="FirstCornerWindow">S'arrête 3 s après que la dernière voiture a passé le premier virage (la fenêtre <c>W</c> du contrat).</param>
    /// <param name="MaxSeconds">Garde : temps simulé au plus après le vert ; 0 : 260 s par tour.</param>
    /// <param name="Grid">Poses des IA (défaut : <see cref="GridSpawns.Behind"/>).</param>
    /// <param name="WrapAi">Remplace le pilote d'une IA par un pilote qui l'enveloppe (incident provoqué) ; reçoit l'indice et le pilote d'<see cref="AiRoster"/>.</param>
    /// <param name="Excluded">Indices d'IA dont l'arrivée n'est pas attendue (voiture arrêtée exprès).</param>
    /// <param name="Observe">Appelé à 20 Hz de temps simulé.</param>
    public sealed record CourseSpec(int AiCount, int Laps, ulong Seed = 1, bool Avoidance = true, int Hz = 1000, string StageId = DefaultStageId,
        string VehicleId = DefaultVehicleId, float PlayerPace = 1f, bool FirstCornerWindow = false, double MaxSeconds = 0,
        Func<StageSetup, VehicleSpawn, int, VehicleSpawn[]>? Grid = null, Func<int, AiDriver, IDriverCommandSource>? WrapAi = null,
        IReadOnlyCollection<int>? Excluded = null, Action<CourseSample>? Observe = null);

    /// <summary>Un relevé à 20 Hz ; les tableaux sont réutilisés d'un appel à l'autre. Indice 0 : le joueur, puis les IA.</summary>
    public sealed class CourseSample(int count)
    {
        public double Seconds, SecondsSinceGreen;
        public bool Green;
        public long Contacts;
        public float LapMeters;
        public readonly double[] Progress = new double[count];
        public readonly float[] Speed = new float[count], OffLine = new float[count], Shift = new float[count];
        public readonly RacecraftMode[] Mode = new RacecraftMode[count];
        public readonly bool[] Recovering = new bool[count];
        public int Count => Progress.Length;
    }

    /// <summary>Ce que la course a donné.</summary>
    /// <param name="Episodes">Dates des épisodes de contact, en secondes de temps simulé depuis le début ; <paramref name="GreenSeconds"/> : date du vert.</param>
    /// <param name="LapSeconds">Par voiture (0 : joueur), le temps de chaque tour.</param>
    /// <param name="CornerSeconds">Par voiture, secondes après le vert au premier virage (NaN : non passé).</param>
    /// <param name="WindowSeconds">Fenêtre <c>W</c> mesurée (NaN : non mesurée).</param>
    /// <param name="RealMicroseconds">Durée réelle de la course.</param>
    public sealed record CourseResult(CourseSpec Spec, double GreenSeconds, double EndSeconds, bool Completed, bool NonFinite, string Fingerprint,
        IReadOnlyList<double> Episodes, int Losses, int Stopped, IReadOnlyList<double>[] LapSeconds, double[] CornerSeconds, double WindowSeconds,
        long Steps, double RealMicroseconds, IReadOnlyList<CourseEvent> Events)
    {
        /// <summary>Épisodes où le joueur, qui n'évite personne, est l'une des deux voitures.</summary>
        public int PlayerContacts => Events.Count(e => e.Other is not null && e.InvolvesPlayer);

        public int ContactEpisodes => Episodes.Count;
        public int EpisodesBeforeGreen => Episodes.Count(t => t < GreenSeconds);
        public int EpisodesInWindow => double.IsNaN(WindowSeconds) ? Episodes.Count(t => t >= GreenSeconds) : Episodes.Count(t => t >= GreenSeconds && t <= GreenSeconds + WindowSeconds);

        /// <summary>Voitures qui ont fini tous les tours demandés.</summary>
        public int Finishers => LapSeconds.Count(l => l.Count >= Spec.Laps);

        /// <summary>Médiane des tours 2 à 5 de toutes les IA (le tour 1 part de l'arrêt) ; NaN sans tour.</summary>
        public double LapMedian => Median([.. LapSeconds.Skip(1).SelectMany(l => l.Skip(1).Take(4))]);
    }

    /// <summary>Joue la course : pas à pas, jusqu'à l'arrivée de toutes les voitures attendues, la fin de la fenêtre ou la garde.</summary>
    public CourseResult Run(CourseSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        if (spec.AiCount < 0 || spec.AiCount > PhysicsSession.MaxOpponents) throw new ArgumentOutOfRangeException(nameof(spec), "nombre d'IA hors limites");
        InfoTimingBench timer = InfoTimingBench.Start();
        Context ctx = ContextOf(spec.StageId, spec.VehicleId);
        StageSetup stage = ctx.Stage;
        VehicleSpecs specs = ctx.Specs;
        RoadAlignment road = stage.Course.Road;
        float lap = LapOf(stage);
        VehicleSpawn start = stage.GetSpawn(in specs, out _);
        float startStation = road.Project(new Vector2(start.PositionMeters.X, start.PositionMeters.Y)).Station;
        VehicleSpawn[] spawns = spec.Grid?.Invoke(stage, start, spec.AiCount) ?? GridSpawns.Behind(stage, start, spec.AiCount);
        OpponentRequest[] opponents = [.. spawns.Select(s => new OpponentRequest(ctx.Configuration, specs, s, null))];

        Func<int, IDriverCommandSource> roster = Grid(spec.StageId, spec.VehicleId, spec.AiCount, spec.Seed, spec.Avoidance);
        AiDriver[] ai = new AiDriver[spec.AiCount];
        IDriverCommandSource Make(int index)
        {
            AiDriver driver = (AiDriver)roster(index);
            ai[index] = driver;
            return spec.WrapAi?.Invoke(index, driver) ?? driver;
        }

        AiDriver playerDriver = HumanLikeDriver(spec.StageId, spec.VehicleId, spec.Seed, spec.PlayerPace);
        Gate gate = new(playerDriver);
        int cars = spec.AiCount + 1;
        int laps = Math.Max(1, spec.Laps);
        double guard = spec.MaxSeconds > 0 ? spec.MaxSeconds : 260d * laps;
        double dt = 1d / spec.Hz;
        int sampleEvery = Math.Max(1, spec.Hz / 20);

        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(ctx.Configuration, specs, stage, new SimulationRate(spec.Hz),
            DriverOverride: gate, Opponents: opponents, Race: LocalRaceComposer.Attach, OpponentDriverFactory: Make, RaceLaps: spec.Laps));
        PhysicsSession session = composed.Session;
        try
        {
            session.Reset(composed.Spawn);
            double[] progress = new double[cars], lastStation = new double[cars], lastCrossing = new double[cars], slowFor = new double[cars], corner = new double[cars];
            int[] done = new int[cars];
            bool[] lost = new bool[cars], stopped = new bool[cars], joined = new bool[cars];
            List<double>[] lapSeconds = [.. Enumerable.Range(0, cars).Select(_ => new List<double>())];
            Array.Fill(corner, double.NaN);
            CourseSample sample = new(cars) { LapMeters = lap };
            List<double> episodes = [];
            HashSet<int> excluded = [.. spec.Excluded ?? []];
            using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            bool released = false, nonFinite = false, completed = false;
            double green = double.NaN, lastIncrease = double.NegativeInfinity, windowEnd = double.NaN, windowSeconds = double.NaN;
            double cornerProgress = double.NaN;
            long contacts = 0, steps = 0;
            List<CourseEvent> events = [];
            Dictionary<(int, int), double> lastTouch = [];
            // Les derniers relevés de chaque voiture, tous les 0,25 s, pour l'approche d'un contact.
            const int HistoryLength = 20;
            string[][] history = [.. Enumerable.Range(0, cars).Select(_ => new string[HistoryLength])];
            int historyCount = 0, historyEvery = Math.Max(1, spec.Hz / 4);
            IReadOnlyList<string> Before(int a, int b) =>
                [.. Enumerable.Range(Math.Max(0, historyCount - HistoryLength), Math.Min(historyCount, HistoryLength))
                    .Select(k => $"{history[a][k % HistoryLength]}{(b < 0 ? "" : " | " + history[b][k % HistoryLength])}")];
            CarMoment Moment(int c, PublishedStep step)
            {
                Vector3 position = c == 0 ? step.Vehicle.State.PositionMeters : step.Opponents[c - 1].PositionMeters;
                Vector3 velocity = c == 0 ? step.Vehicle.State.LinearVelocityMps : step.Opponents[c - 1].LinearVelocityMps;
                RoadProjection at = road.Project(new Vector2(position.X, position.Y));
                AiDriver driver = c == 0 ? playerDriver : ai[c - 1];
                return new CarMoment(c, at.Station, at.Offset, new Vector2(velocity.X, velocity.Y).Length(), driver.OffLineMeters, driver.LateralShiftMeters, driver.RaceMode, driver.IsRecovering);
            }

            while (true)
            {
                PublishedStep step = session.Advance();
                steps++;
                double now = steps * dt;
                for (int c = 0; c < cars; c++)
                {
                    Vector3 position; Quaternion orientation;
                    if (c == 0) { position = step.Vehicle.State.PositionMeters; orientation = step.Vehicle.State.Orientation; }
                    else { OpponentState o = step.Opponents[c - 1]; position = o.PositionMeters; orientation = o.Orientation; }
                    hash.AppendData(MemoryMarshal.AsBytes(new ReadOnlySpan<Vector3>(in position)));
                    hash.AppendData(MemoryMarshal.AsBytes(new ReadOnlySpan<Quaternion>(in orientation)));
                }
                if (!released && step.Race.Active && step.Race.Phase >= RacePhase.Racing)
                {
                    released = true;
                    gate.Released = true;
                    green = now;
                    Array.Fill(lastCrossing, now);
                }
                if (released && steps % historyEvery == 0)
                {
                    for (int c = 0; c < cars; c++)
                    {
                        CarMoment m = Moment(c, step);
                        AiDriver driver = c == 0 ? playerDriver : ai[c - 1];
                        history[c][historyCount % HistoryLength] = string.Create(System.Globalization.CultureInfo.InvariantCulture,
                            $"{m} plafond {driver.SpeedCapMps * 3.6f:0} vise {driver.TargetSpeedMps * 3.6f:0} gaz {driver.ThrottleCommand:0.0} frein {driver.BrakeCommand:0.0}");
                    }
                    historyCount++;
                }
                long count = session.CarContactCount;
                if (count > contacts)
                {
                    if (episodes.Count == 0 || now - lastIncrease > EpisodeGapSeconds) episodes.Add(now);
                    lastIncrease = now;
                    contacts = count;
                    if (ClosestPair(step, cars) is var (a, b) && a >= 0)
                    {
                        bool known = lastTouch.TryGetValue((a, b), out double before) && now - before <= EpisodeGapSeconds;
                        lastTouch[(a, b)] = now;
                        if (!known)
                        {
                            CarMoment first = Moment(a, step), second = Moment(b, step);
                            events.Add(new CourseEvent(now, first, second, Wrap(second.LapStation - first.LapStation, lap), Before(a, b)));
                        }
                    }
                }
                if (steps % sampleEvery != 0) continue;

                sample.Seconds = now;
                sample.Green = released;
                sample.SecondsSinceGreen = released ? now - green : 0;
                sample.Contacts = contacts;
                for (int c = 0; c < cars; c++)
                {
                    Vector3 position, velocity;
                    if (c == 0) { position = step.Vehicle.State.PositionMeters; velocity = step.Vehicle.State.LinearVelocityMps; }
                    else { OpponentState o = step.Opponents[c - 1]; position = o.PositionMeters; velocity = o.LinearVelocityMps; }
                    if (!float.IsFinite(position.X + position.Y + position.Z + velocity.X + velocity.Y + velocity.Z)) nonFinite = true;
                    float station = road.Project(new Vector2(position.X, position.Y)).Station;
                    if (steps == sampleEvery) progress[c] = Wrap(station - startStation, lap);
                    else progress[c] += Wrap(station - lastStation[c], lap);
                    lastStation[c] = station;
                    AiDriver? driver = c == 0 ? playerDriver : ai[c - 1];
                    sample.Progress[c] = progress[c];
                    sample.Speed[c] = new Vector2(velocity.X, velocity.Y).Length();
                    sample.OffLine[c] = driver?.OffLineMeters ?? 0f;
                    sample.Shift[c] = driver?.LateralShiftMeters ?? 0f;
                    sample.Mode[c] = driver?.RaceMode ?? RacecraftMode.Free;
                    sample.Recovering[c] = driver?.IsRecovering ?? false;
                }
                if (!released) { spec.Observe?.Invoke(sample); continue; }

                if (spec.FirstCornerWindow && double.IsNaN(cornerProgress)) cornerProgress = FirstCornerProgress(ctx, spec, playerDriver, startStation, lap);
                bool windowOpen = double.IsNaN(windowEnd);
                for (int c = 0; c < cars; c++)
                {
                    if (!double.IsNaN(cornerProgress) && double.IsNaN(corner[c]) && progress[c] >= cornerProgress) corner[c] = now - green;
                    while (done[c] < laps && progress[c] >= (done[c] + 1) * (double)lap)
                    {
                        lapSeconds[c].Add(now - lastCrossing[c]);
                        lastCrossing[c] = now;
                        done[c]++;
                    }
                    float off = Math.Abs(sample.OffLine[c] - sample.Shift[c]);
                    // Une case de grille peut être à plus de 4 m de la ligne : l'écart ne compte qu'une fois la ligne rejointe.
                    joined[c] |= off <= LossOffLineMeters;
                    if ((joined[c] && off > LossOffLineMeters || sample.Recovering[c]) && !lost[c])
                    {
                        lost[c] = true;
                        events.Add(new CourseEvent(now, Moment(c, step), null, 0, Before(c, -1)));
                    }
                    slowFor[c] = sample.Speed[c] < StoppedSpeedMps ? slowFor[c] + sampleEvery * dt : 0;
                    if (slowFor[c] > StoppedSeconds && now - green >= StoppedAfterGreenSeconds) stopped[c] = true;
                }
                spec.Observe?.Invoke(sample);

                if (spec.FirstCornerWindow && windowOpen && corner.All(t => !double.IsNaN(t)))
                {
                    windowSeconds = corner.Max() + WindowMarginSeconds;
                    windowEnd = green + windowSeconds;
                }
                if (!double.IsNaN(windowEnd) && now >= windowEnd) { completed = true; break; }
                if (!spec.FirstCornerWindow && Enumerable.Range(0, cars).All(c => done[c] >= laps || (c > 0 && excluded.Contains(c - 1)))) { completed = true; break; }
                if (now - green >= guard) break;
                if (!released && now > 120) throw new InvalidOperationException("les feux ne s'éteignent pas en 120 s");
            }
            if (!released) throw new InvalidOperationException("les feux ne se sont pas éteints");
            return new CourseResult(spec, green, steps * dt, completed, nonFinite, Convert.ToHexString(hash.GetHashAndReset()), episodes,
                lost.Count(l => l), stopped.Count(s => s), [.. lapSeconds], corner, windowSeconds, steps, timer.Microseconds, events);
        }
        finally { session.Dispose(); }
    }

    /// <summary>Progression (depuis la ligne de départ) du premier virage : premier nœud de la ligne, après le départ, où la vitesse cible du pilote passe sous <see cref="FirstCornerShare"/> du maximum.</summary>
    private double FirstCornerProgress(Context ctx, CourseSpec spec, AiDriver driver, float startStation, float lap)
    {
        IReadOnlyList<float> targets = driver.TargetSpeeds;
        if (targets.Count == 0) return double.NaN;
        VehicleSpecs specs = ctx.Specs;
        LearnedLine line = Lines().Resolve(ctx.Stage, ctx.StageId, ctx.VehicleId, in specs, ctx.Configuration, out _);
        IReadOnlyList<Vector2> points = line.LineOn(ctx.Stage, in specs).Points;
        float limit = targets.Max() * FirstCornerShare;
        double best = double.NaN;
        for (int i = 0; i < Math.Min(points.Count, targets.Count); i++)
        {
            if (targets[i] >= limit) continue;
            double along = Wrap(ctx.Stage.Course.Road.Project(points[i]).Station - startStation, lap);
            if (along < 0) along += lap;
            if (along > 5 && (double.IsNaN(best) || along < best)) best = along;
        }
        return best;
    }

    private static double Wrap(double delta, double lap)
    {
        if (delta > lap / 2) delta -= lap;
        else if (delta < -lap / 2) delta += lap;
        return delta;
    }

    internal static double Median(IReadOnlyCollection<double> values)
    {
        if (values.Count == 0) return double.NaN;
        double[] sorted = [.. values.Order()];
        int mid = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }

    // ---- pilotes qui en enveloppent un autre -----------------------------------------------------------------------------------------------

    /// <summary>Transmet tout au pilote enveloppé ; les dérivés changent <see cref="GetCommand"/>.</summary>
    public abstract class Forwarding(IDriverCommandSource inner) : IDriverCommandSource
    {
        protected IDriverCommandSource Inner { get; } = inner;
        public bool UsesTarmacAssist => Inner.UsesTarmacAssist;
        public bool ReadsSharedTrackState => Inner.ReadsSharedTrackState;
        public void BindTrackState(TrackWaterState? water) => Inner.BindTrackState(water);
        public bool UsesRaceView => Inner.UsesRaceView;
        public void BindRaceView(RacingGame.Session.Race.RaceView? view, int participantId) => Inner.BindRaceView(view, participantId);
        public virtual void Reset() => Inner.Reset();
        public float SteeringLockExcessRadians => Inner.SteeringLockExcessRadians;
        public abstract DriverInputs GetCommand(in DriverStep step, in DriverObservation observation);
    }

    /// <summary>Le joueur : au frein jusqu'à l'extinction des feux, puis le pilote.</summary>
    public sealed class Gate(IDriverCommandSource inner) : Forwarding(inner)
    {
        public bool Released { get; set; }
        public override DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) =>
            Released ? Inner.GetCommand(in step, in observation) : new DriverInputs { Brake = 1f };
    }

    /// <summary>Une voiture lente : au-dessus de <paramref name="capMps"/>, plus de gaz et un frein léger.</summary>
    public sealed class SpeedCapped(IDriverCommandSource inner, float capMps) : Forwarding(inner)
    {
        public override DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            DriverInputs inputs = Inner.GetCommand(in step, in observation);
            if (observation.SpeedMps > capMps)
            {
                inputs.Throttle = 0f;
                inputs.Brake = Math.Max(inputs.Brake, .3f);
            }
            return inputs;
        }
    }

    /// <summary>Une voiture qui s'arrête : au frein à fond à partir de <paramref name="afterSeconds"/> de temps de pilote.</summary>
    public sealed class StopsAt(IDriverCommandSource inner, double afterSeconds) : Forwarding(inner)
    {
        private double _elapsed;
        public bool Stopping => _elapsed >= afterSeconds;
        public override void Reset() { _elapsed = 0; base.Reset(); }

        public override DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            _elapsed += step.DeltaSeconds;
            return Stopping ? new DriverInputs { Brake = 1f } : Inner.GetCommand(in step, in observation);
        }
    }

    /// <summary>Une sortie de piste provoquée : le volant braqué de <paramref name="steerRad"/> pendant <paramref name="seconds"/>, sans gaz, à partir de <paramref name="afterSeconds"/> de temps de pilote.</summary>
    public sealed class Excursion(IDriverCommandSource inner, double afterSeconds, double seconds, float steerRad) : Forwarding(inner)
    {
        private double _elapsed;
        public bool Started => _elapsed >= afterSeconds;
        public override void Reset() { _elapsed = 0; base.Reset(); }

        public override DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            _elapsed += step.DeltaSeconds;
            DriverInputs inputs = Inner.GetCommand(in step, in observation);
            if (_elapsed >= afterSeconds && _elapsed < afterSeconds + seconds) { inputs.SteeringWheelAngleRad = steerRad; inputs.Throttle = 0f; }
            return inputs;
        }
    }
}
