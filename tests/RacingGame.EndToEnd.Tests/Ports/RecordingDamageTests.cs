using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.EndToEnd.Tests;

/// <summary>Sites porte:EndToEnd portés de Registres/RecordingDamageChecks.cs (plan 127).</summary>
[Collection("Processus")]
public sealed class RecordingDamageTests
{
    [Fact(DisplayName = "enregistrement : hôte (essai de plus de 0,5 s écrit sous replays/, rechargé avec un verdict Exact)")]
    public void RecordingScenarios_HostWritesLap()
    {
        RecordingScenarios.HostWritesLap();
    }
}
