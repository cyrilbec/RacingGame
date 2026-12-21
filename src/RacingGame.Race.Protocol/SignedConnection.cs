namespace RacingGame.Race.Protocol;

/// <summary>
/// Extrémité de transport qui signe ses messages fiables (contrat-udp.md, section 4). Le serveur (<c>RaceServer</c>) appelle <see cref="UseKeys"/> à l'acceptation
/// d'un client, le client (<see cref="RemoteRaceClient"/>) à la réception de <c>JoinAccepted</c> ; sans appel, rien n'est signé.
/// </summary>
public interface ISignedConnection
{
    /// <summary>
    /// Pose les clés d'un pair. Côté serveur, <paramref name="participant"/> est l'adresse de connexion du pair (128 à 135) ; côté client, le participant attribué.
    /// <paramref name="token"/> est le jeton du participant, <paramref name="sessionKey"/> la clé de partie.
    /// </summary>
    void UseKeys(ParticipantId participant, ReadOnlySpan<byte> token, ReadOnlySpan<byte> sessionKey);
}
