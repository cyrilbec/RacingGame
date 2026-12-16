using System.Reflection;
using RacingGame.Tests.Support;
using Xunit;

[assembly: TestCaseOrderer(typeof(SeededOrder))]
[assembly: TestCollectionOrderer(typeof(SeededOrder))]
[assembly: AssemblyFixture(typeof(InvariantCultureFixture))]

namespace RacingGame.ForceFeedback.Tests;

/// <summary>Collection des tests qui mesurent des allocations : jamais en parallèle avec un autre test.</summary>
[CollectionDefinition("Allocations", DisableParallelization = true)]
public sealed class AllocationsCollection;

[Collection("Allocations")]
public sealed class Socle
{
    private static readonly string[] Attendus =
    [
        "RacingGame.Physics", "RacingGame.Session", "RacingGame.AI", "RacingGame.ForceFeedback", "RacingGame.Controls",
        "RacingGame.Audio", "RacingGame.Frontend", "RacingGame.Host", "RacingGame.Host.Contract", "RacingGame.Analyzers",
    ];

    [Fact]
    public void Le_projet_teste_son_assemblage()
    {
        string teste = "RacingGame.ForceFeedback";
        Assert.Contains(teste, Attendus);
        Assert.Equal(teste, Assembly.Load(teste).GetName().Name);
        Assert.Equal("RacingGame.ForceFeedback.Tests", typeof(Socle).Assembly.GetName().Name);
    }
}
