using RacingGame.Session;
using RacingGame.Tests.Support;

namespace RacingGame.EndToEnd.Tests;

internal static class SebringFixture
{
    public static readonly Lazy<StageSetup> Stage = new(() => HarnessLoader.LoadStage(Path.Combine(TestPaths.Content, "stages"), "sebring"));
}
