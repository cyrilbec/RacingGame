using System.Runtime.InteropServices;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session.Replay;

/// <summary>
/// Replay d'un client en réseau (contrat-verification.md) : l'en-tête que le client écrit et que le serveur relit pour re-simuler le tour. Le client et le serveur calculent la même
/// signature du mode de calcul (sa seule voiture : les autres voitures viennent des états enregistrés, pas d'un solveur) et la même plateforme.
/// </summary>
public static class NetworkReplay
{
    /// <summary>Paramètre de l'en-tête qui porte la plateforme du client (identifiant d'exécution) : un autre que celui du serveur ne garantit plus l'égalité au bit.</summary>
    public const string PlatformKey = "net.platform";

    /// <summary>Plateforme de ce processus, par exemple <c>win-x64</c>.</summary>
    public static string Platform => RuntimeInformation.RuntimeIdentifier;

    /// <summary>Signature du mode de calcul d'un replay de réseau : celle de la voiture du joueur.</summary>
    public static string ModelSignature(string vehicleId, VehicleSpecs specs) =>
        PhysicsModelSignature.Build([new PhysicsModelCar(vehicleId, specs.PhysicsModel?.Revision ?? PhysicsModelRevision.Historical)]);

    /// <summary>
    /// En-tête du replay d'un client : voiture, circuit, empreintes (vides si inconnues), fréquence, conditions du circuit, signature du mode de calcul et plateforme.
    /// </summary>
    public static ReplayHeader Header(string vehicleId, string stageId, string vehicleSha256, string stageSha256, int hz, VehicleSpecs specs, StageSetup stage,
        DamageMode damage = DamageMode.Off, string liveryId = "")
    {
        ArgumentNullException.ThrowIfNull(stage);
        ReplayHeader header = new ReplayHeader
        {
            VehicleId = vehicleId, StageId = stageId, VehicleConfigSha256 = vehicleSha256, StageConfigSha256 = stageSha256, PhysicsHz = hz,
            Origin = ReplayOrigin.Player, Damage = damage, PhysicsModelSignature = ModelSignature(vehicleId, specs), LiveryId = liveryId,
        }.With(ReplayConditions.Of(stage));
        SortedDictionary<string, string> parameters = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> parameter in header.DriverParameters) parameters[parameter.Key] = parameter.Value;
        parameters[PlatformKey] = Platform;
        return header with { DriverParameters = parameters };
    }

    /// <summary>Vrai si le replay a été écrit sur la plateforme de ce processus.</summary>
    public static bool SamePlatform(ReplayHeader header) =>
        header.DriverParameters.TryGetValue(PlatformKey, out string? platform) && string.Equals(platform, Platform, StringComparison.Ordinal);
}
