using RacingGame.Frontend.Content;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Setup;

namespace RacingGame.Host;

public sealed partial class GameHost
{
    /// <summary>
    /// Manifeste du joueur avec son réglage de garage appliqué à la physique, avant le calcul des spécifications. Seul le joueur en a un :
    /// les adversaires et l'IA gardent l'origine ; un rejeu (qui fait foi) et une course en ligne (le serveur ne reçoit pas le réglage) aussi,
    /// avec un avertissement. Les valeurs ramenées aux bornes et les réglages ignorés sont écrits au journal.
    /// </summary>
    private static (VehiclePackageDefinition Definition, string ModelPath) ReadPlayerManifest(HostOptions options, IContentStore store,
        string vehicleDirectory, bool replay)
    {
        VehicleSetup? setup = !replay && options.Multiplayer == MultiplayerMode.None ? options.Setup : null;
        if (options.Setup is { IsOrigin: false } && setup is null)
            options.Log?.Invoke(HostLogLevel.Warning, replay ? "Réglage de garage ignoré : un rejeu fait foi." : OptionCatalog.SetupOnlineMessage);
        List<string> notes = [];
        var manifest = VehicleCatalog.ReadManifest(store, vehicleDirectory + "/vehicle.json", setup, notes);
        foreach (string note in notes) options.Log?.Invoke(HostLogLevel.Warning, note);
        return manifest;
    }
}
