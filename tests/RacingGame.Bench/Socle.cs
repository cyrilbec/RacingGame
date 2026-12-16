using System.Reflection;
using RacingGame.Tests.Support;
using Xunit;

[assembly: TestCaseOrderer(typeof(SeededOrder))]
[assembly: TestCollectionOrderer(typeof(SeededOrder))]
[assembly: AssemblyFixture(typeof(InvariantCultureFixture))]

namespace RacingGame.Bench;

public sealed class Socle
{
    [Fact]
    public void Le_projet_teste_son_assemblage()
    {
        string teste = "RacingGame.Harness";
        Assert.Equal(teste, Assembly.Load(teste).GetName().Name);
        Assert.Equal("RacingGame.Bench", typeof(Socle).Assembly.GetName().Name);
    }
}
