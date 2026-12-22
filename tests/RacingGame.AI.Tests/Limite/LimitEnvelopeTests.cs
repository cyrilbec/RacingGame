using RacingGame.AI.Limit;
using Xunit;

namespace RacingGame.AI.Tests.Limite;

public sealed class LimitEnvelopeTests
{
    private static readonly LimitEnvelope Envelope = LimitFixtures.Envelope();

    [Fact(DisplayName = "Enveloppe : la voiture tourne plus fort en freinant légèrement qu'à vitesse tenue")]
    public void Light_braking_turns_harder()
    {
        Assert.Equal(LimitFixtures.Lateral, Envelope.LateralLimit(30f, 0f), 3);
        Assert.Equal(1.1f * LimitFixtures.Lateral, Envelope.LateralLimit(30f, -.3f * LimitFixtures.Brake), 3);
        Assert.Equal(.4f * LimitFixtures.Lateral, Envelope.LateralLimit(30f, LimitFixtures.Drive), 3);
    }

    [Theory(DisplayName = "Enveloppe : la plage longitudinale et la limite latérale se répondent")]
    [InlineData(8f)]
    [InlineData(11f)]
    [InlineData(14f)]
    public void Range_and_limit_agree(float lateral)
    {
        Envelope.LongitudinalRange(25f, lateral, out float braking, out float drive);
        Assert.InRange(braking, -LimitFixtures.Brake, 0f);
        Assert.InRange(drive, 0f, LimitFixtures.Drive);
        Assert.Equal(lateral, Envelope.LateralLimit(25f, braking), 2);
        Assert.Equal(lateral, Envelope.LateralLimit(25f, drive), 2);
    }

    [Fact(DisplayName = "Enveloppe : plage entière en ligne droite, réduite au meilleur niveau au-delà de la limite")]
    public void Range_ends()
    {
        Envelope.LongitudinalRange(25f, 0f, out float braking, out float drive);
        Assert.Equal((-LimitFixtures.Brake, LimitFixtures.Drive), (braking, drive));
        Envelope.LongitudinalRange(25f, 100f, out braking, out drive);
        Assert.Equal(braking, drive);
        Assert.Equal(-.3f * LimitFixtures.Brake, braking, 3);
    }

    [Fact(DisplayName = "Anticipation : angle et dérive établis, impairs, proportionnels ici, tenus au-delà de la limite")]
    public void Steady_state_is_odd_and_saturates()
    {
        Envelope.SteadyState(30f, 0f, LimitFixtures.Lateral / 2f, out float steer, out float slip);
        Assert.Equal(LimitFixtures.LimitSteer / 2f, steer, 4);
        Assert.Equal(LimitFixtures.LimitSlip / 2f, slip, 4);
        Envelope.SteadyState(30f, 0f, -LimitFixtures.Lateral / 2f, out float right, out float rightSlip);
        Assert.Equal((-steer, -slip), (right, rightSlip));
        Envelope.SteadyState(30f, 0f, 100f, out steer, out _);
        Assert.Equal(LimitFixtures.LimitSteer, steer, 4);
    }

    [Fact(DisplayName = "Enveloppe : la pédale suit l'accélération demandée")]
    public void Pedal_follows()
    {
        Assert.Equal(-.5f, Envelope.Pedal(30f, -.5f * LimitFixtures.Brake), 3);
        Assert.Equal(.5f, Envelope.Pedal(30f, .5f * LimitFixtures.Drive), 3);
        Assert.Equal(1f, Envelope.Pedal(30f, 99f), 3);
    }

    [Fact(DisplayName = "Enveloppe : tables de mauvaise taille ou non finies refusées")]
    public void Bad_tables_are_refused()
    {
        Assert.Throws<ArgumentException>(() => new LimitEnvelope(LimitFixtures.Data() with { Pedal = [0f] }));
        Assert.Throws<ArgumentException>(() => new LimitEnvelope(LimitFixtures.Data() with { BrakeMps2 = [1f, float.NaN, 1f] }));
        Assert.Throws<ArgumentException>(() => new LimitEnvelope(LimitFixtures.Data() with { SpeedsMps = [10f, 10f, 20f] }));
    }

    [Fact(DisplayName = "Régulateur : la pédale lâche au-delà du glissement visé, revient quand la roue accroche, sans tomber sous son plancher")]
    public void Regulator_releases_and_reapplies()
    {
        SlipRegulator regulator = SlipRegulator.Released;
        Assert.Equal(.8f, regulator.Limit(.002f, .8f, .02f, .08f));
        float pedal = .8f;
        for (int i = 0; i < 400; i++)
        {
            float next = regulator.Limit(.002f, .8f, .3f, .08f);
            Assert.True(next <= pedal);
            pedal = next;
        }
        Assert.InRange(pedal, .2f, .3f);
        for (int i = 0; i < 400; i++) pedal = regulator.Limit(.002f, .8f, 0f, .08f);
        Assert.Equal(.8f, pedal);
        Assert.Equal(0f, regulator.Limit(.002f, 0f, 0f, .08f));
    }

    [Fact(DisplayName = "Régulateur : roue la plus glissante en ligne droite, roue extérieure en virage")]
    public void Regulator_reads_the_loaded_wheel()
    {
        Assert.Equal(.3f, SlipRegulator.Axle(.3f, .05f, 0f), 4);
        Assert.Equal(.05f, SlipRegulator.Axle(.3f, .05f, .8f), 4);
        Assert.True(SlipRegulator.Target(.08f, .9f) < SlipRegulator.Target(.08f, 0f));
    }
}
