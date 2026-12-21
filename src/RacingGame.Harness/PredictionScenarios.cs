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

namespace RacingGame.Harness;

/// <summary>
/// Prédiction des voitures distantes (contrat-prediction.md, section 4) : une IA seule sur Sebring, 150 s à 1 000 Hz ; sa trace passe par le réseau de
/// référence vers un client dont le fantôme extrapole (M0, M1, M2) et lisse son affichage ; écart horizontal entre la pose affichée et la pose vraie.
/// </summary>
public static class PredictionScenarios
{
    public const int Hz = 1000;
    public const int Seconds = 150;
    public const int SettleSeconds = 5;
    public const string VehicleId = "2024_porsche_992_gt3_r";
    public const string StageId = "sebring";
    private const float OpponentPace = .8f;

    /// <param name="MaxMeters">Écart horizontal maximal entre la position affichée au pas n et la vraie, de 5 s à 150 s.</param>
    /// <param name="P99Meters">99e centile du même écart.</param>
    /// <param name="MaxYawDegrees">Écart de lacet maximal.</param>
    /// <param name="Checksum">Empreinte des écarts, au bit près.</param>
    public sealed record ModelResult(RemoteCarModel Model, double MaxMeters, double P99Meters, double MaxYawDegrees, int Snaps, int Samples, ulong Checksum);

    public sealed record Result(ModelResult M0, ModelResult M1, ModelResult M2, long Delivered, long Lost, double MaxSpeedMps)
    {
        public ModelResult Of(RemoteCarModel model) => model switch { RemoteCarModel.M0 => M0, RemoteCarModel.M1 => M1, _ => M2 };
    }

    private sealed class Capture : IRaceConnection
    {
        public readonly VehicleState[] States = new VehicleState[Seconds * Hz + 1];
        public readonly float[] Steer = new float[Seconds * Hz + 1];
        public readonly long[] SampleStep = new long[Seconds * Hz + 1];
        public CarDescription Description;
        public ParticipantId Local => ParticipantId.Server;
        public int LatencySteps => 1;
        public long Dropped => 0;
        public void Post(in CarDescriptionMessage message) => Description = message.Description;
        public void Post(in CarStateMessage message)
        {
            int step = (int)message.Header.EmitStep;
            if ((uint)step >= (uint)States.Length) return;
            States[step] = message.State;
            Steer[step] = message.Controls.SteerRoadWheelRad;
            SampleStep[step] = message.Header.EmitStep - message.SampleLagSteps;
        }
        public void Post(in ContactMessage message) { }
        public void Post(in TrackEffectsMessage message) { }
        public void Post(in RaceEventMessage message) { }
        public void Post(in StandingsMessage message) { }
        public void Post(in ClockMessage message) { }
        public void Post(in PayloadMessage message, ReadOnlySpan<byte> payload) { }
        public int Drain(long step, IRaceMessageSink sink) => 0;
    }

    private sealed class Sink(RemoteCarBody body) : IRaceMessageSink
    {
        public long Delivered;
        public void OnCarDescription(in CarDescriptionMessage message) { }
        public void OnCarState(in CarStateMessage message)
        {
            Delivered++;
            body.SetSample(message.Header.EmitStep - message.SampleLagSteps, message.State, 0, message.Controls.SteerRoadWheelRad);
        }
        public void OnContact(in ContactMessage message) { }
        public void OnTrackEffects(in TrackEffectsMessage message) { }
        public void OnRaceEvent(in RaceEventMessage message) { }
    }

    private static string RepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "RacingGame.sln"))) return directory.FullName;
        throw new DirectoryNotFoundException("RacingGame.sln introuvable au-dessus de " + AppContext.BaseDirectory);
    }

    private static Capture RecordTrace()
    {
        SimulationRate rate = new(Hz);
        string root = RepositoryRoot();
        VehicleConfiguration configuration = HarnessLoader.LoadConfiguration(HarnessLoader.VehicleManifest(Path.Combine(root, "content", "vehicles"), VehicleId));
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        StageSetup stage = HarnessLoader.LoadStage(Path.Combine(root, "content", "stages"), StageId);
        DriverCapability capability = AiDriverScenarios.CapabilityOf(VehicleId, in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0f);
        VehicleSpawn spawn = stage.GetSpawn(in specs, out _);
        OpponentRequest[] opponents = [new OpponentRequest(configuration, specs, spawn, null)];
        TireStartConditions tires = new(stage.Weather.Evaluate(0).AirTemperatureC, stage.TireBlanketC, stage.TireBlanketC);
        RaceCompositionContext context = new(rate, stage, null, null, tires, DamageMode.Off, opponents,
            _ => new AiDriver(in specs, line, capability, OpponentPace), null, 0);
        RaceDirector director = LocalRaceComposer.ComposeDirector(context);
        using AiWorld ai = LocalRaceComposer.ComposeAi(context, director)!;
        Capture capture = new();
        ai.Reset(1);
        ai.PostDescriptions(capture, 0);
        ai.PostStates(capture, 0);
        for (int step = 1; step <= Seconds * Hz; step++)
        {
            ai.Advance(step);
            ai.PostStates(capture, step);
        }
        return capture;
    }

    public static Result Derive() => Derive(RecordTrace());

    private static Result Derive(Capture trace)
    {
        ModelResult m0 = Replay(trace, RemoteCarModel.M0, out long delivered, out long lost, out double maxSpeed);
        ModelResult m1 = Replay(trace, RemoteCarModel.M1, out _, out _, out _);
        ModelResult m2 = Replay(trace, RemoteCarModel.M2, out _, out _, out _);
        return new Result(m0, m1, m2, delivered, lost, maxSpeed);
    }

    private static ModelResult Replay(Capture trace, RemoteCarModel model, out long delivered, out long lost, out double maxSpeed)
    {
        SimulatedNetwork network = new(NetworkConditions.Reference, Hz);
        ManualClock clock = new();
        IRaceConnection server = network.Server(clock);
        IRaceConnection client = network.Connect(ParticipantId.Local, clock);
        ModelResult result = Replay(trace, model, clock, server, client, null, out delivered, out maxSpeed);
        lost = network.Lost;
        return result;
    }

    /// <summary>Le modèle retenu rejoué par de vrais sockets UDP sur 127.0.0.1, conditions de référence, temps simulé cadencé sur l'horloge murale (150 s vraies).</summary>
    /// <param name="Delivered">États reçus par le client ; <paramref name="Lost"/> : perdus par les conditions injectées (serveur) ; <paramref name="Dropped"/>, <paramref name="Overflow"/>, <paramref name="BadSignature"/> : compteurs des deux extrémités.</param>
    public sealed record UdpResult(ModelResult Model, long Delivered, long Lost, long Dropped, long Overflow, long BadSignature);

    public static UdpResult DeriveUdp() => DeriveUdp(RemoteCarPredictor.Model);

    public static UdpResult DeriveUdp(RemoteCarModel model)
    {
        UdpBench.UseHighResolutionPumps();
        Capture trace = RecordTrace();
        using RacingGame.Race.Udp.UdpRaceHost host = new(System.Net.IPAddress.Loopback, 0, 1, NetworkConditions.Reference);
        host.UseRate(Hz);
        using RacingGame.Race.Udp.UdpRaceClient client = new("127.0.0.1", host.Port, NetworkConditions.Reference);
        client.UseRate(Hz);
        if (!client.WaitConnected(5000) || !host.WaitForPeers(1, 5000)) throw new TimeoutException("Connexion UDP du banc de prédiction.");
        RealTimePacer pacer = new();
        pacer.Start(0);
        ModelResult result = Replay(trace, model, new ManualClock(), host, client, pacer, out long delivered, out _);
        return new UdpResult(result, delivered, host.Lost, host.Dropped + client.Dropped, host.Overflow + client.Overflow, host.BadSignature + client.BadSignature);
    }

    private static ModelResult Replay(Capture trace, RemoteCarModel model, ManualClock clock, IRaceConnection server, IRaceConnection client, RealTimePacer? pacer,
        out long delivered, out double maxSpeed)
    {
        SimulationRate rate = new(Hz);
        RemoteCarBody body = new(trace.Description, rate, true, model);
        Sink sink = new(body);
        int first = SettleSeconds * Hz, count = Seconds * Hz - first + 1;
        double[] errors = new double[count];
        double maxYaw = 0, speed = 0;
        ulong checksum = 14695981039346656037UL;
        long Micros(long step) => step * 1_000_000L / Hz;
        for (int n = 1; n <= Seconds * Hz; n++)
        {
            pacer?.Wait(Micros(n));
            clock.NowMicros = Micros(n);
            // En UDP, le pas du serveur fait partir les trames dont l'heure est venue (le réseau simulé les rend à la lecture du client).
            if (pacer is not null) server.Drain(n, null!);
            client.Drain(n, sink);
            body.PredictTo(n);
            VehicleState truth = trace.States[n];
            if (n >= first)
            {
                Vector3 shown = body.DisplayReferencePositionMeters;
                double dx = shown.X - truth.PositionMeters.X, dy = shown.Y - truth.PositionMeters.Y;
                double error = Math.Sqrt(dx * dx + dy * dy);
                errors[n - first] = error;
                maxYaw = Math.Max(maxYaw, Math.Abs(YawDifferenceDegrees(body.DisplayOrientation, truth.Orientation)));
                speed = Math.Max(speed, truth.LinearVelocityMps.Length());
                checksum = (checksum ^ (ulong)BitConverter.DoubleToInt64Bits(error)) * 1099511628211UL;
            }
            CarStateMessage message = new(new MessageHeader(ParticipantId.Server, ParticipantId.Broadcast, n, 0, 0), new ParticipantId(1), truth,
                new CarControls(0, 0, 0, trace.Steer[n]), default, 0, n - trace.SampleStep[n]);
            server.Post(in message);
        }
        Array.Sort(errors);
        delivered = sink.Delivered;
        maxSpeed = speed;
        return new ModelResult(model, errors[^1], errors[(int)Math.Ceiling(errors.Length * .99) - 1], maxYaw, body.Snaps, errors.Length, checksum);
    }

    private static double YawDifferenceDegrees(Quaternion a, Quaternion b)
    {
        double ya = Math.Atan2(2 * (a.W * a.Z + a.X * a.Y), 1 - 2 * (a.Y * a.Y + a.Z * a.Z));
        double yb = Math.Atan2(2 * (b.W * b.Z + b.X * b.Y), 1 - 2 * (b.Y * b.Y + b.Z * b.Z));
        double d = ya - yb;
        while (d > Math.PI) d -= 2 * Math.PI;
        while (d < -Math.PI) d += 2 * Math.PI;
        return d * 180 / Math.PI;
    }
}
