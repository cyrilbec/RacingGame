using System.Numerics;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Race;
using System.Runtime.InteropServices;

namespace RacingGame.Harness;

/// <summary>
/// Mode en pipeline du monde des IA (plan 139, contrat-pipeline.md, section 4) : Sebring, <c>2024_porsche_992_gt3_r</c>, joueur piloté par un <see cref="AiDriver"/>,
/// 8 IA, gomme activée, course de 3 tours (feux, retenue des IA), 60 s. Course S : mode réseau synchrone, latence de 2 lots, conditions nulles ; course P : la même
/// avec le monde des IA dans son thread. Critère : états du joueur et de toutes les IA identiques au bit près à chaque pas, classements identiques, au moins un contact
/// joueur-IA appliqué, 0 octet alloué par pas après 5 s. La grille est resserrée (8 m entre rangs) et la première IA à côté du joueur (2,3 m d'écart latéral, les deux visent le même axe) : le contact a lieu peu après
/// l'extinction des feux (pas 7 000).
/// </summary>
public static class PipelineScenarios
{
    public const int OpponentCount = 8, Laps = 3, LatencyBatches = 2;
    public const double Seconds = 60, AllocationWarmUpSeconds = 5, ContactSeconds = 10;
    public const float PlayerPace = .6f, OpponentPace = .8f, RowSpacingMeters = 8f, SideMeters = 2.3f;

    // Le joueur, retenu (frein serré) jusqu'à l'extinction des feux reçue dans le classement : le seul chemin que la session lit du serveur, par message.
    internal sealed class HeldDriver(IDriverCommandSource inner) : IDriverCommandSource
    {
        public bool Released;
        public bool UsesTarmacAssist => inner.UsesTarmacAssist;
        public bool ReadsSharedTrackState => inner.ReadsSharedTrackState;
        public float SteeringLockExcessRadians => inner.SteeringLockExcessRadians;
        public void Reset() => inner.Reset();
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) =>
            Released ? inner.GetCommand(in step, in observation) : new DriverInputs { Brake = 1f };
    }

    /// <summary>Une course composée : la session, le joueur et le serveur local (synchrone ou en pipeline).</summary>
    public sealed class Composed : IDisposable
    {
        internal Composed(PhysicsSession session, VehicleSimulator player, SeparateLocalServer server, HeldDriver held)
        {
            Session = session;
            Player = player;
            Server = server;
            Held = held;
        }

        internal HeldDriver Held { get; }
        public PhysicsSession Session { get; }
        public VehicleSimulator Player { get; }
        public SeparateLocalServer Server { get; }
        public bool Pipelined => Server is PipelinedLocalServer;

        /// <summary>Le joueur a reçu l'extinction des feux.</summary>
        public bool Released => Held.Released;

        /// <summary>Un pas de la session ; l'extinction des feux reçue relâche le joueur.</summary>
        public PublishedStep Advance()
        {
            PublishedStep step = Session.Advance();
            if (step.Race.Active && step.Race.GreenStep >= 0) Held.Released = true;
            return step;
        }

        public void Dispose() => Session.Dispose();
    }

    /// <param name="Race">Vrai : course de 3 tours (feux, retenue, classement) ; faux : départ lancé, sans classement.</param>
    /// <param name="Peloton">Vrai : deux files de 8 m devant le joueur (31 IA du banc) ; faux : grille derrière lui (8 IA).</param>
    public static Composed Compose(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup stage, int hz, int opponentCount, bool pipeline,
        bool race = true, bool peloton = false)
    {
        DriverCapability capability = AiDriverScenarios.CapabilityOf(vehicleId, in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0f);
        IDriverCommandSource NewDriver(float pace) => new AiDriver(in specs, line, capability, pace);
        VehicleSpawn player = stage.GetSpawn(in specs, out _);
        StageCourse course = stage.Course;
        float playerStation = course.Road.Project(new Vector2(player.PositionMeters.X, player.PositionMeters.Y)).Station;
        float playerBehind = course.StartStation - playerStation;
        OpponentRequest[] opponents = new OpponentRequest[opponentCount];
        for (int i = 0; i < opponentCount; i++)
        {
            VehicleSpawn spawn;
            if (peloton) spawn = AdversairesScenarios.RoadPose(stage, player, playerStation + 40f + RowSpacingMeters * (i / 2), i % 2 == 0 ? -1.5f : 1.5f);
            else
            {
                // Grille en quinconce derrière le joueur ; les stations avant la ligne de départ se comptent depuis l'arrivée quand elles passent sous le début du tracé.
                float behind = playerBehind + RowSpacingMeters * i;
                float station = behind <= course.StartStation ? course.StartStation - behind : course.FinishStation - behind;
                spawn = AdversairesScenarios.RoadPose(stage, player, station, i == 0 ? SideMeters : i % 2 == 0 ? -.6f : 2f);
            }
            opponents[i] = new OpponentRequest(configuration, specs, spawn, null);
        }
        HeldDriver held = new(NewDriver(PlayerPace));
        if (!race) held.Released = true;
        SeparateLocalServer? server = null;
        RaceAttachment Attach(RaceCompositionContext context)
        {
            RaceAttachment attachment = LocalRaceComposer.Attach(pipeline ? context : context with { SeparateServer = true, LatencyBatches = LatencyBatches });
            server = (SeparateLocalServer)attachment.LocalServer!;
            return attachment;
        }
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(hz),
            DriverOverride: held, RubberLevel: .5f, Opponents: opponents, Race: Attach, OpponentDriverFactory: _ => NewDriver(OpponentPace),
            RaceLaps: race ? Laps : 0, AiPipeline: pipeline));
        PhysicsSession session = composed.Session;
        session.Reset(composed.Spawn);
        return new Composed(session, (VehicleSimulator)composed.Solver, server!, held);
    }

    /// <summary>Empreintes par pas (FNV-1a 64 bits des champs de l'état, bit à bit) du joueur, de chaque IA et du classement reçu par le joueur.</summary>
    private sealed class Recording(int steps, int cars)
    {
        public readonly ulong[] Player = new ulong[steps + 1], Race = new ulong[steps + 1];
        public readonly ulong[] Ai = new ulong[(steps + 1) * cars];
        public long FirstContactStep = -1, Contacts, SessionBytes, ThreadBytes, Dropped;
        public long ServerSteps;
    }

    /// <param name="FirstDifferentStep">Premier pas où une empreinte diffère entre S et P, 0 si aucune.</param>
    /// <param name="FirstDifferentCar">Participant de cette différence : 0 le joueur, 1 à 8 les IA, -1 le classement ; -2 si aucune.</param>
    /// <param name="Contacts">Impulsions de contact appliquées par les IA (S puis P) ; <paramref name="FirstContactStep"/> : pas de la première (S puis P).</param>
    /// <param name="SessionBytes">Octets alloués par le thread de la session après <see cref="AllocationWarmUpSeconds"/> (S puis P) ; <paramref name="ThreadBytes"/> : par le thread du pipeline (P).</param>
    public sealed record Result(int Hz, long Steps, long FirstDifferentStep, int FirstDifferentCar, long[] Contacts, long[] FirstContactStep, long[] SessionBytes, long ThreadBytes,
        long[] Dropped, long[] ServerSteps);

    public static Result Run(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup stage, int hz, double seconds = Seconds)
    {
        Recording s = RunOne(configuration, vehicleId, specs, stage, hz, seconds, pipeline: false);
        Recording p = RunOne(configuration, vehicleId, specs, stage, hz, seconds, pipeline: true);
        long steps = (long)(seconds * hz);
        long differentStep = 0;
        int differentCar = -2;
        for (long n = 1; n <= steps && differentStep == 0; n++)
        {
            if (s.Player[n] != p.Player[n]) { differentStep = n; differentCar = 0; break; }
            for (int i = 0; i < OpponentCount; i++)
                if (s.Ai[n * OpponentCount + i] != p.Ai[n * OpponentCount + i]) { differentStep = n; differentCar = 1 + i; break; }
            if (differentStep != 0) break;
            if (s.Race[n] != p.Race[n]) { differentStep = n; differentCar = -1; }
        }
        return new Result(hz, steps, differentStep, differentCar, [s.Contacts, p.Contacts], [s.FirstContactStep, p.FirstContactStep],
            [s.SessionBytes, p.SessionBytes], p.ThreadBytes, [s.Dropped, p.Dropped], [s.ServerSteps, p.ServerSteps]);
    }

    private static Recording RunOne(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup stage, int hz, double seconds, bool pipeline)
    {
        int steps = (int)(seconds * hz);
        Recording r = new(steps, OpponentCount);
        using Composed run = Compose(configuration, vehicleId, specs, stage, hz, OpponentCount, pipeline);
        PhysicsSession session = run.Session;
        CarWorld world = run.Server.Inner.World ?? throw new InvalidOperationException("Course sans monde des IA.");
        ContactLedger ledger = session.ContactLedger;
        long applied = 0;
        // Dans le thread qui exécute le serveur : le thread de la session pour S, celui du pipeline pour P.
        run.Server.AfterStep = step =>
        {
            for (int i = 0; i < OpponentCount; i++)
            {
                VehicleState state = world.Result(i).State;
                r.Ai[step * OpponentCount + i] = Fingerprint(in state);
            }
            r.ServerSteps = step;
            if (ledger.Applied != applied)
            {
                applied = ledger.Applied;
                if (r.FirstContactStep < 0) r.FirstContactStep = step;
            }
        };
        int warm = (int)(AllocationWarmUpSeconds * hz);
        long before = 0, threadBefore = 0;
        PipelinedLocalServer? pipelined = run.Server as PipelinedLocalServer;
        for (int n = 1; n <= steps; n++)
        {
            if (n == warm + 1)
            {
                before = GC.GetAllocatedBytesForCurrentThread();
                threadBefore = pipelined?.ThreadAllocatedBytes ?? 0;
            }
            PublishedStep step = run.Advance();
            VehicleState state = step.Vehicle.State;
            RaceStatus status = step.Race;
            r.Player[n] = Fingerprint(in state);
            r.Race[n] = Fingerprint(in status);
        }
        r.SessionBytes = GC.GetAllocatedBytesForCurrentThread() - before;
        run.Server.WaitIdle();
        r.ThreadBytes = pipelined is null ? 0 : pipelined.ThreadAllocatedBytes - threadBefore;
        r.Contacts = ledger.Applied;
        r.Dropped = session.ConnectionDropped;
        return r;
    }

    // ---- empreintes -----------------------------------------------------------------------------------------------

    private const ulong Offset = 14695981039346656037UL, Prime = 1099511628211UL;

    private static ulong Mix(ulong hash, uint bits) => (hash ^ bits) * Prime;
    private static ulong Mix(ulong hash, float value) => Mix(hash, (uint)BitConverter.SingleToInt32Bits(value));
    private static ulong Mix(ulong hash, long value) => Mix(Mix(hash, (uint)value), (uint)(value >> 32));
    private static ulong Mix(ulong hash, Vector3 v) => Mix(Mix(Mix(hash, v.X), v.Y), v.Z);

    private static ulong Fingerprint(in VehicleState state)
    {
        ulong h = Offset;
        h = Mix(h, state.PositionMeters);
        h = Mix(Mix(Mix(Mix(h, state.Orientation.X), state.Orientation.Y), state.Orientation.Z), state.Orientation.W);
        h = Mix(h, state.LinearVelocityMps);
        h = Mix(h, state.AngularVelocityRadPerSec);
        h = Mix(h, state.EngineRpm);
        return Mix(h, (uint)state.Gear);
    }

    private static ulong Fingerprint(in RaceStatus status)
    {
        ulong h = Offset;
        h = Mix(h, (uint)(status.Active ? 1 : 0));
        h = Mix(h, (uint)status.Phase);
        h = Mix(h, (uint)(status.LightsOn | (status.LocalFlags << 8) | (status.Count << 16)));
        h = Mix(h, (uint)status.TotalLaps);
        h = Mix(h, status.Step);
        h = Mix(h, status.ChequeredStep);
        h = Mix(h, status.GreenStep);
        h = Mix(h, status.LastWarningStep);
        h = Mix(h, status.LastPenaltyStep);
        h = Mix(h, (uint)(status.LastPenaltyKind | (status.PlayerFinishOrder << 8)));
        ReadOnlySpan<StandingsEntry> entries = status.Entries;
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(entries[..Math.Min((int)status.Count, entries.Length)]);
        foreach (byte b in bytes) h = (h ^ b) * Prime;
        return h;
    }
}
