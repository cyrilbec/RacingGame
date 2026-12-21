using System.Diagnostics;
using System.Net;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using RacingGame.Race.Udp;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.Host.Multiplayer;

/// <summary>Une partie en réseau qui n'a pas pu s'ouvrir : le texte est celui à montrer au joueur.</summary>
public sealed class NetworkSessionException(string message) : InvalidOperationException(message);

/// <summary>Ce qu'une composition réseau rend à l'hôte, en plus du <see cref="RaceAttachment"/> : port d'écoute, participant attribué et pas du serveur à l'acceptation.</summary>
internal sealed record NetworkAttachment(RaceAttachment Attachment, int Port, ParticipantId Participant, long ServerStep);

/// <summary>
/// Héberger et rejoindre (contrat-programmes.md, section 1). Hébergement : le serveur de la course écoute sur <c>bind:port</c> et avance dans le thread de la session ; le joueur local s'y
/// connecte par la boucle locale comme n'importe quel client. Rejoindre : un client UDP sur le serveur du code de connexion, sans serveur ni IA ici. Dans les deux cas la poignée
/// de main se fait à la composition (la session a besoin de son participant avant d'être construite) ; un refus ou un silence lève <see cref="NetworkSessionException"/>.
/// </summary>
internal static class NetworkSessions
{
    public const int ConnectTimeoutMilliseconds = 5000;

    // Sous Windows Sleep(1) dure 15 ms : les pompes UDP attendent 0,5 ms par la minuterie à haute résolution de la session (sans effet ailleurs).
    private static void UseHighResolutionPumps() =>
        UdpPump.IdleWaitFactory ??= () =>
        {
            CadenceTimer timer = new();
            long interval = Stopwatch.Frequency / 2000;
            long deadline = Stopwatch.GetTimestamp();
            return () => timer.WaitForNext(ref deadline, interval);
        };

    public static NetworkAttachment Host(RaceCompositionContext context, IPAddress bind, int port, byte[]? key, JoinFingerprints fingerprints, string? vehiclesDirectory)
    {
        UseHighResolutionPumps();
        UdpRaceHost? transport = null;
        UdpRaceClient? client = null;
        try
        {
            transport = new UdpRaceHost(bind, port);
            ISessionSecrets secrets = key is null ? new RandomSessionSecrets() : new FixedKeySessionSecrets(key);
            RaceServer server = LocalRaceComposer.ComposeNetworkServer(context, transport, secrets, vehiclesDirectory);
            server.UseRate(context.Rate.FrequencyHz);
            server.UseExpected(fingerprints);
            client = new UdpRaceClient("127.0.0.1", transport.Port);
            if (!client.WaitConnected(ConnectTimeoutMilliseconds)) throw new NetworkSessionException("Hébergement impossible : le joueur local ne se connecte pas au serveur.");
            RemoteRaceClient remote = new(client, ParticipantId.Local, server.SessionKey) { Fingerprints = fingerprints };
            remote.Begin();
            // Le serveur n'avance pas encore : il sert lui-même la demande du joueur local.
            Handshake(remote, server.ServeHandshakes);
            if (remote.Participant != ParticipantId.Local) throw new NetworkSessionException("Hébergement impossible : le joueur local n'est pas le premier participant.");
            ClockedConnection clocked = new(remote, new ClockSync(context.Rate.FrequencyHz));
            HostedLocalServer hosted = new(server, transport);
            RaceAttachment attachment = new(clocked, hosted, client, PredictsRemoteCars: true);
            return new NetworkAttachment(attachment, transport.Port, remote.Participant, remote.ServerStep);
        }
        catch
        {
            client?.Dispose();
            transport?.Dispose();
            throw;
        }
    }

    public static NetworkAttachment Join(RaceCompositionContext context, string connectionCode, JoinFingerprints fingerprints)
    {
        UseHighResolutionPumps();
        byte[] key = new byte[ConnectionCode.KeyBytes];
        if (!ConnectionCode.TryParse(connectionCode ?? "", out string address, out int port, key))
            throw new NetworkSessionException("Code de connexion invalide : attendu adresse:port:clé.");
        UdpRaceClient? client = null;
        try
        {
            client = new UdpRaceClient(address, port);
            if (!client.WaitConnected(ConnectTimeoutMilliseconds)) throw new NetworkSessionException($"Connexion impossible : pas de réponse de {address}:{port}.");
            RemoteRaceClient remote = new(client, ParticipantId.Local, key) { Fingerprints = fingerprints, AcceptsAnyParticipant = true };
            remote.Begin();
            Handshake(remote, null);
            ClockedConnection clocked = new(remote, new ClockSync(context.Rate.FrequencyHz));
            RaceAttachment attachment = new(clocked, null, client, PredictsRemoteCars: true, ClockRate: () => clocked.Sync.Rate);
            return new NetworkAttachment(attachment, 0, remote.Participant, remote.ServerStep);
        }
        catch
        {
            client?.Dispose();
            throw;
        }
    }

    // Attend la réponse du serveur ; <paramref name="serve"/> fait avancer le serveur local quand c'est celui du même processus.
    private static void Handshake(RemoteRaceClient remote, Action? serve)
    {
        bool answered = UdpPump.WaitUntil(() =>
        {
            serve?.Invoke();
            remote.PollKeeping();
            return remote.State is JoinState.Accepted or JoinState.Refused;
        }, ConnectTimeoutMilliseconds);
        if (!answered) throw new NetworkSessionException("Connexion impossible : le serveur ne répond pas à la demande.");
        if (remote.State == JoinState.Refused) throw new NetworkSessionException(JoinPayloads.RefusalText(remote.Refusal));
    }
}
