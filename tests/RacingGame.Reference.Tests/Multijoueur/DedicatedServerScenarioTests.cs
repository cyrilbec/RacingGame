using System.Diagnostics;
using System.Text.RegularExpressions;
using RacingGame.Harness;
using RacingGame.Physics.Track;
using RacingGame.Race.Dedicated;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using RacingGame.Race.Udp;
using RacingGame.Session;
using RacingGame.Session.Replay;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>
/// Plan 140, prompt 06 (contrat-programmes.md, section 3) : le serveur dédié tourne dans son processus, sur l'ovale, avec 2 IA et 3 tours ; un client UDP headless se connecte, la course se
/// termine, il reçoit le classement final, puis la ligne « q » sur l'entrée standard (signal simulé de Ctrl+C) arrête proprement le serveur.
/// </summary>
public sealed partial class DedicatedServerScenarioTests
{
    private const string VehicleId = "porsche_992_gt3_cup";
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(120), RaceTimeout = TimeSpan.FromSeconds(400), StopTimeout = TimeSpan.FromSeconds(30);

    private sealed class Sink : IRaceMessageSink
    {
        public readonly StandingsTable Standings = new();
        public volatile bool RaceOver, Finished;
        public int StandingsSeen;
        public void OnCarDescription(in CarDescriptionMessage m) { }
        public void OnCarState(in CarStateMessage m) { }
        public void OnContact(in ContactMessage m) { }
        public void OnTrackEffects(in TrackEffectsMessage m) { }
        public void OnRaceEvent(in RaceEventMessage m) { if (m.Kind == RaceEventKind.RaceOver) RaceOver = true; }
        public void OnClock(in ClockMessage m) { }
        public void OnPayload(in PayloadMessage m, ReadOnlySpan<byte> payload)
        {
            if (m.Kind != PayloadKind.Standings) return;
            PayloadReader reader = new(payload);
            Standings.Read(ref reader);
            StandingsSeen++;
            if (Standings.Phase == RacePhase.Finished) Finished = true;
        }
    }

    [GeneratedRegex(@"^pas (\d+) \| humains (\d+) \| phase (\w+) \| retard abandonné (\d+) pas$")]
    private static partial Regex StatusLine();

    [Fact(DisplayName = "serveur dédié : ovale, 2 IA, 3 tours, un client UDP voit la fin de la course, l'entrée « q » arrête le serveur")]
    public void ProcessusClientEtArret()
    {
        string root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-dedie-"));
        string content = Path.Combine(root, "content");
        string stageDirectory = Path.Combine(content, "stages", "oval");
        string vehicleDirectory = Path.Combine(content, "vehicles", VehicleId);
        Directory.CreateDirectory(vehicleDirectory);
        SyntheticStage.WriteOval(stageDirectory, straight: 150f, radius: 60f);
        File.Copy(Path.Combine(TestPaths.Vehicles, VehicleId, "vehicle.json"), Path.Combine(vehicleDirectory, "vehicle.json"));
        string config = Path.Combine(root, "server.json");
        File.WriteAllText(config, $$"""
            { "content": "{{content.Replace('\\', '/')}}", "stage": "oval", "laps": 3, "ai": 2, "aiVehicle": "{{VehicleId}}", "hz": 1000, "port": 0,
              "maxHumans": 2, "weather": "dry", "rubber": 0, "bind": "127.0.0.1" }
            """);

        string dll = Path.Combine(AppContext.BaseDirectory, "RacingGame.Race.Dedicated.dll");
        Assert.True(File.Exists(dll), dll);
        ProcessStartInfo start = new("dotnet") { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(dll);
        start.ArgumentList.Add(config);
        using Process server = Process.Start(start)!;
        List<string> output = [];
        string? code = null;
        server.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            lock (output) output.Add(e.Data);
            if (e.Data.StartsWith("Code de connexion : ", StringComparison.Ordinal)) code = e.Data["Code de connexion : ".Length..];
        };
        server.BeginOutputReadLine();
        server.BeginErrorReadLine();
        UdpRaceClient? client = null;
        try
        {
            Assert.True(UdpPump.WaitUntil(() => code is not null || server.HasExited, (int)StartTimeout.TotalMilliseconds), "le serveur n'a pas affiché son code de connexion");
            Assert.NotNull(code);
            byte[] key = new byte[ConnectionCode.KeyBytes];
            Assert.True(ConnectionCode.TryParse(code, out _, out int port, key), code);

            StageSetup stage = LoadOval(stageDirectory);
            JoinFingerprints fingerprints = NetworkFingerprints.Build(stage, File.ReadAllBytes(Path.Combine(stageDirectory, "stage.json")), 0f,
                File.ReadAllBytes(Path.Combine(vehicleDirectory, "vehicle.json")), VehicleId);
            client = new UdpRaceClient("127.0.0.1", port);
            Assert.True(client.WaitConnected(5000), "le client ne se connecte pas");
            RemoteRaceClient remote = new(client, ParticipantId.Local, key) { Fingerprints = fingerprints, AcceptsAnyParticipant = true };
            remote.Begin();
            Sink sink = new();
            long step = 0;
            bool accepted = UdpPump.WaitUntil(() => { remote.Drain(step++, sink); return remote.State is JoinState.Accepted or JoinState.Refused; }, 10_000);
            Assert.True(accepted, "pas de réponse à la demande");
            Assert.True(remote.State == JoinState.Accepted, $"refus : {remote.Refusal}");

            bool finished = UdpPump.WaitUntil(() => { remote.Drain(step++, sink); return sink.Finished && sink.RaceOver; }, (int)RaceTimeout.TotalMilliseconds);
            Assert.True(finished, $"la course ne se termine pas ({sink.StandingsSeen} classements reçus, phase {sink.Standings.Phase})");
            Assert.True(sink.Standings.Count == 2, $"le classement final liste {sink.Standings.Count} participants, les 2 IA attendues (le client ne roule pas)");

            server.StandardInput.WriteLine("q");
            server.StandardInput.Flush();
            Assert.True(server.WaitForExit((int)StopTimeout.TotalMilliseconds), "le serveur ne s'arrête pas sur « q »");
            server.WaitForExit();
            Assert.Equal(0, server.ExitCode);

            string[] lines;
            lock (output) lines = [.. output];
            Match[] statuses = [.. lines.Select(l => StatusLine().Match(l)).Where(m => m.Success)];
            Assert.NotEmpty(statuses);
            Assert.Contains(statuses, m => m.Groups[2].Value == "1");
            Assert.Contains(statuses, m => m.Groups[3].Value is "Racing" or "Finishing" or "Finished");
            Assert.Contains("Arrêt.", lines);
            Console.WriteLine($"    serveur dédié : {statuses.Length} lignes d'état, retard abandonné {statuses[^1].Groups[4].Value} pas sur {statuses[^1].Groups[1].Value}");
        }
        finally
        {
            client?.Dispose();
            if (!server.HasExited) server.Kill(entireProcessTree: true);
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    [Fact(DisplayName = "serveur dédié : la vérification des tours est branchée sur le contenu qu'il charge, avec un circuit rechargé pour elle seule")]
    public void VerificationBranchee()
    {
        string root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-dedie-verif-"));
        string content = Path.Combine(root, "content");
        string stageDirectory = Path.Combine(content, "stages", "oval");
        string vehicleDirectory = Path.Combine(content, "vehicles", VehicleId);
        Directory.CreateDirectory(vehicleDirectory);
        try
        {
            SyntheticStage.WriteOval(stageDirectory, straight: 150f, radius: 60f);
            File.Copy(Path.Combine(TestPaths.Vehicles, VehicleId, "vehicle.json"), Path.Combine(vehicleDirectory, "vehicle.json"));
            string json = $$"""
                { "content": "{{content.Replace('\\', '/')}}", "stage": "oval", "laps": 3, "ai": 0, "hz": 1000, "port": 0, "maxHumans": 2, "weather": "dry", "rubber": 0, "bind": "127.0.0.1" }
                """;
            Assert.True(ServerConfig.TryParse(json, root, out ServerConfig config, out string error), error);
            using DedicatedServer server = DedicatedServer.Create(config);
            LapVerificationContent? verification = server.Server.VerificationContent;
            Assert.NotNull(verification);
            Assert.Equal("oval", verification.StageId);
            Assert.Equal(ReplayHash.OfFile(Path.Combine(stageDirectory, "stage.json")), verification.StageSha256);
            Assert.Equal(Path.Combine(content, "vehicles"), verification.VehiclesDirectory);
            Assert.Equal(0f, verification.RubberLevel);
            // Le circuit de la vérification est ouvert à la demande, une seule fois, et se charge depuis le dossier (aucune instance des sessions du serveur).
            StageSetup own = verification.Stage;
            Assert.Same(own, verification.Stage);
            Assert.True(own.Course.Road.Length > 100f);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    private static StageSetup LoadOval(string directory)
    {
        Stream Open(string name) => File.OpenRead(Path.Combine(directory, name));
        return StagePackage.Read(Open).Load(Open);
    }
}
