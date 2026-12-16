using RacingGame.Session;
using RacingGame.Tests.Support;

namespace RacingGame.Reference.Tests;

/// <summary>Sebring, chargé au premier test qui le demande, une fois par processus de test.</summary>
internal static class SebringFixture
{
    public static readonly Lazy<StageSetup> Stage = new(() => HarnessLoader.LoadStage(Path.Combine(TestPaths.Content, "stages"), "sebring"));
}
