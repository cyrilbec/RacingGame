using System.Numerics;
using RacingGame.Harness;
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
                Content = new DirectoryHostContent(GameHostScenarios.FindClientRoot(), userData, HostEngine.Godot),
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
}
