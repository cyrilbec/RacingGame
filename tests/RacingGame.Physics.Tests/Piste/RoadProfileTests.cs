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
        // Chaque onde porte son nombre d'onde latéral κ, tiré pour que la cohérence suive exp(−σ²d²/2) sans lobe négatif marqué. Avec l'ancienne construction (deux ondes
        // d'angle fixe) elle valait −0,57 à 1,6 m en bande 0,2-1 m et −0,77 au pire sur 1,0-2,4 m en bande 1-3 m. Ici : théorie 0,02 (écart de tirage ±0,1) à 1,6 m.
        float[] spacings = [1.4f, 1.5f, 1.6f, 1.7f, 1.8f, 1.9f, 2.0f];
        float mean = spacings.Average(d => Correlation([.001f, 0f, 0f, 0f], d));
        Assert.True(MathF.Abs(mean) < .15f, $"corrélation moyenne des courtes longueurs d'onde : {mean}");
        foreach (float d in spacings) Assert.True(Correlation([.001f, 0f, 0f, 0f], d) > -.15f, $"courtes longueurs d'onde anticorrélées à {d} m");
        foreach (float d in spacings) Assert.True(Correlation([0f, .001f, 0f, 0f], d) > -.1f, $"bande 1-3 m anticorrélée à {d} m");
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

    private static float BandRms(int band, float amplitude, RoadProfileDefinition? definition = null, float loop = 0f, float length = 2000f, float step = .05f)
    {
        float[] amplitudes = [0f, 0f, 0f, 0f];
        amplitudes[band] = amplitude;
        float end = loop > 0f ? loop : length + 20f;
        RoadProfileField field = new(definition ?? new(1, true, "test", 7, null, null, 8f, null, [new RoadProfileSectionDefinition(0f, end, amplitudes)]), loop);
        double sum = 0;
        int n = 0;
        for (float s = 10f; s < length; s += step, n++)
        {
            field.TrySample(s, 0f, 0f, 0f, out float h, out _);
            sum += h * h;
        }
        return (float)Math.Sqrt(sum / n);
    }

    [Fact(DisplayName = "relief de chaussée : le RMS de chaque bande reste l'amplitude efficace du fichier")]
    public void Waves_KeepBandRms()
    {
        // Somme de sinusoïdes de gain g : variance Σ g²/2, normalisée à l'amplitude efficace de la bande (l'ancienne convention : deux ondes d'amplitude A donnaient A).
        float[] steps = [.04f, .08f, .2f, .5f];
        for (int band = 0; band < 4; band++)
            Assert.InRange(BandRms(band, .001f, step: steps[band]), .001f * .92f, .001f * 1.08f);
    }

    [Fact(DisplayName = "relief de chaussée : le profil d'une bande ne se répète pas (autocorrélation bornée)")]
    public void Waves_DoNotRepeat()
    {
        // Avec deux sinusoïdes l'autocorrélation d'une bande revient à 0,97-0,99 à certains décalages ; avec 5 à 8 ondes incommensurables et une dérive de phase
        // elle reste autour de 0,4 (0,64 au pire sur huit graines) pour des décalages de 30 m à 1 km.
        RoadProfileField field = new(new(1, true, "test", 7, null, null, 8f, null, [new RoadProfileSectionDefinition(0f, 3000f, [0f, 0f, .002f, 0f])]));
        float[] z = new float[14500];
        double mean = 0;
        for (int i = 0; i < z.Length; i++) { field.TrySample(10f + i * .2f, 0f, 0f, 0f, out z[i], out _); mean += z[i]; }
        mean /= z.Length;
        double energy = 0;
        for (int i = 0; i < z.Length; i++) { z[i] -= (float)mean; energy += z[i] * z[i]; }
        double worst = 0;
        for (int lag = 150; lag <= 5000; lag += 2)
        {
            double sum = 0;
            for (int i = 0; i + lag < z.Length; i++) sum += z[i] * z[i + lag];
            worst = Math.Max(worst, sum / energy);
        }
        Assert.True(worst < .75, $"autocorrélation maximale : {worst:0.00}");
    }

    [Fact(DisplayName = "relief de chaussée : la modulation d'intensité varie le long de la piste et conserve la variance moyenne")]
    public void Variation_KeepsMeanVariance()
    {
        RoadProfileDefinition modulated = new(1, true, null, 5, null, null, 8f, null, [new RoadProfileSectionDefinition(0f, 3000f, [0f, 0f, .001f, 0f])],
            new RoadProfileVariationDefinition(60f, 1f));
        float flat = BandRms(2, .001f, null, 3000f, 2990f, .1f);  // amplitude de la bande 3-10 m passée par le tableau, seule la graine change
        float rms = BandRms(2, .001f, modulated, 3000f, 2990f, .1f);
        Assert.InRange(rms, flat * .85f, flat * 1.15f);

        RoadProfileField field = new(modulated, 3000f);
        float lowest = float.MaxValue, highest = 0f;
        for (float start = 10f; start + 60f < 2990f; start += 60f)
        {
            double sum = 0;
            int n = 0;
            for (float s = start; s < start + 60f; s += .1f, n++) { field.TrySample(s, 0f, 0f, 0f, out float h, out _); sum += h * h; }
            float local = (float)Math.Sqrt(sum / n);
            lowest = MathF.Min(lowest, local);
            highest = MathF.Max(highest, local);
        }
        Assert.True(highest > 2.5f * lowest, $"passages lisses et bosselés trop proches : {lowest} à {highest}");
        Assert.Throws<InvalidDataException>(() => new RoadProfileField(modulated with { Variation = new RoadProfileVariationDefinition(5f, 1f) }));
        Assert.Throws<InvalidDataException>(() => new RoadProfileField(modulated with { Variation = new RoadProfileVariationDefinition(60f, 3f) }));
    }

    private static RoadProfileDefinition WithPatches(params RoadProfilePatchDefinition[] patches) => new(1, true, null, 1, null, null, 8f, null,
        [new RoadProfileSectionDefinition(0f, 1000f, [0f, 0f, 0f, 0f])], null, patches);

    [Fact(DisplayName = "relief de chaussée : un rapiéçage donne son plateau signé, des bords continus et une moyenne d'empreinte exacte")]
    public void Patch_PlateauEdgesAndFootprint()
    {
        // Deux plaques déclarées dans le désordre : la recherche par station doit les trouver toutes les deux.
        RoadProfileField field = new(WithPatches(new RoadProfilePatchDefinition(400f, 2f, -1f, 1f, -3f, .05f, "estimation"),
            new RoadProfilePatchDefinition(100f, 4f, -1f, 1f, 4f, .1f, "ribbons")));
        field.TrySample(102f, 0f, 0f, 0f, out float plateau, out _);
        field.TrySample(401f, 0f, 0f, 0f, out float sunk, out _);
        field.TrySample(250f, 0f, 0f, 0f, out float outside, out _);
        field.TrySample(102f, 3f, 0f, 0f, out float aside, out _);
        Assert.Equal(.004f, plateau, 5);
        Assert.Equal(-.003f, sunk, 5);
        Assert.Equal(0f, outside);
        Assert.Equal(0f, aside);

        float previous = 0f, worst = 0f;
        for (float s = 99.5f; s < 104.5f; s += .0001f)
        {
            field.TrySample(s, 0f, 0f, 0f, out float h, out _);
            if (s > 99.5f) worst = MathF.Max(worst, MathF.Abs(h - previous));
            previous = h;
        }
        Assert.True(worst < 1e-5f, $"saut de {worst} m entre deux échantillons à 0,1 mm");

        // Empreinte de demi-longueur 0,5 m centrée sur le bord : l'aire de la marche sur la fenêtre vaut 0,45 (0,4 de plateau + la rampe à moitié).
        field.TrySample(100f, 0f, .5f, 0f, out float edge, out _);
        Assert.InRange(edge / .004f, .43f, .47f);
        field.TrySample(102f, 0f, .5f, .5f, out float inside, out _);
        Assert.Equal(.004f, inside, 5);
    }

    [Fact(DisplayName = "relief de chaussée : rapiéçage hors limites refusé avec une erreur claire")]
    public void Patch_ValidationRejectsBadBounds()
    {
        RoadProfilePatchDefinition good = new(100f, 4f, -1f, 1f, 4f, .1f, "ribbons");
        Assert.Throws<InvalidDataException>(() => new RoadProfileField(WithPatches(good with { HeightMillimeters = 50f })));
        Assert.Throws<InvalidDataException>(() => new RoadProfileField(WithPatches(good with { RampMeters = 0f })));
        Assert.Throws<InvalidDataException>(() => new RoadProfileField(WithPatches(good with { RampMeters = 3f })));
        Assert.Throws<InvalidDataException>(() => new RoadProfileField(WithPatches(good with { MinOffsetMeters = 2f })));
        Assert.Throws<InvalidDataException>(() => new RoadProfileField(WithPatches(good with { StationMeters = 999f })));
        Assert.Throws<InvalidDataException>(() => new RoadProfileField(WithPatches(good with { LengthMeters = .1f, RampMeters = .1f })));
        Assert.Throws<InvalidDataException>(() => new RoadProfileField(WithPatches(good with { Placement = "ailleurs" })));
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => new RoadProfileField(WithPatches(good, good with { HeightMillimeters = float.NaN })));
        Assert.Contains("patch 1", error.Message);
    }

    [Fact(DisplayName = "relief de chaussée : zéro allocation avec modulation et rapiéçages")]
    public void Sample_WithVariationAndPatchesDoesNotAllocate()
    {
        RoadProfileDefinition definition = WithPatches(new RoadProfilePatchDefinition(100f, 4f, -1f, 1f, 4f, .1f)) with
        {
            Sections = [new RoadProfileSectionDefinition(0f, 1000f, [.0005f, .0008f, .0015f, .002f])],
            Variation = new RoadProfileVariationDefinition(80f, .8f),
        };
        RoadProfileField field = new(definition);
        float sink = 0f;
        for (int i = 0; i < 100; i++) { field.TrySample(i, 0f, .1f, .1f, out float h, out _); sink += h; }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20000; i++) { field.TrySample(90f + i * .001f, .2f, .1f, .08f, out float h, out _); sink += h; }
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
