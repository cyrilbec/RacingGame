using System.Security.Cryptography;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;
using RacingGame.Session;

namespace RacingGame.Race.Server;

/// <summary>
/// Empreintes d'une partie en réseau (contrat-fil.md, section 3), calculées de la même façon par l'hôte, le serveur dédié et les clients de test : solveur (révision du modèle),
/// <c>stage.json</c>, conditions de départ du circuit et <c>vehicle.json</c> du véhicule. Un fichier vide ou illisible donne une empreinte nulle.
/// </summary>
public static class NetworkFingerprints
{
    public static JoinFingerprints Build(StageSetup stage, ReadOnlySpan<byte> stageJson, float rubberLevel, ReadOnlySpan<byte> vehicleJson, string vehicleId)
    {
        ArgumentNullException.ThrowIfNull(stage);
        string solver = $"m{PhysicsModelRevision.Current}|opp={PhysicsModelRevision.OpponentHz}";
        return new JoinFingerprints(WireCodec.ProtocolVersion, SolverFingerprint.Compute(solver), Hash(stageJson), ConditionsFingerprint.Compute(stage, rubberLevel), Hash(vehicleJson), vehicleId);
    }

    private static byte[] Hash(ReadOnlySpan<byte> bytes) => bytes.Length == 0 ? new byte[JoinFingerprints.HashBytes] : SHA256.HashData(bytes);
}
