namespace RacingGame.Host;

/// <summary>Requête de session écrite par le launcher, lue par le jeu (contrat-session.md).</summary>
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
    public float RubberLevel { get; init; }
    public IReadOnlyList<string> Opponents { get; init; } = [];
    public required HostConditions Conditions { get; init; }

    public static SessionRequest Load(string path) => throw new NotImplementedException();
    public static SessionRequest LoadLast(HostContent content) => throw new NotImplementedException();
    public void Save(string path) => throw new NotImplementedException();
    public HostOptions ApplyTo(HostOptions options) => throw new NotImplementedException();
    public static bool TryFromCommandLine(IReadOnlyList<string> args, out string? path) => throw new NotImplementedException();
}
