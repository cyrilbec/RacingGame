using System.Numerics;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.Harness;

/// <param name="StageId">« oval » : l'ovale synthétique ; sinon un circuit de <c>content/stages</c> ; null : un terrain plat d'asphalte (ligne droite de 4 km, 1,6 km de large).</param>
/// <param name="ClientDriftPpm">Dérive de l'horloge de chaque client en ppm, une par humain ; positive = le client va plus vite.</param>
/// <param name="HumanSpawn">Position de départ de l'humain d'indice donné ; défaut : voitures réparties sur le tour, humains d'abord.</param>
/// <param name="HumanDriver">Pilote de l'humain d'indice donné ; défaut : l'<see cref="AiDriver"/> des adversaires.</param>
/// <param name="RaceLaps">Tours de la course du directeur ; 0 : partie libre, sans classement.</param>
/// <param name="ComposeNetwork">Les sessions reçoivent les conditions réseau : prédiction des voitures distantes, historique et rollback du joueur ; le serveur a sa propre piste.</param>
/// <param name="Wet">Pluie de 50 mm/h sur la piste (la météo des scénarios de pluie) : l'eau existe, chez le serveur et chez chaque client.</param>
/// <param name="HumanPace">Allure (part de la vitesse limite) du pilote par défaut de l'humain d'indice donné ; défaut : celle des adversaires.</param>
/// <param name="Rubber">Le circuit a une grille de gomme (refusé sinon), au niveau 0 au départ : toute la gomme relevée a été déposée par les voitures.</param>
public sealed record NetworkRigSetup(string? StageId, string VehicleId, int Hz, int AiCount, int HumanCount, NetworkConditions Conditions,
    double[] ClientDriftPpm, Func<int, VehicleSpawn>? HumanSpawn = null, Func<int, IDriverCommandSource>? HumanDriver = null, bool ComposeNetwork = false, int RaceLaps = 0,
    bool Wet = false, bool Rubber = false, Func<int, float>? HumanPace = null);

/// <summary>Un participant du banc : son horloge propre, sa connexion, ses pas et les octets alloués par ses pas après la mise en température.</summary>
public class RigParticipant(ManualClock clock, IRaceConnection connection)
{
    public ManualClock Clock { get; } = clock;
    public IRaceConnection Connection { get; } = connection;
    public long Steps { get; internal set; }
    /// <summary>Octets alloués par les pas faits après <see cref="NetworkRig.WarmUpSeconds"/> de temps vrai.</summary>
    public long AllocatedBytes { get; internal set; }
    public long Dropped => Connection.Dropped;
}

/// <summary>Un humain du banc : sa session en mode distant, son pas local et le relevé de ce qu'il reçoit des autres humains.</summary>
public sealed class RigClient(ManualClock clock, RigConnection connection, ClockedConnection clocked, ParticipantId id, PhysicsSession session, double driftPpm)
    : RigParticipant(clock, clocked)
{
    public ParticipantId Id { get; } = id;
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
    public void OnRaceEvent(in RaceEventMessage message) => _sink!.OnRaceEvent(in message);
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

/// <summary>
/// Banc d'une course en réseau simulé (contrat-transport.md, section 4) : un serveur autonome et des humains en mode distant, chacun sur son
/// horloge, avancés par événements sur un temps vrai. Le serveur fait son pas k à <c>k × période</c> ; le client i à la période divisée par
/// <c>(1 + dérive) × (1 + cadence)</c>. À égalité de temps : le serveur, puis les clients par identifiant croissant.
/// </summary>
public sealed class NetworkRig : IDisposable
{
    /// <summary>Les octets alloués ne sont comptés qu'après ce temps vrai.</summary>
    public const double WarmUpSeconds = 5;
    private const float OpponentPace = .8f;

    private readonly SimulatedNetwork _network;
    private readonly RaceServer _server;
    private readonly List<RigClient> _clients = [];
    private readonly double _period;
    private double _serverNext;
    private double _now;
    private readonly Func<int, double, IDriverCommandSource?, byte[]?, RigClient> _makeClient;
    private readonly Func<float, VehicleSpawn> _poseAtRelative;
    private readonly float _lapMeters;

    public NetworkRig(NetworkRigSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        if (setup.HumanCount < 1 || setup.ClientDriftPpm.Length < setup.HumanCount) throw new ArgumentException("Une dérive par humain.", nameof(setup));
        _period = 1e6 / setup.Hz;
        Setup = setup;
        SimulationRate rate = new(setup.Hz);
        string root = RepositoryRoot();
        VehicleConfiguration configuration = HarnessLoader.LoadConfiguration(HarnessLoader.VehicleManifest(Path.Combine(root, "content", "vehicles"), setup.VehicleId));
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        StageSetup stage = setup.StageId switch
        {
            "oval" => SyntheticStage.Oval(),
            null => SyntheticStage.Build([SyntheticStage.Segment.Straight(4000f)], loop: false, SurfaceMaterialId.Asphalt, halfWidth: 800f),
            var id => HarnessLoader.LoadStage(Path.Combine(root, "content", "stages"), id),
        };
        if (setup.Wet) stage = stage.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), InitialTrackWater.FromWeather, null);
        Stage = stage;
        DriverCapability capability = AiDriverScenarios.CapabilityOf(setup.VehicleId, in specs);
        DrivableCorridor corridor = new(stage);
        RacingLine line = RacingLine.Constant(corridor, 0f);
        IDriverCommandSource NewDriver(float pace = OpponentPace) => new AiDriver(in specs, line, capability, pace);

        // Voitures réparties sur le tour, les humains d'abord ; l'humain 0 part du départ de la spéciale.
        VehicleSpawn start = stage.GetSpawn(in specs, out _);
        float lap = corridor.LengthMeters;
        float startStation = stage.Course.Road.Project(new Vector2(start.PositionMeters.X, start.PositionMeters.Y)).Station;
        int cars = setup.AiCount + setup.HumanCount;
        VehicleSpawn Grid(int index)
        {
            float relative = (startStation - corridor.FirstStation + index * lap / cars) % lap;
            if (relative < 0f) relative += lap;
            return AdversairesScenarios.RoadPose(stage, start, corridor.FirstStation + relative, 0f);
        }

        _network = new SimulatedNetwork(setup.Conditions, setup.Hz);
        ManualClock serverClock = new();
        IRaceConnection serverLink = _network.Server(serverClock);
        OpponentRequest[] opponents = new OpponentRequest[setup.AiCount];
        for (int i = 0; i < opponents.Length; i++) opponents[i] = new OpponentRequest(configuration, specs, Grid(setup.HumanCount + i), null);
        TireStartConditions tires = new(stage.Weather.Evaluate(0).AirTemperatureC, stage.TireBlanketC, stage.TireBlanketC);
        // En mode réseau le serveur a sa propre piste : l'eau qu'il avance et la gomme de départ de la session.
        // La gomme part du niveau 0 : tout ce qu'une mesure en relève a été déposé par les voitures.
        const float rubberLevel = 0f;
        if (setup.Rubber && stage.RubberBaseline is null) throw new ArgumentException("Ce circuit n'a pas de grille de gomme.", nameof(setup));
        ServerTrack? track = null;
        if (setup.ComposeNetwork)
        {
            RubberGrid? baseline = stage.RubberBaseline?.Clone();
            baseline?.Scale(rubberLevel);
            TrackRubberState? serverRubber = baseline is not null ? new TrackRubberState(stage.Course.Road, baseline, stage.RubberSettings) : null;
            TrackWaterState? serverWater = stage.CreateWater();
            if (serverRubber is not null || serverWater is not null) track = new ServerTrack(serverWater, serverRubber, setup.Hz);
        }
        RaceCompositionContext context = new(rate, stage, track?.Rubber, track?.Water, tires, DamageMode.Off, opponents, _ => NewDriver(), null, 0, RaceLaps: setup.RaceLaps);
        RaceDirector director = LocalRaceComposer.ComposeDirector(context);
        director.SerializeStandings = true;
        _server = new RaceServer(serverLink, LocalRaceComposer.ComposeAi(context, director), director);
        if (track is not null) _server.UseTrack(track);
        _server.UseSessionSecrets(new SeededSessionSecrets(setup.Conditions.Seed ^ 0x5EC7E75UL));
        Server = new RigParticipant(serverClock, serverLink);

        _makeClient = (h, drift, driver, token) =>
        {
            ManualClock clock = new();
            ParticipantId id = RaceServer.HumanId(h, setup.AiCount);
            // Le client est une adresse de connexion ; son participant lui est attribué par la poignée de main.
            IRaceConnection transport = _network.Connect(JoinPayloads.Address(_network.ClientCount), clock, id);
            RemoteRaceClient remote = new(transport, id, _server.SessionKey, token);
            RigConnection link = new(remote) { Rig = this };
            link.Clear();
            ClockedConnection clocked = new(link, new ClockSync(setup.Hz));
            ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, rate,
                DriverOverride: driver ?? setup.HumanDriver?.Invoke(h) ?? (setup.HumanPace is { } pace ? NewDriver(pace(h)) : NewDriver()),
                RubberLevel: rubberLevel,
                Race: _ => new RaceAttachment(clocked, null, null, setup.ComposeNetwork),
                Network: setup.ComposeNetwork ? setup.Conditions : default));
            return new RigClient(clock, link, clocked, id, composed.Session, drift) { Solver = composed.Solver, Rubber = composed.Rubber, Water = composed.Water, Remote = remote, Transport = transport };
        };
        _poseAtRelative = relative =>
        {
            relative %= lap;
            if (relative < 0f) relative += lap;
            return AdversairesScenarios.RoadPose(stage, start, corridor.FirstStation + relative, 0f);
        };
        _lapMeters = lap;
        List<VehicleSpawn> spawns = [];
        for (int h = 0; h < setup.HumanCount; h++)
        {
            _clients.Add(_makeClient(h, setup.ClientDriftPpm[h], null, null));
            spawns.Add(setup.HumanSpawn?.Invoke(h) ?? Grid(h));
        }

        // Remise à zéro sans délai ni perte : le serveur publie les IA, puis chaque client se présente et lit l'état de départ.
        _network.Bypass = true;
        foreach (RigClient client in _clients) client.Remote.Begin();
        _server.ServeHandshakes();
        foreach (RigClient client in _clients)
        {
            client.Remote.Poll();
            if (client.Remote.State != JoinState.Accepted || client.Remote.Participant != client.Id)
                throw new InvalidOperationException($"Poignée de main du client {client.Id.Value} : {client.Remote.State} {client.Remote.Refusal}.");
        }
        _server.Reset(1);
        for (int h = 0; h < _clients.Count; h++) _clients[h].Session.Reset(spawns[h]);
        _network.Bypass = false;
        _serverNext = _period;
        foreach (RigClient client in _clients) client.NextMicros = Period(client);
    }

    /// <summary>Écart derrière la ligne de départ de la place d'un client qui arrive pendant la partie libre ou la grille.</summary>
    public const float LateGridMeters = 8f;

    /// <summary>
    /// Un humain de plus se connecte pendant <see cref="RunFor"/> (contrat-participants.md, section 3) : même séquence que le constructeur (adresse, poignée de
    /// main, session), mais sans remise à zéro du serveur, et la poignée de main passe par le réseau simulé. Sans <paramref name="spawn"/>, la voiture prend sa
    /// place de grille normale (derrière la ligne) en partie libre ou sur la grille, la dernière place (la progression la plus faible) feux allumés ou en course.
    /// </summary>
    public RigClient AddClient(double driftPpm = 0, Func<VehicleSpawn>? spawn = null, IDriverCommandSource? driver = null, byte[]? previousToken = null)
    {
        int h = _clients.Count;
        RigClient client = _makeClient(h, driftPpm, driver, previousToken);
        client.Clock.NowMicros = (long)Math.Round(_now);
        _clients.Add(client);
        client.Remote.Begin();
        client.Session.AwaitTrackSnapshot();
        RacePhase phase = _server.Director.Phase;
        VehicleSpawn at = spawn?.Invoke() ?? (phase is RacePhase.Free or RacePhase.Grid
            ? _poseAtRelative(-LateGridMeters * (h - Setup.HumanCount + 1))
            : _poseAtRelative(_lapMeters / 2f + 10f + LateGridMeters * (h - Setup.HumanCount)));
        client.Session.Reset(at);
        client.JoinedAtMicros = _now;
        client.NextMicros = _now + Period(client);
        return client;
    }

    internal void DisconnectClient(RigClient client)
    {
        if (!client.Online) return;
        _network.Disconnect(client.Transport);
        client.Online = false;
    }

    /// <summary>Nouvelle adresse, même jeton : la session reprend comme à une arrivée en cours de course (poignée de main, instantané de la piste), à la dernière pose connue du serveur.</summary>
    internal void ReconnectClient(RigClient client)
    {
        if (client.Online) throw new InvalidOperationException("Le client est déjà connecté.");
        IRaceConnection transport = _network.Connect(JoinPayloads.Address(_network.ClientCount), client.Clock, client.Id);
        client.Transport = transport;
        client.Connections++;
        client.Clock.NowMicros = (long)Math.Round(_now);
        client.Remote.Rebind(transport);
        client.Clocked.Restart();
        client.Link.Clear();
        client.Session.AwaitTrackSnapshot();
        VehicleSpawn at = _server.TryGetLastState(client.Id, out CarStateMessage last)
            ? new VehicleSpawn(last.State.PositionMeters, last.State.Orientation)
            : _poseAtRelative(_lapMeters / 2f + 10f);
        client.Session.Reset(at);
        client.JoinedAtMicros = _now;
        client.TrackSyncedAfterSeconds = -1;
        client.NextMicros = _now + Period(client);
        client.Online = true;
    }

    public NetworkRigSetup Setup { get; }
    /// <summary>Le circuit du banc (avec la pluie de <see cref="NetworkRigSetup.Wet"/>).</summary>
    public StageSetup Stage { get; }
    public RigParticipant Server { get; }
    public IReadOnlyList<RigClient> Clients => _clients;
    public RaceServer RaceServer => _server;
    public SimulatedNetwork Network => _network;
    public double TrueSeconds => _now / 1e6;

    /// <summary>Appelé après chaque pas d'un client, sur le thread du banc.</summary>
    public Action<RigClient>? AfterClientStep { get; set; }

    internal RigClient? Sender(ParticipantId id)
    {
        foreach (RigClient client in _clients)
            if (client.Id == id) return client;
        return null;
    }

    private double Period(RigClient client) => _period / ((1 + client.DriftPpm * 1e-6) * (1 + client.Rate));

    public void RunFor(double trueSeconds)
    {
        double end = _now + trueSeconds * 1e6;
        while (true)
        {
            double next = _serverNext;
            RigClient? who = null;
            foreach (RigClient client in _clients)
                if (client.Online && client.NextMicros < next) { next = client.NextMicros; who = client; }
            if (next > end) break;
            _now = next;
            long micros = (long)Math.Round(next);
            bool measured = next >= WarmUpSeconds * 1e6;
            if (who is null)
            {
                Server.Clock.NowMicros = micros;
                long before = GC.GetAllocatedBytesForCurrentThread();
                _server.AdvanceStep(++Server.Steps);
                if (measured) Server.AllocatedBytes += GC.GetAllocatedBytesForCurrentThread() - before;
                _serverNext = (Server.Steps + 1) * _period;
            }
            else
            {
                who.Clock.NowMicros = micros;
                long before = GC.GetAllocatedBytesForCurrentThread();
                PublishedStep step = who.Session.Advance();
                if (measured) who.AllocatedBytes += GC.GetAllocatedBytesForCurrentThread() - before;
                who.Steps++;
                who.RemoteCars = step.OpponentCount;
                if (step.Race.Active && step.Race.Step != who.Race.Step) who.StandingsSeen++;
                who.Race = step.Race;
                if (who.JoinedAtMicros >= 0 && who.TrackSyncedAfterSeconds < 0 && who.Session.TrackSynced) who.TrackSyncedAfterSeconds = (_now - who.JoinedAtMicros) / 1e6;
                AfterClientStep?.Invoke(who);
                who.NextMicros += Period(who);
            }
        }
        _now = end;
    }

    public void Dispose()
    {
        foreach (RigClient client in _clients) client.Session.Dispose();
        _server.Dispose();
    }

    private static string RepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "RacingGame.sln"))) return directory.FullName;
        throw new DirectoryNotFoundException("RacingGame.sln introuvable au-dessus de " + AppContext.BaseDirectory);
    }
}
