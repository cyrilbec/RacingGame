using System.Numerics;
using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.Harness;

/// <summary>
/// Course complète de trois tours (plan 137, prompt 04), référence du chantier : le joueur et 8 adversaires pilotés par un <see cref="AiDriver"/>,
/// grille de départ, cinq feux, départ arrêté, damier et classement final, à 1 000 Hz, par la session et le serveur local comme en jeu. Les
/// messages du serveur sont relevés par une prise sur la connexion, sans copie hors de tableaux préalloués.
/// </summary>
public static class CourseTroisToursScenarios
{
    public const int OpponentCount = 8, Laps = 3, DefaultHz = 1000;
    private const float OpponentPace = .8f, RowSpacingMeters = 14f;
    private const double MaxSeconds = 1800;

    public readonly record struct RaceEvent(RaceEventKind Kind, long Step, int Subject, int Value);

    /// <param name="StartStep">Pas S de l'extinction des feux.</param>
    /// <param name="EndStep">Pas de <c>RaceOver</c>.</param>
    /// <param name="MaxGridDriftMeters">Plus grand écart horizontal d'une IA à sa pose de grille jusqu'au pas S compris, une fois posée.</param>
    /// <param name="AllocatedBytes">Octets alloués par le fil de simulation entre S + 1 et la fin.</param>
    /// <param name="FinalPhase">Phase du dernier classement publié.</param>
    /// <param name="Final">Dernier classement publié (trié par position).</param>
    public sealed record Result(int Hz, long StartStep, long EndStep, double MaxGridDriftMeters, long AllocatedBytes, RaceEvent[] Events,
        RacePhase FinalPhase, StandingsEntry[] Final, long DroppedStandings);

    // Pilote du joueur : retenu (frein serré) jusqu'à la levée de la barrière, comme celui des IA.
    private sealed class HeldDriver(IDriverCommandSource inner) : IDriverCommandSource
    {
        public Func<bool> Released = static () => false;
        public bool UsesTarmacAssist => inner.UsesTarmacAssist;
        public bool ReadsSharedTrackState => inner.ReadsSharedTrackState;
        public float SteeringLockExcessRadians => inner.SteeringLockExcessRadians;
        public void Reset() => inner.Reset();
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) =>
            Released() ? inner.GetCommand(in step, in observation) : new DriverInputs { Brake = 1f };
    }

    // Prise sur la connexion du client : relève événements et classements, rend les créneaux, transmet le reste à la session.
    private sealed class Tap(IRaceConnection inner) : IRaceConnection, IRaceMessageSink
    {
        private IRaceMessageSink? _sink;
        public readonly List<RaceEvent> Events = new(8192);
        public readonly StandingsEntry[] LastEntries = new StandingsEntry[ParticipantId.MaxParticipants];
        public int LastCount;
        public RacePhase LastPhase;
        public long StartedStep = -1, OverStep = -1;
        public Func<StandingsPool?> Pool = static () => null;

        public ParticipantId Local => inner.Local;
        public int LatencySteps => inner.LatencySteps;
        public long Dropped => inner.Dropped;
        public void Post(in CarDescriptionMessage message) => inner.Post(in message);
        public void Post(in CarStateMessage message) => inner.Post(in message);
        public void Post(in ContactMessage message) => inner.Post(in message);
        public void Post(in TrackEffectsMessage message) => inner.Post(in message);
        public void Post(in RaceEventMessage message) => inner.Post(in message);
        public void Post(in StandingsMessage message) => inner.Post(in message);
        public void Post(in ClockMessage message) => inner.Post(in message);
        public void Post(in PayloadMessage message, ReadOnlySpan<byte> payload) => inner.Post(in message, payload);

        public int Drain(long step, IRaceMessageSink sink)
        {
            _sink = sink;
            return inner.Drain(step, this);
        }

        public void OnCarDescription(in CarDescriptionMessage message) => _sink!.OnCarDescription(in message);
        public void OnCarState(in CarStateMessage message) => _sink!.OnCarState(in message);
        public void OnContact(in ContactMessage message) => _sink!.OnContact(in message);
        public void OnTrackEffects(in TrackEffectsMessage message) => _sink!.OnTrackEffects(in message);

        public void OnRaceEvent(in RaceEventMessage message)
        {
            Events.Add(new RaceEvent(message.Kind, message.Header.EmitStep, message.Subject.Value, message.Value));
            if (message.Kind == RaceEventKind.Started && StartedStep < 0) StartedStep = message.Header.EmitStep;
            if (message.Kind == RaceEventKind.RaceOver) OverStep = message.Header.EmitStep;
            _sink!.OnRaceEvent(in message);
        }

        public void OnStandings(in StandingsMessage message)
        {
            StandingsPool pool = Pool()!;
            StandingsTable table = pool[message.Slot];
            LastPhase = table.Phase;
            LastCount = table.Count;
            for (int i = 0; i < table.Count; i++) LastEntries[i] = table.Entries[i];
            pool.Return(message.Slot);
        }
    }

    public static Result Run(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup stage, int hz = DefaultHz)
    {
        DriverCapability capability = AiDriverScenarios.CapabilityOf(vehicleId, in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0f);
        IDriverCommandSource NewDriver() => new AiDriver(in specs, line, capability, OpponentPace);
        VehicleSpawn player = stage.GetSpawn(in specs, out _);
        // Grille en quinconce derrière le joueur (en pole) : une voiture par rangée de 14 m, à ±2 m de l'axe. Les stations avant la ligne de
        // départ se comptent depuis l'arrivée quand elles passent sous le début du tracé (le tracé déborde de la ligne : Sebring).
        StageCourse course = stage.Course;
        float playerBehind = course.StartStation - stage.Course.Road.Project(new Vector2(player.PositionMeters.X, player.PositionMeters.Y)).Station;
        VehicleSpawn[] grid = new VehicleSpawn[OpponentCount];
        for (int i = 0; i < OpponentCount; i++)
        {
            float behind = playerBehind + RowSpacingMeters * (i + 1);
            float station = behind <= course.StartStation ? course.StartStation - behind : course.FinishStation - behind;
            grid[i] = AdversairesScenarios.RoadPose(stage, player, station, i % 2 == 0 ? -2f : 2f);
        }
        OpponentRequest[] opponents = new OpponentRequest[OpponentCount];
        for (int i = 0; i < OpponentCount; i++) opponents[i] = new OpponentRequest(configuration, specs, grid[i], null);

        HeldDriver held = new(NewDriver());
        Tap? tap = null;
        RaceServer? server = null;
        RaceAttachment Attach(RaceCompositionContext context)
        {
            RaceAttachment attachment = LocalRaceComposer.Attach(context);
            server = (RaceServer)attachment.LocalServer!;
            tap = new Tap(attachment.Connection) { Pool = () => server.Standings };
            held.Released = () => server.Director.Gate!.Released;
            return attachment with { Connection = tap };
        }

        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(hz),
            DriverOverride: held, Opponents: opponents, Race: Attach, OpponentDriverFactory: _ => NewDriver(), RaceLaps: Laps));
        PhysicsSession session = composed.Session;
        session.Reset(composed.Spawn);
        Tap t = tap!;
        RaceDirector director = server!.Director;
        if (director.Laps != Laps) throw new InvalidOperationException($"Course : {director.Laps} tour(s) au lieu de {Laps} (circuit non bouclé ?).");

        long startStep = -1, tick = 0, before = 0, bytes = 0;
        double drift = 0;
        long limit = (long)(MaxSeconds * hz);
        while (t.OverStep < 0 && tick < limit)
        {
            PublishedStep step = session.AdvanceBatch(out _);
            tick += session.Rate.SubStepsPerBatch;
            if (startStep < 0 && t.StartedStep >= 0) startStep = t.StartedStep - 1 + director.StartStep;
            // La première seconde, la voiture tombe de sa pose et rebondit : 12 mm au contact, puis plus rien ne bouge.
            if (tick >= hz && (startStep < 0 || tick <= startStep))
            {
                for (int k = 0; k < OpponentCount; k++)
                {
                    Vector3 p = step.Opponents[k].PositionMeters, g = grid[k].PositionMeters;
                    double d = Math.Sqrt((p.X - g.X) * (p.X - g.X) + (p.Y - g.Y) * (p.Y - g.Y));
                    if (d > drift) drift = d;
                }
            }
            if (startStep >= 0 && tick == startStep) { before = GC.GetAllocatedBytesForCurrentThread(); }
            if (startStep >= 0 && tick > startStep) bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }
        long dropped = server.Standings?.EmptyCount ?? 0;
        session.Dispose();
        if (t.OverStep < 0) throw new InvalidOperationException($"Course : pas de RaceOver en {MaxSeconds:F0} s.");
        return new Result(hz, startStep, t.OverStep, drift, bytes, [.. t.Events], t.LastPhase, t.LastEntries[..t.LastCount], dropped);
    }
}
