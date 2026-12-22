using RacingGame.Physics.Contracts;
using RacingGame.Race.Server;
using RacingGame.Session;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Plan 144, contrat-course § 4 : temps de réaction au départ, nul par défaut.</summary>
public sealed class StartGateDriverTests
{
    private sealed class Flat : IDriverCommandSource
    {
        public int Calls { get; private set; }
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            Calls++;
            return new DriverInputs { Throttle = 1f };
        }
    }

    private static DriverInputs Step(StartGateDriver driver, long number) => driver.GetCommand(new DriverStep(number, .1f), default);

    [Fact(DisplayName = "StartGateDriver : sans temps de réaction, le pilote part au premier pas après l'extinction des feux, comme avant")]
    public void Sans_reaction_le_depart_est_immediat()
    {
        RaceStartGate gate = new();
        Flat inner = new();
        StartGateDriver driver = new(inner, gate);
        Assert.Equal(0f, driver.ReactionSeconds);
        Assert.Equal(1f, Step(driver, 1).Brake);
        Assert.Equal(0, inner.Calls);
        gate.Released = true;
        Assert.Equal(1f, Step(driver, 2).Throttle);
        Assert.Equal(1, inner.Calls);
    }

    [Fact(DisplayName = "StartGateDriver : avec un temps de réaction, le frein tient jusqu'à son écoulement après l'extinction des feux ; la barrière refermée le recompte")]
    public void Avec_reaction_le_frein_tient_jusqu_a_son_ecoulement()
    {
        RaceStartGate gate = new();
        Flat inner = new();
        StartGateDriver driver = new(inner, gate, .25f);
        gate.Released = true;
        for (int i = 0; i < 3; i++) Assert.Equal(1f, Step(driver, i).Brake);
        Assert.Equal(0, inner.Calls);
        Assert.Equal(1f, Step(driver, 3).Throttle);
        gate.Released = false;
        Assert.Equal(1f, Step(driver, 4).Brake);
        gate.Released = true;
        Assert.Equal(1f, Step(driver, 5).Brake);
        driver.Reset();
        Assert.Equal(1f, Step(driver, 6).Brake);
    }

    [Fact(DisplayName = "StartGateDriver : le temps de réaction d'un emplacement est tiré de la graine, entre 0,18 et 0,45 s, plus court avec le niveau")]
    public void Le_temps_de_reaction_vient_de_la_graine()
    {
        float lowSum = 0f, highSum = 0f;
        for (int slot = 0; slot < 32; slot++)
        {
            float low = StartGateDriver.DrawReactionSeconds(7, slot, 0), high = StartGateDriver.DrawReactionSeconds(7, slot, 100);
            Assert.InRange(low, .18f, .45f);
            Assert.InRange(high, .18f, .30f + 1e-5f);
            Assert.Equal(low, StartGateDriver.DrawReactionSeconds(7, slot, 0));
            lowSum += low;
            highSum += high;
        }
        Assert.True(highSum < lowSum);
        Assert.NotEqual(StartGateDriver.DrawReactionSeconds(7, 0, 80), StartGateDriver.DrawReactionSeconds(7, 1, 80));
        Assert.NotEqual(StartGateDriver.DrawReactionSeconds(7, 3, 80), StartGateDriver.DrawReactionSeconds(8, 3, 80));
    }
}
