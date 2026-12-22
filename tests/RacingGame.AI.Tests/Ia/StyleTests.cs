using RacingGame.AI;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Aléa, personnalité, niveau et style des IA (plan 141, prompt 04 : U1 à U4).</summary>
public sealed class StyleTests
{
    [Fact(DisplayName = "style : AiRandom donne les valeurs de référence du contrat (U1)")]
    public void U1_AiRandom_ValeursDeReference()
    {
        AiRandom a = AiRandom.For(1, 0, 0);
        Assert.Equal(0x910A2DEC89025CC1UL, a.NextULong());
        Assert.Equal(0xBEEB8DA1658EEC67UL, a.NextULong());
        Assert.Equal(0xE99FF867DBF682C9UL, AiRandom.For(1, 1, 0).NextULong());
        Assert.Equal(0x975835DE1C9756CEUL, AiRandom.For(2, 0, 0).NextULong());

        AiRandom f = AiRandom.For(1, 0, 0);
        float[] expected = [0.56656152f, 0.74578172f, 0.97100270f, 0.44435918f, 0.44426465f];
        foreach (float e in expected) Assert.InRange(f.NextFloat01(), e - 1e-7f, e + 1e-7f);

        AiRandom n = AiRandom.For(7, 3, 1);
        for (int i = 0; i < 1000; i++) Assert.InRange(n.NextNormalClamped(), -2f, 2f);
    }

    [Fact(DisplayName = "style : DriverPersonality.Draw donne les valeurs de référence et reste dans ses plages (U2)")]
    public void U2_Personnalite_ValeursDeReference()
    {
        AssertPersonality(DriverPersonality.Draw(1, 0), .0045325f, .0032373f, .0291301f, .0088872f, .4442647f);
        AssertPersonality(DriverPersonality.Draw(1, 1), .0073008f, .0016584f, .0127870f, .0141114f, .8246716f);
        Assert.Equal(new DriverPersonality(0, 0, 0, 0, .5f), DriverPersonality.Neutral);
        Assert.NotEqual(DriverPersonality.Draw(1, 2), DriverPersonality.Draw(2, 2));

        for (int slot = 0; slot < 1000; slot++)
        {
            DriverPersonality p = DriverPersonality.Draw(1, slot);
            Assert.InRange(p.PaceOffset, 0f, .008f);
            Assert.InRange(p.LapSigma, .001f, .004f);
            Assert.InRange(p.MistakeRate, 0f, .03f);
            Assert.InRange(p.WetOffset, 0f, .02f);
            Assert.InRange(p.Aggression, 0f, 1f);
        }
    }

    private static void AssertPersonality(DriverPersonality p, float pace, float sigma, float mistake, float wet, float aggression)
    {
        Assert.InRange(p.PaceOffset, pace - 1e-6f, pace + 1e-6f);
        Assert.InRange(p.LapSigma, sigma - 1e-6f, sigma + 1e-6f);
        Assert.InRange(p.MistakeRate, mistake - 1e-6f, mistake + 1e-6f);
        Assert.InRange(p.WetOffset, wet - 1e-6f, wet + 1e-6f);
        Assert.InRange(p.Aggression, aggression - 1e-6f, aggression + 1e-6f);
    }

    [Fact(DisplayName = "style : AiLevel donne les écarts et rythmes de référence (U3)")]
    public void U3_Niveau_ValeursDeReference()
    {
        Assert.Equal(.05f, AiLevel.GapOf(50), 6);
        Assert.Equal(.02f, AiLevel.GapOf(80), 6);
        Assert.Equal(0f, AiLevel.GapOf(100), 6);
        Assert.Equal(.10f, AiLevel.GapOf(-5), 6);
        Assert.Equal(0f, AiLevel.GapOf(130), 6);
        Assert.Equal(1f, AiLevel.PaceFactorFor(0f, 1f), 6);
        Assert.Equal(.95f, AiLevel.PaceFactorFor(.05f, 1f), 6);
        Assert.Equal(.5f, AiLevel.PaceFactorFor(.8f, 1f), 6);
    }

    [Fact(DisplayName = "style : DriverStyle est reproductible après Reset, neutre au niveau 100 et à 0,9 au niveau 0 (U4)")]
    public void U4_Style_Reproductible()
    {
        DriverStyle style = new(DriverPersonality.Draw(1, 3), 80, 1, 3, 1f);
        float[] first = new float[20], second = new float[20];
        style.Reset();
        for (int i = 0; i < 20; i++) first[i] = style.NextLapFactor(false);
        style.Reset();
        for (int i = 0; i < 20; i++) second[i] = style.NextLapFactor(false);
        Assert.Equal(first, second);
        Assert.Contains(first, f => f != first[0]);

        Assert.Equal(1f, new DriverStyle(DriverPersonality.Neutral, 100, 1, 0, 1f).NextLapFactor(false));
        Assert.Equal(.9f, new DriverStyle(DriverPersonality.Neutral, 0, 1, 0, 1f).NextLapFactor(false), 6);

        // Les tirages d'erreur suivent la graine et ne font pas dériver la suite des facteurs après Reset.
        DriverStyle mistakes = new(new DriverPersonality(0, 0, 1f, 0, .5f), 100, 1, 0);
        Assert.True(mistakes.NextMistake());
        Assert.False(new DriverStyle(DriverPersonality.Neutral, 100, 1, 0).NextMistake());
    }
}
