using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;

namespace RacingGame.Race.Server;

/// <summary>
/// Serveur d'une partie hébergée (contrat-programmes.md, section 1) : le même serveur que <see cref="SeparateLocalServer"/>, avancé par le thread de la session, mais
/// dont le transport (UDP) sert aussi des clients distants. Le joueur de l'hôte est un client comme les autres, par le même transport : après chaque remise à zéro du
/// serveur il se présente par sa description (les autres joueurs la reçoivent du serveur). Libère le transport avec le serveur.
/// </summary>
public sealed class HostedLocalServer(RaceServer inner, IDisposable? transport = null) : SeparateLocalServer(inner)
{
    /// <summary>Connexion du joueur de l'hôte au serveur ; la description part par elle.</summary>
    public IRaceConnection? Player { get; set; }

    /// <summary>Description de la voiture du joueur de l'hôte (null : pas encore connue, rien ne part).</summary>
    public Func<CarDescription?>? DescribePlayer { get; set; }

    public override void Reset(long attempt)
    {
        base.Reset(attempt);
        if (Player is { } connection && DescribePlayer?.Invoke() is { } description)
            connection.Post(new CarDescriptionMessage(new MessageHeader(connection.Local, ParticipantId.Server, 0, 0, 0), connection.Local, description));
    }

    public override void Dispose()
    {
        base.Dispose();
        transport?.Dispose();
    }
}
