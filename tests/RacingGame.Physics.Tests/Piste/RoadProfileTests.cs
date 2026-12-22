using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Relief fin de chaussée (<c>road_profile.json</c>) et inertie thermique de la route.</summary>
public sealed class RoadProfileTests
{
    private static RoadProfileDefinition Definition(float[] amplitudes, int seed = 7) => new(1, true, "test", seed, null, null, 8f, null,
        [new RoadProfileSectionDefinition(0f, 1000f, amplitudes)]);

    [Fact(DisplayName = "relief de chaussée : hauteur déterministe, nulle hors chaussée, égale deux fois")]
    public void Height_IsDeterministicAndBounded()
    {
        RoadProfileField field = new(Definition([.0005f, .0008f, .0015f, 0f]));
        Assert.True(field.TrySample(123.4f, 1.2f, .1f, .1f, out float a, out float coverage));
        Assert.True(field.TrySample(123.4f, 1.2f, .1f, .1f, out float b, out _));
        Assert.Equal(a, b);
        Assert.Equal(1f, coverage);
        Assert.False(field.TrySample(123.4f, 12f, .1f, .1f, out float outside, out float none));
        Assert.Equal(0f, outside);
        Assert.Equal(0f, none);
        float peak = 0f;
        for (float s = 0f; s < 900f; s += .37f)
            if (field.TrySample(s, 0f, .1f, .1f, out float h, out _)) peak = MathF.Max(peak, MathF.Abs(h));
        Assert.InRange(peak, .0005f, .02f);
    }

    [Fact(DisplayName = "relief de chaussée : traces gauche et droite corrélées aux grandes longueurs d'onde, peu aux courtes")]
    public void Traces_CorrelationFallsWithWavelength()
    {
        float Correlation(float[] amplitudes, float spacing)
        {
            RoadProfileField field = new(Definition(amplitudes));
            double sxy = 0, sxx = 0, syy = 0;
            for (float s = 10f; s < 900f; s += .05f)
            {
                field.TrySample(s, spacing / 2f, 0f, 0f, out float left, out _);
                field.TrySample(s, -spacing / 2f, 0f, 0f, out float right, out _);
                sxy += left * right; sxx += left * left; syy += right * right;
            }
            return (float)(sxy / Math.Sqrt(sxx * syy));
        }
        // Chaque onde est un plan d'angle θ : sa cohérence entre les deux traces vaut cos(k·d·sin θ), k = 2π/λ, d l'écart des traces. Bande 10-30 m,
        // θ = 0,1 rad, d = 1,6 m : cos 0,072 = 0,9974 (λ = 13,9 m) et cos 0,045 = 0,9990 (λ = 22,1 m), soit 0,998 en moyenne.
        Assert.InRange(Correlation([0f, 0f, 0f, .004f], 1.6f), .99f, 1f);
        // Bande 0,2-1 m, θ = 1,25 rad : avec deux ondes seulement la cohérence est une fonction oscillante de l'écart (−0,57 à 1,6 m, 0 à 1,7 m) ;
        // la décorrélation des courtes longueurs d'onde se juge donc sur la moyenne des voies de 1,4 à 2,0 m (théorie : 0,03), pas sur un écart unique.
        float[] spacings = [1.4f, 1.5f, 1.6f, 1.7f, 1.8f, 1.9f, 2.0f];
        float mean = spacings.Average(d => Correlation([.001f, 0f, 0f, 0f], d));
        Assert.True(MathF.Abs(mean) < .25f, $"corrélation moyenne des courtes longueurs d'onde : {mean}");
        foreach (float d in spacings) Assert.True(Correlation([0f, 0f, 0f, .004f], d) > .95f);
    }

    [Fact(DisplayName = "relief de chaussée : l'empreinte du pneu atténue les courtes longueurs d'onde")]
    public void Footprint_FiltersShortWaves()
    {
        RoadProfileField field = new(Definition([.001f, 0f, 0f, 0f]));
        double point = 0, wide = 0;
        for (float s = 10f; s < 300f; s += .03f)
        {
            field.TrySample(s, 0f, 0f, 0f, out float p, out _);
            field.TrySample(s, 0f, .3f, .1f, out float w, out _);
            point += p * p; wide += w * w;
        }
        Assert.True(wide < .5 * point);
    }

    [Fact(DisplayName = "relief de chaussée : une piste fermée se referme à la ligne d'arrivée")]
    public void Loop_ClosesAtTheLine()
    {
        RoadProfileDefinition definition = new(1, true, null, 3, null, null, 8f, null, [new RoadProfileSectionDefinition(0f, 3000f, [.0005f, .001f, .0015f, .003f])]);
        RoadProfileField field = new(definition, 3000f);
        foreach (float offset in new[] { -2f, 0f, 3f })
        {
            field.TrySample(0f, offset, .1f, .1f, out float start, out _);
            field.TrySample(2999.999f, offset, .1f, .1f, out float end, out _);
            Assert.InRange(MathF.Abs(start - end), 0f, 2e-4f);
        }
    }

    [Fact(DisplayName = "relief de chaussée : zéro allocation par échantillon")]
    public void Sample_DoesNotAllocate()
    {
        RoadProfileField field = new(Definition([.0005f, .0008f, .0015f, .002f]));
        float sink = 0f;
        for (int i = 0; i < 100; i++) { field.TrySample(i, 0f, .1f, .1f, out float h, out _); sink += h; }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20000; i++) { field.TrySample(i * .05f, 1f, .1f, .1f, out float h, out _); sink += h; }
        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(float.IsFinite(sink));
    }

    [Fact(DisplayName = "relief de chaussée : amplitude hors limite refusée")]
    public void Validation_RejectsBadAmplitude()
    {
        Assert.Throws<InvalidDataException>(() => new RoadProfileField(Definition([.1f, 0f, 0f, 0f])));
        Assert.Throws<InvalidDataException>(() => new RoadProfileField(Definition([0f, 0f, 0f])));
    }

    [Fact(DisplayName = "température de route : météo constante identique à l'équilibre instantané")]
    public void RoadTemperature_ConstantWeatherIsEquilibrium()
    {
        WeatherTimeline timeline = new([new WeatherKey(0, 0, .2f, 22f)]);
        float expected = RoadTemperature.Of(timeline.Evaluate(0));
        foreach (double t in new[] { 0.0, 1.0, 600.0, 7200.0 })
            Assert.Equal(expected, timeline.RoadTemperatureAt(t));
    }

    [Fact(DisplayName = "température de route : réponse du premier ordre, lente au soleil, rapide sous la pluie")]
    public void RoadTemperature_FirstOrderLag()
    {
        // Le soleil se lève à t = 0 : l'air passe de 20 à 20 °C mais les nuages se dégagent.
        WeatherTimeline sun = new([new WeatherKey(0, 0, 1f, 20f), new WeatherKey(1, 0, 0f, 20f)]);
        float start = sun.RoadTemperatureAt(0), target = RoadTemperature.Of(sun.Evaluate(1e6));
        Assert.Equal(20f, start, 3);
        float after45 = sun.RoadTemperatureAt(RoadTemperatureTrack.SunTimeConstantSeconds);
        float expected = start + (target - start) * (1f - MathF.Exp(-1f));
        Assert.InRange(after45, expected - .15f, expected + .15f);
        Assert.True(sun.RoadTemperatureAt(300) < target - 5f);

        WeatherTimeline rain = new([new WeatherKey(0, 0, 0f, 20f), new WeatherKey(1, 100, 1f, 20f)]);
        float dry = rain.RoadTemperatureAt(0), wet = RoadTemperature.Of(rain.Evaluate(1e6));
        float later = rain.RoadTemperatureAt(3 * RoadTemperatureTrack.RainTimeConstantSeconds);
        Assert.InRange(later, wet, wet + .07f * (dry - wet));
    }
}
