using RacingGame.Host.Multiplayer;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Host.Tests.Multijoueur;

/// <summary>Plan 140, prompt 12 (contrat-verification.md, sections 1 et 2) : le client réel envoie son replay, l'hébergement vérifie les tours des humains distants.</summary>
public sealed class EnvoiReplayTests
{
    private const string Vehicle = "2024_porsche_992_gt3_r";
    private static readonly byte[] Key = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15];

    private static GameHost Create(string userData, MultiplayerMode mode, string? joinCode, int opponents) => GameHost.Create(new HostOptions
    {
        Content = new DirectoryHostContent(GameHostScenarios.FindClientRoot(), userData, HostEngine.Godot),
        VehicleId = Vehicle,
        StageId = "sebring",
        SimulatedControls = true,
        Opponents = [.. Enumerable.Repeat(Vehicle, opponents)],
        RaceLaps = mode == MultiplayerMode.Host ? 3 : 0,
        Multiplayer = mode,
        JoinCode = joinCode,
        HostKey = mode == MultiplayerMode.Host ? ConnectionCode.EncodeKey(Key) : null,
        HostBindAddress = "127.0.0.1",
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

    [Fact(DisplayName = "multijoueur : en hébergeant et en rejoignant, la session envoie son replay ; l'hébergement vérifie les tours")]
    public void Heberger_et_rejoindre_envoient_le_replay()
    {
        string dataA = NewUserData(), dataB = NewUserData();
        GameHost? hosting = null, joining = null;
        try
        {
            hosting = Create(dataA, MultiplayerMode.Host, null, opponents: 0);
            hosting.Start();
            Assert.NotNull(hosting.ComposedSession.Session.ReplayUpload);
            Assert.NotNull(hosting.ComposedSession.Session.HybridRecorder);
            HostedLocalServer hosted = Assert.IsType<HostedLocalServer>(hosting.ComposedSession.Race!.LocalServer);
            Assert.NotNull(hosted.Inner.VerificationContent);

            joining = Create(dataB, MultiplayerMode.Join, ConnectionCode.Format("127.0.0.1", hosting.HostedPort, Key), opponents: 0);
            joining.Start();
            Assert.NotNull(joining.ComposedSession.Session.ReplayUpload);
            Assert.NotNull(joining.ComposedSession.Session.HybridRecorder);
        }
        finally
        {
            joining?.Dispose();
            hosting?.Dispose();
            Clean(dataA);
            Clean(dataB);
        }
    }

    [Fact(DisplayName = "multijoueur : en solo, aucun envoi de replay et aucun enregistreur hybride sans adversaire")]
    public void Solo_sans_envoi()
    {
        string data = NewUserData();
        GameHost? solo = null;
        try
        {
            solo = Create(data, MultiplayerMode.None, null, opponents: 0);
            solo.Start();
            Assert.Null(solo.ComposedSession.Session.ReplayUpload);
            Assert.Null(solo.ComposedSession.Session.HybridRecorder);
        }
        finally
        {
            solo?.Dispose();
            Clean(data);
        }
    }
}
