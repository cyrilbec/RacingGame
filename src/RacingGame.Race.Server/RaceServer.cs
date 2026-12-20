using RacingGame.Race.Protocol;

namespace RacingGame.Race.Server;

/// <summary>Racine de composition du serveur de course. Réduite à son constructeur ; le directeur et le monde des IA viennent au prompt 04.</summary>
public sealed class RaceServer
{
    public RaceServer(IRaceConnection connection)
    {
        Connection = connection ?? throw new ArgumentNullException(nameof(connection));
    }

    public IRaceConnection Connection { get; }
}
