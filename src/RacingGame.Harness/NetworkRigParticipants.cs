using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;
using RacingGame.Race.Udp;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Un participant du banc : son horloge propre, sa connexion, ses pas et les octets alloués par ses pas après la mise en température.</summary>
public class RigParticipant(ManualClock clock, IRaceConnection connection)
{
    public ManualClock Clock { get; } = clock;
    public IRaceConnection Connection { get; } = connection;
    public long Steps { get; internal set; }
    /// <summary>Plus long pas mesuré, en µs d'horloge murale (serveur seulement), et pas faits pendant qu'une vérification de tour tourne : leur nombre, et ceux qui ont dépassé la période.</summary>
    public long MaxStepMicros { get; internal set; }
    public long StepsDuringVerification { get; internal set; }
    /// <summary>Pas du serveur au-delà de leur période hors vérification (après la mise en température) : le bruit de la machine, pour comparer.</summary>
    public long StepsOverPeriodOutsideVerification { get; internal set; }
    public long StepsOutsideVerification { get; internal set; }
    public long StepsOverPeriodDuringVerification { get; internal set; }
    /// <summary>Les premiers pas du serveur au-delà de leur période pendant une vérification : pas et durée en µs (diagnostic).</summary>
    public List<(long Step, long Micros)> SlowSteps { get; } = [];
    /// <summary>Octets alloués par les pas faits après <see cref="NetworkRig.WarmUpSeconds"/> de temps vrai.</summary>
    public long AllocatedBytes { get; internal set; }
    public long Dropped => Connection.Dropped;
    /// <summary>Extrémité UDP de ce participant ; null en réseau simulé.</summary>
    public virtual UdpRaceEndpoint? Udp { get; internal set; }
    /// <summary>Trames reçues perdues faute de place, et trames refusées pour une signature fausse (UDP) ; 0 en réseau simulé.</summary>
    public long Overflow => Udp?.Overflow ?? 0;
    public long BadSignature => Udp?.BadSignature ?? 0;
}

/// <summary>Un humain du banc : sa session en mode distant, son pas local et le relevé de ce qu'il reçoit des autres humains.</summary>
public sealed class RigClient(ManualClock clock, RigConnection connection, ClockedConnection clocked, ParticipantId id, PhysicsSession session, double driftPpm)
    : RigParticipant(clock, clocked)
{
    public ParticipantId Id { get; } = id;
    /// <summary>Enregistreurs du replay envoyé au serveur après l'arrivée ; null sans <see cref="NetworkRigSetup.VerifyLaps"/>.</summary>
    internal RacingGame.Session.Replay.ReplayRecorder? Recorder { get; init; }
    internal RacingGame.Session.Replay.HybridReplayRecorder? Hybrid { get; init; }
    public PhysicsSession Session { get; } = session;
    /// <summary>Solveur du joueur de ce client.</summary>
    public IVehicleSimulation? Solver { get; internal init; }
    /// <summary>Gomme et eau de la piste de ce client (nulles sans elles).</summary>
    public TrackRubberState? Rubber { get; internal init; }
    public TrackWaterState? Water { get; internal init; }
    public double DriftPpm { get; } = driftPpm;
    /// <summary>Poignée de main de ce client avec le serveur (clé de partie, jeton).</summary>
    public RemoteRaceClient Remote { get; internal init; } = null!;
    /// <summary>Correction de cadence du régulateur d'horloge, lue à chaque pas.</summary>
    public double Rate => Clocked.Sync.Rate;
    public ClockedConnection Clocked { get; } = clocked;
    /// <summary>Voitures distantes publiées au dernier pas.</summary>
    public int RemoteCars { get; internal set; }
    /// <summary>Statut de course publié au dernier pas (classement reçu du serveur).</summary>
    public RacingGame.Session.Race.RaceStatus Race { get; internal set; }
    /// <summary>Pas où le statut de course reçu a changé, comptés : classements appliqués sur ce client.</summary>
    public long StandingsSeen { get; internal set; }
    internal double NextMicros;
    public RigConnection Link { get; } = connection;
    /// <summary>États postés modifiés par ce client (connexion de test) ; null : tels quels.</summary>
    public Func<CarStateMessage, CarStateMessage>? Tamper { get => Link.Tamper; set => Link.Tamper = value; }
    /// <summary>Extrémité du réseau simulé de ce client ; change à chaque reconnexion (nouvelle adresse).</summary>
    internal IRaceConnection Transport { get; set; } = null!;
    public override UdpRaceEndpoint? Udp => Transport as UdpRaceEndpoint;
    /// <summary>Faux entre <see cref="Disconnect"/> et <see cref="Reconnect"/> : le client ne fait plus de pas.</summary>
    public bool Online { get; internal set; } = true;
    /// <summary>Adresses de connexion prises par ce client, la première comprise.</summary>
    public int Connections { get; internal set; } = 1;

    /// <summary>Le client disparaît du réseau (contrat-participants.md, section 4) : il ne fait plus de pas, ses messages en vol sont perdus.</summary>
    public void Disconnect() => Link.Rig!.DisconnectClient(this);

    /// <summary>Le client revient par une nouvelle adresse avec son jeton : même participant, sa voiture reprend à la dernière pose connue du serveur, vitesse nulle.</summary>
    public void Reconnect() => Link.Rig!.ReconnectClient(this);
    /// <summary>Temps vrai (µs) de l'arrivée en cours de course, -1 pour un client présent au départ.</summary>
    public double JoinedAtMicros { get; internal set; } = -1;
    /// <summary>Secondes vraies entre l'arrivée et le dernier morceau de l'instantané de la piste, -1 tant qu'il n'est pas reçu.</summary>
    public double TrackSyncedAfterSeconds { get; internal set; } = -1;
}

/// <summary>Connexion d'un client du banc : note les états qu'il poste et compare ceux qu'il reçoit des autres humains.</summary>
public sealed class RigConnection(IRaceConnection inner) : IRaceConnection, IRaceMessageSink
{
    internal const int Ring = 4096;
    private readonly VehicleState[] _sent = new VehicleState[Ring];
    private readonly long[] _sentStep = new long[Ring];
    private IRaceMessageSink? _sink;
    internal NetworkRig? Rig;

    /// <summary>États reçus d'un autre humain, comparés à ceux qu'il a publiés ; ceux dont l'émission n'est plus en mémoire ; ceux qui diffèrent d'un bit.</summary>
    public long Compared { get; private set; }
    public long Unmatched { get; private set; }
    public long Mismatches { get; private set; }

    /// <summary>Octets de charge utile reçus, dont ceux des journaux de piste et ceux des cellules qui font foi.</summary>
    public long PayloadBytes { get; private set; }
    public long JournalBytes { get; private set; }
    public long CellBytes { get; private set; }

    internal void Clear() => Array.Fill(_sentStep, -1L);

    public ParticipantId Local => inner.Local;
    public int LatencySteps => inner.LatencySteps;
    public long Dropped => inner.Dropped;
    public void Post(in CarDescriptionMessage message) => inner.Post(in message);
    public void Post(in ContactMessage message) => inner.Post(in message);
    public void Post(in TrackEffectsMessage message) => inner.Post(in message);
    public void Post(in RaceEventMessage message) => inner.Post(in message);
    public void Post(in StandingsMessage message) => inner.Post(in message);
    public void Post(in ClockMessage message) => inner.Post(in message);
    public void Post(in PayloadMessage message, ReadOnlySpan<byte> payload) => inner.Post(in message, payload);

    /// <summary>Connexion de test qui modifie les états postés (contrat-participants.md, scénario « Vraisemblance ») ; null : états tels quels.</summary>
    public Func<CarStateMessage, CarStateMessage>? Tamper { get; set; }

    public void Post(in CarStateMessage message)
    {
        CarStateMessage posted = Tamper is null ? message : Tamper(message);
        int slot = (int)(posted.Header.EmitStep & (Ring - 1));
        _sent[slot] = posted.State;
        _sentStep[slot] = posted.Header.EmitStep;
        inner.Post(in posted);
    }

    public int Drain(long step, IRaceMessageSink sink)
    {
        _sink = sink;
        return inner.Drain(step, this);
    }

    internal bool TryGetSent(long emitStep, out VehicleState state)
    {
        int slot = (int)(emitStep & (Ring - 1));
        state = _sent[slot];
        return _sentStep[slot] == emitStep;
    }

    public void OnCarDescription(in CarDescriptionMessage message) => _sink!.OnCarDescription(in message);
    public void OnContact(in ContactMessage message) => _sink!.OnContact(in message);
    public void OnTrackEffects(in TrackEffectsMessage message) => _sink!.OnTrackEffects(in message);
    /// <summary>Verdicts de la vérification des tours reçus (<see cref="RaceEventKind.LapVerified"/> et suivants), dans l'ordre d'arrivée.</summary>
    public List<(RaceEventKind Kind, ParticipantId Subject, int Value)> LapEvents { get; } = [];

    public void OnRaceEvent(in RaceEventMessage message)
    {
        if (message.Kind >= RaceEventKind.LapVerified) LapEvents.Add((message.Kind, message.Subject, message.Value));
        _sink!.OnRaceEvent(in message);
    }
    public void OnStandings(in StandingsMessage message) => _sink!.OnStandings(in message);
    public void OnClock(in ClockMessage message) => _sink!.OnClock(in message);
    public void OnPayload(in PayloadMessage message, ReadOnlySpan<byte> payload)
    {
        PayloadBytes += payload.Length;
        if (message.Kind == PayloadKind.TrackJournals) JournalBytes += payload.Length;
        else if (message.Kind == PayloadKind.TrackCells) CellBytes += payload.Length;
        _sink!.OnPayload(in message, payload);
    }

    public void OnCarState(in CarStateMessage message)
    {
        if (Rig?.Sender(message.Car) is { } sender)
        {
            if (sender.Link.TryGetSent(message.Header.EmitStep, out VehicleState sent))
            {
                Compared++;
                if (!BitEqual(sent, message.State)) Mismatches++;
            }
            else Unmatched++;
        }
        _sink!.OnCarState(in message);
    }

    private static bool BitEqual(VehicleState a, VehicleState b) =>
        Same(a.PositionMeters, b.PositionMeters) && Same(a.Orientation, b.Orientation) && Same(a.LinearVelocityMps, b.LinearVelocityMps)
        && Same(a.AngularVelocityRadPerSec, b.AngularVelocityRadPerSec) && Bits(a.EngineRpm) == Bits(b.EngineRpm) && a.Gear == b.Gear;

    private static int Bits(float value) => BitConverter.SingleToInt32Bits(value);
    private static bool Same(Vector3 a, Vector3 b) => Bits(a.X) == Bits(b.X) && Bits(a.Y) == Bits(b.Y) && Bits(a.Z) == Bits(b.Z);
    private static bool Same(Quaternion a, Quaternion b) => Bits(a.X) == Bits(b.X) && Bits(a.Y) == Bits(b.Y) && Bits(a.Z) == Bits(b.Z) && Bits(a.W) == Bits(b.W);
}
