using RacingGame.AI.Limit;
using Xunit;

namespace RacingGame.AI.Tests.Limite;

/// <summary>Confiance par virage : deux virages de synthèse, 60 m/s en ligne droite, 20 et 30 m/s au plus lent.</summary>
public sealed class CornerConfidenceTests
{
    private static float[] Profile()
    {
        float[] speed = new float[200];
        for (int i = 0; i < speed.Length; i++) speed[i] = MathF.Min(60f, MathF.Min(20f + MathF.Abs(i - 50), 30f + MathF.Abs(i - 140)));
        return speed;
    }

    [Fact(DisplayName = "Confiance : un virage va d'un freinage au suivant")]
    public void Corners_are_split_at_the_braking_points()
    {
        CornerConfidence confidence = new(Profile(), .1f, 0f, .01f);
        Assert.Equal(2, confidence.Count);
        Assert.Equal(confidence.Corner(20), confidence.Corner(80));
        Assert.Equal(confidence.Corner(120), confidence.Corner(165));
        Assert.NotEqual(confidence.Corner(50), confidence.Corner(140));
    }

    [Fact(DisplayName = "Confiance : une glissade coûte au virage, un peu aux autres, et se regagne sans dépasser un")]
    public void Slides_cost_and_heal()
    {
        CornerConfidence confidence = new(Profile(), .1f, .1f, .02f);
        for (int i = 0; i < 100; i++) confidence.Learn(50, true, .005f);
        Assert.Equal(.95f, confidence.At(50), 3);
        Assert.Equal(.995f, confidence.At(140), 3);
        for (int i = 0; i < 1000; i++) confidence.Learn(50, true, .005f);
        Assert.Equal(.85f, confidence.At(50), 3);
        for (int i = 0; i < 10000; i++) confidence.Learn(50, false, .005f);
        Assert.Equal(1f, confidence.At(50));
        confidence.Learn(140, true, .1f);
        confidence.Reset();
        Assert.All(confidence.Trust.ToArray(), v => Assert.Equal(1f, v));
    }
}
