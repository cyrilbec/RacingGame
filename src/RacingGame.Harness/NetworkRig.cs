using System.Diagnostics;
using System.Net;
using System.Numerics;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using RacingGame.Race.Udp;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Race;
using RacingGame.Session.Replay;

namespace RacingGame.Harness;

/// <summary>Compteurs cumulés des extrémités UDP d'un banc : trames non envoyées, trames reçues perdues faute de place, signatures fausses, trames mal formées, états perdus par les conditions injectées.</summary>
public sealed record RigUdpCounters(long Dropped, long Overflow, long BadSignature, long Malformed, long Lost);

/// <summary>Transport du banc : le réseau simulé en mémoire, ou de vrais sockets UDP sur la boucle locale (127.0.0.1) avec les mêmes conditions injectées (contrat-udp.md, section 6).</summary>
public enum RigTransport { Simulated = 0, Udp = 1 }

/// <param name="StageId">« oval » : l'ovale synthétique ; sinon un circuit de <c>content/stages</c> ; null : un terrain plat d'asphalte (ligne droite de 4 km, 1,6 km de large).</param>
/// <param name="ClientDriftPpm">Dérive de l'horloge de chaque client en ppm, une par humain ; positive = le client va plus vite.</param>
/// <param name="HumanSpawn">Position de départ de l'humain d'indice donné ; défaut : voitures réparties sur le tour, humains d'abord.</param>
/// <param name="HumanDriver">Pilote de l'humain d'indice donné ; défaut : l'<see cref="AiDriver"/> des adversaires.</param>
/// <param name="RaceLaps">Tours de la course du directeur ; 0 : partie libre, sans classement.</param>
/// <param name="ComposeNetwork">Les sessions reçoivent les conditions réseau : prédiction des voitures distantes, historique et rollback du joueur ; le serveur a sa propre piste.</param>
/// <param name="Wet">Pluie de 50 mm/h sur la piste (la météo des scénarios de pluie) : l'eau existe, chez le serveur et chez chaque client.</param>
/// <param name="HumanPace">Allure (part de la vitesse limite) du pilote par défaut de l'humain d'indice donné ; défaut : celle des adversaires.</param>
/// <param name="Rubber">Le circuit a une grille de gomme (refusé sinon), au niveau 0 au départ : toute la gomme relevée a été déposée par les voitures.</param>
/// <param name="Transport">Réseau simulé (défaut) ou UDP sur 127.0.0.1 : en UDP, le temps simulé est cadencé sur l'horloge murale (<see cref="NetworkRig.PaceSpeed"/>).</param>
/// <param name="AiDriver">Fabrique des pilotes des IA du banc (indice d'adversaire, de 0 à <c>AiCount - 1</c>) ; nulle : les pilotes d'allure fixe de toujours. Sert à poser la grille d'<c>AiRoster</c> (plan 142, contrat-scenarios.md, C3).</param>
/// <param name="VerifyLaps">Vérification des tours (plan 140, prompt 07) : le serveur re-simule le replay de chaque client, qui l'envoie après son arrivée ; exige des tours (<paramref name="RaceLaps"/>).</param>
public sealed record NetworkRigSetup(string? StageId, string VehicleId, int Hz, int AiCount, int HumanCount, NetworkConditions Conditions,
    double[] ClientDriftPpm, Func<int, VehicleSpawn>? HumanSpawn = null, Func<int, IDriverCommandSource>? HumanDriver = null, bool ComposeNetwork = false, int RaceLaps = 0,
    bool Wet = false, bool Rubber = false, Func<int, float>? HumanPace = null, RigTransport Transport = RigTransport.Simulated, bool VerifyLaps = false,
    Func<int, IDriverCommandSource>? AiDriver = null);

/// <summary>
/// Banc d'une course en réseau simulé (contrat-transport.md, section 4) : un serveur autonome et des humains en mode distant, chacun sur son
/// horloge, avancés par événements sur un temps vrai. Le serveur fait son pas k à <c>k × période</c> ; le client i à la période divisée par
/// <c>(1 + dérive) × (1 + cadence)</c>. À égalité de temps : le serveur, puis les clients par identifiant croissant.
/// </summary>
public sealed class NetworkRig : IDisposable
{
    /// <summary>Les octets alloués ne sont comptés qu'après ce temps vrai.</summary>
    public const double WarmUpSeconds = 5;

    /// <summary>Secondes de course dont l'enregistrement du replay a ses blocs d'avance (avec <see cref="NetworkRigSetup.VerifyLaps"/>).</summary>
    public const int ReplaySeconds = 400;
    private const float OpponentPace = .8f;

    /// <summary>Millisecondes d'attente au plus de la connexion d'un client UDP.</summary>
    public const int ConnectTimeoutMs = 5000;

    private readonly SimulatedNetwork? _network;
    private readonly UdpRaceHost? _host;
    private readonly NetworkConditions? _injected;
    private readonly List<UdpRaceClient> _udpClients = [];
    private readonly List<UdpRaceClient> _retired = [];
    private readonly RealTimePacer _pacer = new();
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
        // Un circuit neuf à chaque appel : la vérification des tours en ouvre un à elle (elle ne partage aucun objet avec les sessions du banc).
        StageSetup NewStage() => setup.StageId switch
        {
            "oval" => SyntheticStage.Oval(),
            null => SyntheticStage.Build([SyntheticStage.Segment.Straight(4000f)], loop: false, SurfaceMaterialId.Asphalt, halfWidth: 800f),
            var id => HarnessLoader.LoadStage(Path.Combine(root, "content", "stages"), id),
        };
        StageSetup stage = NewStage();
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

        ManualClock serverClock = new();
        IRaceConnection serverLink;
        if (setup.Transport == RigTransport.Udp)
        {
            UdpBench.UseHighResolutionPumps();
            _injected = setup.Conditions.IsNone ? null : setup.Conditions;
            _host = new UdpRaceHost(IPAddress.Loopback, 0, SimulatedNetwork.MaxClients, _injected);
            _host.UseRate(setup.Hz);
            serverLink = _host;
        }
        else
        {
            _network = new SimulatedNetwork(setup.Conditions, setup.Hz);
            serverLink = _network.Server(serverClock);
        }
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
        RaceCompositionContext context = new(rate, stage, track?.Rubber, track?.Water, tires, DamageMode.Off, opponents, setup.AiDriver ?? (_ => NewDriver()), null, 0, RaceLaps: setup.RaceLaps);
        RaceDirector director = LocalRaceComposer.ComposeDirector(context);
        director.SerializeStandings = true;
        _server = new RaceServer(serverLink, LocalRaceComposer.ComposeAi(context, director), director);
        if (track is not null) _server.UseTrack(track);
        _server.UseSessionSecrets(new SeededSessionSecrets(setup.Conditions.Seed ^ 0x5EC7E75UL));
        string vehicleSha = ReplayHash.OfFile(HarnessLoader.VehicleManifest(Path.Combine(root, "content", "vehicles"), setup.VehicleId));
        string stageId = setup.StageId ?? "flat", stageSha = "";
        if (setup.StageId is not null and not "oval" && File.Exists(Path.Combine(root, "content", "stages", setup.StageId, "stage.json")))
            stageSha = ReplayHash.OfFile(Path.Combine(root, "content", "stages", setup.StageId, "stage.json"));
        if (setup.VerifyLaps)
        {
            if (setup.RaceLaps < 1) throw new ArgumentException("La vérification des tours demande une course à tours.", nameof(setup));
            _server.UseVerification(new LapVerificationContent(NewStage, stageId, stageSha, Path.Combine(root, "content", "vehicles"), rubberLevel));
        }
        Server = new RigParticipant(serverClock, serverLink) { Udp = _host };

        _makeClient = (h, drift, driver, token) =>
        {
            ManualClock clock = new();
            ParticipantId id = RaceServer.HumanId(h, setup.AiCount);
            // Le client est une adresse de connexion ; son participant lui est attribué par la poignée de main.
            IRaceConnection transport = NewTransport(clock, id);
            RemoteRaceClient remote = new(transport, id, _server.SessionKey, token);
            IDriverCommandSource pilot = driver ?? setup.HumanDriver?.Invoke(h) ?? (setup.HumanPace is { } pace ? NewDriver(pace(h)) : NewDriver());
            ReplayRecorder? recorder = null;
            if (setup.VerifyLaps)
            {
                // Le client enregistre ses commandes (blocs fournis d'avance, comme l'hôte) et, avec elles, les autres voitures et la piste.
                recorder = new ReplayRecorder(pilot, growOnDemand: false);
                int blocks = ReplaySeconds * setup.Hz / ReplayRecorder.BlockLength + 4;
                recorder.ReserveCap = blocks;
                recorder.Replenish(blocks);
                pilot = recorder;
            }
            RigConnection link = new(remote) { Rig = this };
            link.Clear();
            ClockedConnection clocked = new(link, new ClockSync(setup.Hz));
            ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, rate,
                DriverOverride: pilot,
                RubberLevel: rubberLevel,
                Race: _ => new RaceAttachment(clocked, null, null, setup.ComposeNetwork),
                Network: setup.ComposeNetwork ? setup.Conditions : default));
            HybridReplayRecorder? hybrid = null;
            if (recorder is not null)
            {
                hybrid = new HybridReplayRecorder();
                hybrid.Prefill(setup.Hz, 1 + setup.AiCount + setup.HumanCount, ReplaySeconds);
                composed.Session.HybridRecorder = hybrid;
                ReplayHeader header = NetworkReplay.Header(setup.VehicleId, stageId, vehicleSha, stageSha, setup.Hz, specs, stage);
                composed.Session.ConfigureReplayUpload(new ReplayUpload(recorder, hybrid, header, setup.VehicleId, vehicleSha));
            }
            return new RigClient(clock, link, clocked, id, composed.Session, drift) { Solver = composed.Solver, Rubber = composed.Rubber, Water = composed.Water, Remote = remote, Transport = transport, Recorder = recorder, Hybrid = hybrid };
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
        SetBypass(true);
        if (_host is null)
        {
            foreach (RigClient client in _clients) client.Remote.Begin();
            _server.ServeHandshakes();
        }
        else
        {
            // Les trames voyagent par de vrais sockets : une demande à la fois, pour que le serveur attribue les participants dans l'ordre des clients ;
            // on sert et on lit jusqu'à ce que le client ait sa réponse.
            foreach (RigClient client in _clients)
            {
                client.Remote.Begin();
                if (!UdpPump.WaitUntil(() =>
                {
                    _server.ServeHandshakes();
                    client.Remote.Poll();
                    return client.Remote.State is not (JoinState.Pending or JoinState.Idle);
                }, ConnectTimeoutMs)) throw new TimeoutException("Poignée de main UDP : pas de réponse en " + ConnectTimeoutMs + " ms.");
            }
        }
        foreach (RigClient client in _clients)
        {
            if (_host is null) client.Remote.Poll();
            if (client.Remote.State != JoinState.Accepted || client.Remote.Participant != client.Id)
                throw new InvalidOperationException($"Poignée de main du client {client.Id.Value} : {client.Remote.State} {client.Remote.Refusal}.");
        }
        _server.Reset(1);
        for (int h = 0; h < _clients.Count; h++) _clients[h].Session.Reset(spawns[h]);
        SetBypass(false);
        // Ce que la remise à zéro a posté (voitures des IA, descriptions) est en route : il arrive avant le premier pas.
        if (_host is not null) UdpPump.WaitUntil(() => false, 100);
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

    private IRaceConnection NewTransport(ManualClock clock, ParticipantId id)
    {
        if (_host is null) return _network!.Connect(JoinPayloads.Address(_network.ClientCount), clock, id);
        UdpRaceClient udp = new("127.0.0.1", _host.Port, _injected);
        udp.UseRate(Setup.Hz);
        if (!udp.WaitConnected(ConnectTimeoutMs))
        {
            udp.Dispose();
            throw new TimeoutException("Connexion UDP : pas d'acceptation en " + ConnectTimeoutMs + " ms.");
        }
        _udpClients.Add(udp);
        return udp;
    }

    // Remise à zéro : ni délai ni perte (réseau simulé), ni conditions injectées (UDP).
    private void SetBypass(bool value)
    {
        if (_network is not null) _network.Bypass = value;
        if (_host is null) return;
        _host.Bypass = value;
        foreach (UdpRaceClient udp in _udpClients) udp.Bypass = value;
    }

    internal void DisconnectClient(RigClient client)
    {
        if (!client.Online) return;
        // En UDP le client reste branché, muet : l'adresse que le serveur lui a donnée ne sert plus, comme en réseau simulé.
        if (client.Transport is UdpRaceClient udp) _retired.Add(udp);
        else _network!.Disconnect(client.Transport);
        client.Online = false;
    }

    /// <summary>Nouvelle adresse, même jeton : la session reprend comme à une arrivée en cours de course (poignée de main, instantané de la piste), à la dernière pose connue du serveur.</summary>
    internal void ReconnectClient(RigClient client)
    {
        if (client.Online) throw new InvalidOperationException("Le client est déjà connecté.");
        IRaceConnection transport = NewTransport(client.Clock, client.Id);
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
    /// <summary>Réseau simulé du banc ; null en UDP.</summary>
    public SimulatedNetwork? Network => _network;
    /// <summary>Extrémité UDP du serveur ; null en réseau simulé.</summary>
    public UdpRaceHost? Host => _host;
    /// <summary>Temps simulé écoulé par seconde murale en UDP (1 : temps réel).</summary>
    /// <summary>Retard maximal du banc sur l'horloge murale (ms) et reprises à zéro de la cadence, en UDP.</summary>
    public (double MaxLagMs, int Rebases) PaceLag => (_pacer.MaxLagMilliseconds, _pacer.Rebases);
    public double PaceSpeed { get => _pacer.Speed; set => _pacer.Speed = value; }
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
        _pacer.Start(_now);
        while (true)
        {
            double next = _serverNext;
            RigClient? who = null;
            foreach (RigClient client in _clients)
                if (client.Online && client.NextMicros < next) { next = client.NextMicros; who = client; }
            if (next > end) break;
            if (_host is not null) _pacer.Wait(next);
            _now = next;
            long micros = (long)Math.Round(next);
            bool measured = next >= WarmUpSeconds * 1e6;
            if (who is null)
            {
                Server.Clock.NowMicros = micros;
                long before = GC.GetAllocatedBytesForCurrentThread();
                // Un pas compte « pendant la vérification » si elle tournait déjà à son début : le pas qui la lance (prise du fichier, départ du thread) n'est pas celui qu'elle ralentit.
                int verifying = LapVerifier.Active;
                long started = Stopwatch.GetTimestamp();
                _server.AdvanceStep(++Server.Steps);
                long elapsedMicros = (Stopwatch.GetTimestamp() - started) * 1_000_000 / Stopwatch.Frequency;
                Server.MaxStepMicros = Math.Max(Server.MaxStepMicros, elapsedMicros);
                if (verifying == 0 && measured)
                {
                    Server.StepsOutsideVerification++;
                    if (elapsedMicros > _period) Server.StepsOverPeriodOutsideVerification++;
                }
                if (verifying > 0)
                {
                    Server.StepsDuringVerification++;
                    if (elapsedMicros > _period)
                    {
                        Server.StepsOverPeriodDuringVerification++;
                        if (Server.SlowSteps.Count < 64) Server.SlowSteps.Add((Server.Steps, elapsedMicros));
                    }
                }
                if (measured) Server.AllocatedBytes += GC.GetAllocatedBytesForCurrentThread() - before;
                foreach (UdpRaceClient retired in _retired) retired.Drain(Server.Steps, null!);
                _serverNext = (Server.Steps + 1) * _period;
            }
            else
            {
                who.Clock.NowMicros = micros;
                long before = GC.GetAllocatedBytesForCurrentThread();
                PublishedStep step = who.Session.Advance();
                // Le pas qui écrit le replay alloue : il est exclu du relevé.
                if (measured && who.Session.ReplayUpload?.WriteStep != step.Tick) who.AllocatedBytes += GC.GetAllocatedBytesForCurrentThread() - before;
                if (who.Hybrid is not null && who.Steps % 100 == 0)
                {
                    who.Hybrid.Replenish();
                    who.Recorder!.Replenish();
                }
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

    /// <summary>Compteurs de toutes les extrémités UDP du dernier banc libéré sur ce thread (serveur, clients, clients muets) ; null sans UDP.</summary>
    [ThreadStatic] public static RigUdpCounters? LastUdp;

    public void Dispose()
    {
        foreach (RigClient client in _clients) client.Session.Dispose();
        _server.Dispose();
        if (_host is not null)
        {
            List<UdpRaceEndpoint> all = [_host, .. _udpClients];
            LastUdp = new RigUdpCounters(all.Sum(e => e.Dropped), all.Sum(e => e.Overflow), all.Sum(e => e.BadSignature), all.Sum(e => e.Malformed), all.Sum(e => e.Lost));
        }
        foreach (UdpRaceClient udp in _udpClients) udp.Dispose();
        _host?.Dispose();
    }

    private static string RepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "RacingGame.sln"))) return directory.FullName;
        throw new DirectoryNotFoundException("RacingGame.sln introuvable au-dessus de " + AppContext.BaseDirectory);
    }
}
