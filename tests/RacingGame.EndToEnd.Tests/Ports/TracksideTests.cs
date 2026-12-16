using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.EndToEnd.Tests;

/// <summary>Sites porte:EndToEnd portés de Registres/TracksideChecks.cs (plan 127).</summary>
[Collection("Processus")]
public sealed class TracksideTests
{
    [Fact(DisplayName = "bordpiste : table de liaison (rang, parent, famille, clip, liaisons)")]
    public void TracksideBindingScenarios_Table()
    {
        TracksideBindingScenarios.Table();
    }
}
