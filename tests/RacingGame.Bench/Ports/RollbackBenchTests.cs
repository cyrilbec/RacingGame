using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Bench;

/// <summary>Plan 138, prompt 07 : banc du rollback en temps réel (contrat-rollback.md, section 9).</summary>
[Collection("Horloge")]
public sealed class RollbackBenchTests
{
    [Theory(DisplayName = "RollbackBench : 8 IA, conditions de référence, 30 s, une correction étalée toutes les 0,5 s et une immédiate toutes les 2 s")]
    [InlineData(1000)]
    [InlineData(2000)]
    public void RollbackBench_Run(int hz) => Banc.Run(() => RollbackBench.Run(TestPaths.Vehicles, SebringFixture.Stage.Value, hz));
}
