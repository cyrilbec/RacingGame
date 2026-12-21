using RacingGame.Host.Multiplayer;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Host.Tests.Multijoueur;

/// <summary>
/// Plan 140, prompt 04 (contrat-programmes.md, section 1) : deux hôtes sans rendu dans le même processus, l'un héberge, l'autre rejoint par le code de connexion,
/// sur la boucle locale (127.0.0.1) et en temps réel.
/// </summary>
public sealed class HebergerRejoindreTests
{
    private const string Vehicle = "2024_porsche_992_gt3_r";
    private static readonly byte[] Key = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15];

    private static GameHost Create(string userData, MultiplayerMode mode, string? joinCode, string? hostKey, int opponents) => GameHost.Create(new HostOptions
    {
        Content = new DirectoryHostContent(GameHostScenarios.FindClientRoot(), userData, HostEngine.Godot),
        VehicleId = Vehicle,
        StageId = "sebring",
        SimulatedControls = true,
        Opponents = [.. Enumerable.Repeat(Vehicle, opponents)],
        RaceLaps = mode == MultiplayerMode.Host ? 3 : 0,
        Multiplayer = mode,
        JoinCode = joinCode,
        HostKey = hostKey,
        HostBindAddress = "127.0.0.1",
        Log = (level, message) => { if (level == HostLogLevel.Error) Console.Error.WriteLine("host : " + message); },
    });

    private static string NewUserData()
    {
        string path = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-mp-"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void Clean(string path)
    {
        try { Directory.Delete(path, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    [Fact(DisplayName = "multijoueur : un hôte héberge, l'autre rejoint, tous voient les deux humains et les 2 IA, cadence du client dans ±0,5 %")]
    public void Deux_hotes_voient_les_quatre_voitures()
    {
        string dataA = NewUserData(), dataB = NewUserData();
        GameHost? hosting = null, joining = null;
        try
        {
            hosting = Create(dataA, MultiplayerMode.Host, null, ConnectionCode.EncodeKey(Key), opponents: 2);
            hosting.Start();
            Assert.True(hosting.HostedPort > 0, "port d'écoute attribué");
            string code = ConnectionCode.Format("127.0.0.1", hosting.HostedPort, Key);
            joining = Create(dataB, MultiplayerMode.Join, code, null, opponents: 0);
            joining.Start();

            FrameView hostView = default, joinView = default;
            double minScale = double.MaxValue, maxScale = double.MinValue;
            int hostSeen = 0, joinSeen = 0;
            const double Step = 1d / 60d;
            // 20 s d'images à ~60 Hz : l'attente est celle de la pompe UDP (adaptateur), jamais satisfaite.
            RacingGame.Race.Udp.UdpPump.WaitUntil(() =>
            {
                hosting.Tick(Step, ref hostView);
                joining.Tick(Step, ref joinView);
                double scale = joining.LoopTimeScale;
                minScale = Math.Min(minScale, scale);
                maxScale = Math.Max(maxScale, scale);
                hostSeen = Math.Max(hostSeen, hosting.LatestStep.OpponentCount);
                joinSeen = Math.Max(joinSeen, joining.LatestStep.OpponentCount);
                return false;
            }, 20_000);
            Console.Error.WriteLine("TimeScale du client qui rejoint : min " + minScale.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)
                + ", max " + maxScale.ToString("F6", System.Globalization.CultureInfo.InvariantCulture) + " ; voitures vues : hôte " + hostSeen + ", client " + joinSeen);
            Assert.True(hostSeen == 3, $"l'hôte voit {hostSeen} autres voitures (attendu 3 : l'humain distant et 2 IA)");
            Assert.True(joinSeen == 3, $"le client voit {joinSeen} autres voitures (attendu 3 : l'hôte et 2 IA)");
            Assert.InRange(minScale, 0.995, 1.005);
            Assert.InRange(maxScale, 0.995, 1.005);
        }
        finally
        {
            joining?.Dispose();
            hosting?.Dispose();
            Clean(dataA);
            Clean(dataB);
        }
    }

    [Fact(DisplayName = "multijoueur : une clé fausse est refusée avec sa raison, sans session")]
    public void Une_cle_fausse_est_refusee()
    {
        string dataA = NewUserData(), dataB = NewUserData();
        GameHost? hosting = null, joining = null;
        try
        {
            hosting = Create(dataA, MultiplayerMode.Host, null, ConnectionCode.EncodeKey(Key), opponents: 0);
            hosting.Start();
            byte[] wrong = [.. Key];
            wrong[0] ^= 1;
            joining = Create(dataB, MultiplayerMode.Join, ConnectionCode.Format("127.0.0.1", hosting.HostedPort, wrong), null, opponents: 0);
            NetworkSessionException refused = Assert.Throws<NetworkSessionException>(() => joining.Start());
            Assert.Equal(JoinPayloads.RefusalText(JoinRefusal.BadKey), refused.Message);
            Assert.True(joining.Events.TryDequeueEvent(out HostEvent notice) && notice.Kind == (int)HostEventKind.Notice, "le refus est aussi une notification de l'hôte");
        }
        finally
        {
            joining?.Dispose();
            hosting?.Dispose();
            Clean(dataA);
            Clean(dataB);
        }
    }
}
