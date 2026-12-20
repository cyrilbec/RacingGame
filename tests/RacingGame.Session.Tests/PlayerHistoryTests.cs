using RacingGame.Physics.Contracts;
using RacingGame.Session.Rollback;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Plan 138, prompt 05 (contrat-rollback.md, section 2) : capacité et lisibilité des entrées de l'historique du joueur.</summary>
public sealed class PlayerHistoryTests
{
    [Theory(DisplayName = "historique : la capacité est ceil(0,5 · Hz) entrées")]
    [InlineData(400, 200)]
    [InlineData(1000, 500)]
    [InlineData(2000, 1000)]
    [InlineData(1001, 501)]
    public void CapacityIsHalfASecond(int hz, int expected) => Assert.Equal(expected, RollbackBudget.HistoryCapacity(hz));

    [Theory(DisplayName = "budget : profondeurs immédiate et maximale")]
    [InlineData(1000, 4, 350)]
    [InlineData(2000, 3, 700)]
    [InlineData(400, 4, 140)]
    public void Bounds(int hz, int immediate, int maxDepth)
    {
        Assert.Equal(immediate, RollbackBudget.ImmediateMaxSteps(hz));
        Assert.Equal(maxDepth, RollbackBudget.MaxDepthSteps(hz));
    }

    [Fact(DisplayName = "historique : une entrée est lisible tant que RecordedStep - s < Capacity - 1")]
    public void EntryIsReadableWhileInTheRing()
    {
        PlayerHistory history = new(8, 4);
        Assert.Equal(8, history.Capacity);
        Assert.Equal(0, history.RecordedStep);
        for (long s = 1; s <= 20; s++)
        {
            history.StateOf(s)[0] = (byte)s;
            history.InputsOf(s).Throttle = s;
            history.Commit(s);
            Assert.Equal(s, history.RecordedStep);
            for (long old = 1; old <= s; old++)
                Assert.Equal(s - old < history.Capacity - 1, history.IsReadable(old));
            Assert.False(history.IsReadable(s + 1));
        }
        Assert.Equal(20, history.StateOf(20)[0]);
        Assert.Equal(20f, history.InputsOf(20).Throttle);
    }

    [Fact(DisplayName = "historique : une remise à zéro oublie les entrées")]
    public void ResetForgets()
    {
        PlayerHistory history = new(8, 4);
        for (long s = 1; s <= 5; s++) history.Commit(s);
        history.Reset();
        Assert.Equal(0, history.RecordedStep);
        Assert.False(history.IsReadable(3));
        history.Commit(1);
        Assert.True(history.IsReadable(1));
        Assert.False(history.IsReadable(0));
    }

    [Fact(DisplayName = "historique : le contact en attente d'une entrée se relit tel qu'écrit")]
    public void PendingRoundTrips()
    {
        PlayerHistory history = new(8, 4);
        history.PendingOf(3) = new PendingContactState(new(1, 2, 3), new(4, 5, 6), new(7, 8, 9), true);
        history.Commit(3);
        Assert.Equal(new System.Numerics.Vector3(7, 8, 9), history.PendingOf(3).PositionShift);
        Assert.True(history.PendingOf(3).HasContact);
    }
}
