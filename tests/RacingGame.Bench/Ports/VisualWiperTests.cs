using Xunit;

namespace RacingGame.Bench;

/// <summary>Site porte:Bench porté de Registres/VisualWiperChecks.cs (plan 127).</summary>
[Collection("Horloge")]
public sealed class VisualWiperTests
{
    [Fact(DisplayName = "pare-brise simulé : budget : durée")]
    public void CostBench_Windscreen() => Banc.Run(CostBench.Windscreen);
}
