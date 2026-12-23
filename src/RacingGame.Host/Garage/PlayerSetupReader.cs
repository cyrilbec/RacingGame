using RacingGame.Frontend.Content;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Setup;
using RacingGame.Session.Replay;

namespace RacingGame.Host;

/// <summary>
/// Manifeste du joueur avec son réglage de garage appliqué à la physique, avant le calcul des spécifications. Seul le joueur en a un :
/// les adversaires et l'IA gardent l'origine ; une course en ligne aussi (le serveur ne reçoit pas le réglage), avec un avertissement.
/// Un rejeu applique le réglage enregistré dans son en-tête, jamais celui des options. Les valeurs ramenées aux bornes et les réglages ignorés sont écrits au journal.
/// </summary>
internal static class PlayerSetupReader
{
    /// <summary>Manifeste du joueur : réglage appliqué, avertissements écrits au journal des options.</summary>
    public static (VehiclePackageDefinition Definition, string ModelPath) ReadManifest(HostOptions options, IContentStore store,
        string vehicleDirectory, ReplayHeader? replay)
    {
        VehicleSetup? setup = Setup(options, replay);
        if (options.Setup is { IsOrigin: false } && setup is null)
            options.Log?.Invoke(HostLogLevel.Warning, OptionCatalog.SetupOnlineMessage);
        List<string> notes = [];
        var manifest = VehicleCatalog.ReadManifest(store, vehicleDirectory + "/vehicle.json", setup, notes);
        foreach (string note in notes) options.Log?.Invoke(HostLogLevel.Warning, note);
        return manifest;
    }

    /// <summary>Réglage du joueur : celui de l'en-tête en rejeu, celui des options hors ligne, aucun en ligne.</summary>
    public static VehicleSetup? Setup(HostOptions options, ReplayHeader? replay) => replay is not null ? SetupReplayCodec.Read(replay)
        : options.Multiplayer == MultiplayerMode.None ? options.Setup : null;
}
