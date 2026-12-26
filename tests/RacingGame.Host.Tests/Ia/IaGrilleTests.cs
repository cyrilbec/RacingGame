using System.Numerics;
using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Host.Tests.Ia;

/// <summary>Plan 141, prompt 06, S9 : les IA locales roulent sans fabrique ni capacité fournies, sur la ligne apprise du contenu.</summary>
public sealed class IaGrilleTests
{
    private const string Player = "2024_porsche_992_gt3_r";
    private const string Opponent = "porsche_992_gt3_cup";
    private const double Frame = 1d / 60d;

    [Fact(DisplayName = "IA : LesIaRoulent : 3 adversaires sur la ligne apprise du contenu parcourent au moins 150 m en 20 s")]
    public void LesIaRoulent()
    {
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-ia-grille-"));
        string cache = Path.Combine(userData, "ai-lines");
        Directory.CreateDirectory(userData);
        List<string> warnings = [];
        try
        {
            SteppedHost pace = new();
            HostOptions options = new()
            {
                LoopOptions = pace.LoopOptions,
                Content = new CurrentAiContent(new DirectoryHostContent(GameHostScenarios.FindClientRoot(), userData, HostEngine.Godot), userData),
                VehicleId = Player,
                StageId = "sebring",
                WindowHandle = 0,
                DriverOverride = new ScriptedDriver(Enumerable.Repeat(new DriverInputs { Brake = 1f }, 40_000)),
                Opponents = [Opponent, Opponent, Opponent],
                AiLineCacheDirectory = cache,
                Log = (level, message) => { if (level != HostLogLevel.Info) { lock (warnings) warnings.Add(message); } },
            };
            using GameHost host = GameHost.Create(options);
            host.Compose();
            using SteppedHost running = pace.Start(host);

            FrameView view = default;
            Vector3[] start = new Vector3[3];
            const int frames = 1200;
            for (int i = 0; i < frames; i++)
            {
                running.Image(Frame, ref view);
                if (i == 10) for (int k = 0; k < 3; k++) start[k] = view.Opponents[k].Body.Position;
            }
            Assert.Equal(3, view.OpponentCount);
            for (int k = 0; k < 3; k++)
            {
                float travelled = Vector3.Distance(start[k], view.Opponents[k].Body.Position);
                Console.WriteLine($"    adversaire {k} : {travelled:F0} m en 20 s");
                Assert.True(travelled >= 150f, $"adversaire {k} : {travelled:F1} m parcourus (au moins 150 m attendus)");
            }
            Assert.DoesNotContain(warnings, message => message.Contains("pas de ligne apprise"));
            Assert.False(Directory.Exists(cache), "ligne du contenu : le cache n'est pas écrit");
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>
    /// Le contenu livré, avec les fichiers d'IA de l'adversaire au cachet de la physique du jour : l'essai porte sur la composition, pas sur la fraîcheur
    /// du contenu livré, que <c>LignesApprisesTests</c> signale.
    /// </summary>
    private sealed class CurrentAiContent : HostContent
    {
        private readonly DirectoryHostContent _inner;
        private readonly Dictionary<string, string> _files = [];

        public CurrentAiContent(DirectoryHostContent inner, string directory)
        {
            _inner = inner;
            string vehicleJson = Disk($"vehicles/{Opponent}/vehicle.json");
            string signature = AiLineGenerator.ModelSignatureOf(Opponent, VehicleConfigLoader.LoadPackage(vehicleJson).Physics);
            string physics = LimitFingerprint.Physics(vehicleJson);
            string envelopePath = $"vehicles/{Opponent}/ai/slick.envelope.json", linePath = $"stages/sebring/ai/{Opponent}.line.json";
            LimitEnvelopeRecord envelope = LimitEnvelopeFile.Load(Disk(envelopePath));
            LearnedLine line = LearnedLineFile.Load(Disk(linePath));
            LimitLine limit = Assert.IsType<LimitLine>(line.Limit);
            string envelopeCopy = Path.Combine(directory, "slick.envelope.json"), lineCopy = Path.Combine(directory, "sebring.line.json");
            LimitEnvelopeFile.Save(envelopeCopy, envelope with { PhysicsHash = physics, ModelSignature = signature });
            LearnedLineFile.Save(lineCopy, line with
            {
                SourceHash = OptimalTrajectoryFile.ComputeSourceHash(vehicleJson, Disk("stages/sebring/stage.json")), ModelSignature = signature,
                Limit = limit with { PhysicsHash = physics, ModelSignature = signature }
            });
            (_files[envelopePath], _files[linePath]) = (envelopeCopy, lineCopy);
        }

        private string Disk(string path) => _inner.TryGetDiskPath(path, out string disk) ? disk : throw new FileNotFoundException(path);

        public override HostEngine Engine => _inner.Engine;
        public override string UserDataDirectory => _inner.UserDataDirectory;
        public override bool Exists(string path) => _inner.Exists(path);
        public override byte[] ReadBytes(string path) => _files.TryGetValue(path, out string? file) ? File.ReadAllBytes(file) : _inner.ReadBytes(path);
        public override IReadOnlyList<string> ListDirectories(string path) => _inner.ListDirectories(path);
        public override bool TryGetDiskPath(string path, out string diskPath)
        {
            if (!_files.TryGetValue(path, out string? file)) return _inner.TryGetDiskPath(path, out diskPath);
            diskPath = file;
            return true;
        }
    }
}
