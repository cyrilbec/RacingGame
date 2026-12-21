using RacingGame.Race.Protocol;
using Xunit;

namespace RacingGame.Race.Tests;

public sealed class DeterministicRandomTests
{
    [Fact]
    public void Graine_zero_donne_la_valeur_de_reference()
    {
        DeterministicRandom r = new(0);
        Assert.Equal(0xE220A8397B1DCDAFUL, r.NextUInt64());
    }

    [Fact]
    public void Graine_un_donne_la_valeur_de_reference()
    {
        DeterministicRandom r = new(1);
        Assert.Equal(0x910A2DEC89025CC1UL, r.NextUInt64());
    }

    [Fact]
    public void NextDouble_reste_dans_zero_un_exclu_et_suit_la_formule()
    {
        DeterministicRandom a = new(42), b = new(42);
        for (int i = 0; i < 10_000; i++)
        {
            double d = a.NextDouble();
            Assert.InRange(d, 0d, 1d);
            Assert.True(d < 1d);
            Assert.Equal((b.NextUInt64() >> 11) * Math.Pow(2, -53), d);
        }
    }
}
