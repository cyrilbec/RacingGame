using System.Net;
using System.Numerics;
using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using RacingGame.Race.Udp;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Race.Dedicated;

/// <summary>Le serveur composé : transport UDP, serveur de la course et clé de partie. Libérer avec <see cref="Dispose"/>.</summary>
public sealed class DedicatedServer : IDisposable
{
    /// <summary>Conditions de pluie du préréglage « constant » : celles des bancs réseau (50 mm/h).</summary>
    private const float RainMillimetersPerHour = 50f;

    private readonly UdpRaceHost _transport;

    private DedicatedServer(ServerConfig config, UdpRaceHost transport, RaceServer server, byte[] key)
    {
        Config = config;
        _transport = transport;
        Server = server;
        Key = key;
    }

    public ServerConfig Config { get; }
    public RaceServer Server { get; }
    public byte[] Key { get; }

    /// <summary>Port d'écoute réel (celui du fichier, ou celui que le système a choisi pour 0).</summary>
    public int Port => _transport.Port;

    /// <summary>Clients connectés en ce moment.</summary>
    public int Humans => _transport.PeerCount;

    /// <summary>Charge le contenu, mesure la capacité des IA et compose le serveur (contrat-programmes.md, section 3).</summary>
    public static DedicatedServer Create(ServerConfig config, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        string stageDirectory = Path.Combine(config.Content, "stages", config.Stage);
        string vehiclesDirectory = Path.Combine(config.Content, "vehicles");
        StageSetup stage = LoadStage(stageDirectory);
        if (config.Weather != WeatherPreset.Dry)
            stage = stage.WithConditions(WeatherPresets.Create(config.Weather, RainMillimetersPerHour, 0, 1), InitialTrackWater.FromWeather, null);

        SimulationRate rate = new(config.Hz);
        OpponentRequest[] opponents = [];
        Func<int, IDriverCommandSource>? driverFactory = null;
        if (config.Ai > 0)
        {
            VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(Path.Combine(vehiclesDirectory, config.AiVehicle, "vehicle.json")).Physics;
            VehicleSpecs specs = configuration.ToVehicleSpecs();
            log?.Invoke($"Résolution des lignes de {config.AiVehicle}...");
            AiLineSource lines = new(relative => { string path = Path.Combine(config.Content, relative); return File.Exists(path) ? path : null; }, config.AiCache ?? AiLineSource.DefaultCacheDirectory, log);
            driverFactory = new AiRoster(lines, config.AiLevel, config.AiSeed).Factory(stage, config.Stage, [.. Enumerable.Repeat(new AiRosterCar(config.AiVehicle, specs, configuration), config.Ai)]);
            // Les IA partent derrière la pose de départ de la spéciale ; les humains arrivent à celle-ci.
            VehicleSpawn start = stage.GetSpawn(in specs, out _);
            VehicleSpawn[] grid = GridSpawns.Behind(stage, start, config.Ai);
            opponents = new OpponentRequest[config.Ai];
            for (int i = 0; i < opponents.Length; i++) opponents[i] = new OpponentRequest(configuration, specs, grid[i], null);
        }

        RubberGrid? baseline = stage.RubberBaseline?.Clone();
        baseline?.Scale(config.Rubber);
        TrackRubberState? rubber = baseline is not null ? new TrackRubberState(stage.Course.Road, baseline, stage.RubberSettings) : null;
        TireStartConditions tires = new(stage.Weather.Evaluate(0).AirTemperatureC, stage.TireBlanketC, stage.TireBlanketC);
        RaceCompositionContext context = new(rate, stage, rubber, null, tires, DamageMode.Off, opponents, driverFactory, null, 0, RaceLaps: config.Laps);

        byte[] key = config.Key ?? NewKey();
        UdpRaceHost? transport = null;
        try
        {
            transport = new UdpRaceHost(config.Bind, config.Port, config.MaxHumans);
            RaceServer server = LocalRaceComposer.ComposeNetworkServer(context, transport, new FixedKeySessionSecrets(key), vehiclesDirectory);
            server.UseRate(config.Hz);
            string stageJson = Path.Combine(stageDirectory, "stage.json");
            server.UseExpected(NetworkFingerprints.Build(stage, File.ReadAllBytes(stageJson), config.Rubber, [], ""));
            // Les tours sont vérifiés par re-simulation du replay de chaque humain (contrat-verification.md) : dans un thread de fond, sur un circuit rechargé pour elle seule.
            server.UseVerification(new LapVerificationContent(() => LoadStage(stageDirectory), config.Stage, ReplayHash.OfFile(stageJson), vehiclesDirectory, config.Rubber));
            return new DedicatedServer(config, transport, server, key);
        }
        catch
        {
            transport?.Dispose();
            throw;
        }
    }

    // Un circuit chargé depuis le dossier du contenu : un objet neuf à chaque appel, jamais partagé entre le serveur et la vérification.
    private static StageSetup LoadStage(string stageDirectory)
    {
        Stream Open(string name) => File.OpenRead(Path.Combine(stageDirectory, name));
        return StagePackage.Read(Open).Load(Open);
    }

    /// <summary>Code de connexion à donner aux joueurs : adresse de cette machine, port d'écoute et clé de partie.</summary>
    public string ConnectionCode => RacingGame.Race.Protocol.ConnectionCode.Format(LocalAddress.Find(), Port, Key);

    public void Dispose()
    {
        Server.Dispose();
        _transport.Dispose();
    }

    // Même source que la clé de partie de l'hôte : octets aléatoires du système.
    private static byte[] NewKey()
    {
        byte[] key = new byte[RacingGame.Race.Protocol.ConnectionCode.KeyBytes];
        new RandomSessionSecrets().Fill(key);
        return key;
    }
}
