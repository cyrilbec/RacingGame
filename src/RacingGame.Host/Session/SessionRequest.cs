using System.Text.Json;
using RacingGame.Controls;

namespace RacingGame.Host;

/// <summary>Requête de session écrite par le launcher, lue par le jeu.</summary>
public sealed record SessionRequest
{
    public const string FileName = "session-request.json";
    public const int CurrentVersion = 1;

    public int Version { get; init; } = CurrentVersion;
    public required string VehicleId { get; init; }
    public required string StageId { get; init; }
    public string? ReplayPath { get; init; }
    public float? FuelLoadKg { get; init; }
    public float? DriverMassKg { get; init; }
    /// <summary>Livrée du joueur ; absente (requête ancienne ou véhicule sans livrée) : celle par défaut du véhicule.</summary>
    public string? LiveryId { get; init; }
    public float RubberLevel { get; init; }
    public IReadOnlyList<string> Opponents { get; init; } = [];
    /// <summary>Tours de la course (0 à 50) ; 0 ou absent d'une requête ancienne = partie libre.</summary>
    public int RaceLaps { get; init; }
    /// <summary>Latence simulée du réseau de la course, en ms (0 à 300) ; absente d'une requête ancienne = 0.</summary>
    public int NetLatencyMs { get; init; }
    /// <summary>Pertes simulées des états, en pourcent (0 à 10) ; absente d'une requête ancienne = 0.</summary>
    public int NetLossPercent { get; init; }
    /// <summary>Monde des IA dans un thread à part, un lot derrière le joueur (mode réseau, latence d'au moins 2 lots) ; absent d'une requête ancienne = inactif.</summary>
    public bool AiPipeline { get; init; }
    /// <summary>Niveau des IA adverses, de 0 à 100 ; absent d'une requête ancienne = 80.</summary>
    public int AiLevel { get; init; } = 80;
    /// <summary>Mode multijoueur ; absent d'une requête ancienne = aucun.</summary>
    public MultiplayerMode Multiplayer { get; init; }
    /// <summary>Code de connexion de la partie à rejoindre (<c>adresse:port:clé</c>).</summary>
    public string? JoinCode { get; init; }
    /// <summary>Port d'écoute de la partie hébergée.</summary>
    public int HostPort { get; init; }
    /// <summary>Clé de la partie hébergée (base32, 26 caractères).</summary>
    public string? HostKey { get; init; }
    /// <summary>Fantôme du meilleur tour en contre-la-montre ; absent d'une requête ancienne = actif.</summary>
    public bool Ghost { get; init; } = true;
    public required HostConditions Conditions { get; init; }
    /// <summary>Densité des oiseaux (plan 64) ; absente d'une requête ancienne = « Normal ».</summary>
    public HostBirdDensity Birds { get; init; } = HostBirdDensity.Normal;

    public const string Argument = "--session";

    public static SessionRequest Load(string path)
    {
        if (AtomicJsonFile.IsNewerVersion(path, CurrentVersion))
            throw new InvalidDataException($"Requête de session d'une version plus récente : {path}");
        using FileStream input = File.OpenRead(path);
        try
        {
            return JsonSerializer.Deserialize(input, HostJsonContext.Default.SessionRequest)
                ?? throw new InvalidDataException($"Requête de session vide : {path}");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"Requête de session illisible : {path}", e);
        }
    }

    public static SessionRequest LoadLast(HostContent content)
    {
        string path = Path.Combine(content.UserDataDirectory, FileName);
        if (File.Exists(path))
        {
            try { return Load(path); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { }
        }

        return OptionCatalog.Open(content).BuildRequest();
    }

    public void Save(string path)
    {
        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (directory is not null) Directory.CreateDirectory(directory);
        AtomicJsonFile.Write(path, null, output => JsonSerializer.Serialize(output, this, HostJsonContext.Default.SessionRequest));
    }

    public HostOptions ApplyTo(HostOptions options) => options with
    {
        VehicleId = VehicleId,
        StageId = StageId,
        ReplayPath = ReplayPath,
        FuelLoadKg = FuelLoadKg,
        DriverMassKg = DriverMassKg,
        LiveryId = LiveryId,
        RubberLevel = RubberLevel,
        Opponents = Opponents,
        RaceLaps = RaceLaps,
        NetLatencyMs = NetLatencyMs,
        NetLossPercent = NetLossPercent,
        AiPipeline = AiPipeline,
        AiLevel = AiLevel,
        Multiplayer = Multiplayer,
        JoinCode = JoinCode,
        HostPort = HostPort,
        HostKey = HostKey,
        Ghost = Ghost,
        Conditions = Conditions,
        Birds = Birds,
    };

    /// <summary>Cherche <c>--session &lt;chemin&gt;</c> dans les arguments utilisateur.</summary>
    public static bool TryFromCommandLine(IReadOnlyList<string> args, out string? path)
    {
        path = null;
        for (int i = 0; i < args.Count; i++)
        {
            if (args[i] != Argument) continue;
            if (i + 1 >= args.Count || args[i + 1].Length == 0) return false;
            path = args[i + 1];
            return true;
        }

        return false;
    }
}
