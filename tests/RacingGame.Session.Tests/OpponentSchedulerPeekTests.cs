using Xunit;

namespace RacingGame.Session.Tests;

/// <summary><see cref="OpponentScheduler.WillAdvance"/> annonce ce que rendra le <see cref="OpponentScheduler.TryAdvance"/> suivant : le monde s'en sert pour savoir
/// quel pas un pilote verra, avant de le lui demander.</summary>
public sealed class OpponentSchedulerPeekTests
{
    [Theory(DisplayName = "planification des adversaires : l'annonce d'un tick est le pas compté ensuite")]
    [InlineData(400)]
    [InlineData(1000)]
    [InlineData(2000)]
    public void Peek_matches_advance(int playerHz)
    {
        OpponentScheduler scheduler = new(playerHz, 4);
        scheduler.Schedule(1);
        scheduler.Schedule(3);
        for (int tick = 0; tick < 3000; tick++)
            for (int i = 0; i < 4; i++)
            {
                bool announced = scheduler.WillAdvance(i, out int expected);
                bool advanced = scheduler.TryAdvance(i, out int ticks);
                Assert.Equal(advanced, announced);
                if (advanced) Assert.Equal(ticks, expected);
            }
    }
}
