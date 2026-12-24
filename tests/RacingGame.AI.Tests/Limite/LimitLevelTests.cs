using RacingGame.AI.Limit;
using Xunit;

namespace RacingGame.AI.Tests.Limite;

/// <summary>Niveau du pilote à la limite : part d'adhérence pour un écart de tour, erreur, changement de tour ; écart de tour du style.</summary>
public sealed class LimitLevelTests
{
    private static readonly float[] Seconds = [100f, 102f, 105f, 109f, 114f, 125f, 145f];

    [Theory(DisplayName = "Niveau : la part qui produit l'écart de tour demandé, bornée à 0,3 et 1")]
    [InlineData(0f, 1f)]
    [InlineData(-.1f, 1f)]
    [InlineData(.035f, .85f)]
    [InlineData(.05f, .8f)]
    [InlineData(.10f, .68f)]
    [InlineData(.5f, .3f)]
    public void Share_for_gap(float gap, float expected) => Assert.Equal(expected, LimitLevel.ShareForGap(LimitCourse.GripRows, Seconds, gap), 3);

    [Fact(DisplayName = "Niveau : erreur de virage, +6 % tant que la part reste sous 1, sinon -5 %, jamais au-dessus de 1")]
    public void Corner_error()
    {
        Assert.Equal(.954f, LimitLevel.WithError(.9f), 3);
        Assert.Equal(.9215f, LimitLevel.WithError(.97f), 3);
        for (float share = .3f; share <= 1f; share += .01f) Assert.InRange(LimitLevel.WithError(share), 0f, 1f);
        Assert.Equal(.95f, LimitLevel.WithError(1f), 3);
    }

    [Fact(DisplayName = "Niveau : la part rejoint sa nouvelle valeur à 0,05 par seconde au plus")]
    public void Share_changes_slowly()
    {
        Assert.Equal(.95f, LimitLevel.Approach(1f, .5f, 1f), 3);
        Assert.Equal(.9f, LimitLevel.Approach(.9f, .9f, 1f), 3);
        Assert.Equal(.8f, LimitLevel.Approach(.7f, .8f, 3f), 3);
        Assert.Equal(.85f, LimitLevel.Approach(.7f, .9f, 3f), 3);
        Assert.Equal(1f, LimitLevel.Approach(.98f, 1f, 1f), 3);
    }

    [Fact(DisplayName = "Style : les vingt premiers facteurs de tour d'une graine sont inchangés, l'écart de tour est celui qu'ils convertissent")]
    public void Lap_factors_are_unchanged()
    {
        // Sensibilité du plan 141 posée à la main : l'empreinte garde les tirages et la conversion, pas la constante mesurée (AiLevel.LapTimeSensitivity).
        DriverStyle style = new(DriverPersonality.Draw(7, 3), 60, 7, 3, .722f);
        uint hash = 2166136261;
        for (int i = 0; i < 20; i++) hash = (hash ^ (uint)BitConverter.SingleToInt32Bits(style.NextLapFactor(i % 3 == 0))) * 16777619;
        Assert.Equal(757859724u, hash);
        DriverStyle factors = new(DriverPersonality.Draw(7, 3), 60, 7, 3), gaps = new(DriverPersonality.Draw(7, 3), 60, 7, 3);
        for (int i = 0; i < 20; i++)
        {
            float gap = gaps.NextLapGap(i % 3 == 0);
            Assert.True(gap >= 0f);
            Assert.Equal(AiLevel.PaceFactorFor(gap), factors.NextLapFactor(i % 3 == 0));
        }
        Assert.Equal(0f, new DriverStyle(DriverPersonality.Neutral, 100, 1, 0).NextLapGap(false));
        Assert.Equal(AiLevel.GapOf(40), new DriverStyle(DriverPersonality.Neutral, 40, 1, 0).NextLapGap(true), 6);
    }
}
