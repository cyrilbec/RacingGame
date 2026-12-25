using RacingGame.Physics.Track;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Pneus, vibreurs, sols meubles et freins synthétisés, et compléments du moteur à tubes.</summary>
public sealed class ContactSoundTests
{
    private const int Rate = 48000;
    private static readonly TireSoundState Rolling = new(0, 0, 1, 1, 0);

    [Fact(DisplayName = "crissement : il naît au-dessus d'un seuil de glisse, à une hauteur voisine du réglage, et s'éteint sans glisse")]
    public void Squeal()
    {
        CarSynthSpec dry = Only(s => s.Squeal = 1);
        Assert.True(Level(Play(dry, 30, Rolling)) < 1e-6);
        double small = Level(Play(dry, 30, Rolling with { Squeal01 = .02, SlideMps = .5 })), full = Level(Play(dry, 30, Rolling with { Squeal01 = 1, SlideMps = 6 }));
        Assert.True(full > .03 && full > 20 * small, $"plein {full:0.0000}, faible {small:0.0000}");
        double hz = Peak(Play(dry, 30, Rolling with { Squeal01 = 1, SlideMps = 6 }), 300, 2000);
        Assert.InRange(hz, .6 * dry.SquealHz, 1.4 * dry.SquealHz);
    }

    [Theory(DisplayName = "vibreur : les dents battent à vitesse / pas, et plus haut plus fort")]
    [InlineData(12, .3)]
    [InlineData(24, .3)]
    [InlineData(24, .6)]
    public void KerbPitch(double speed, double pitch)
    {
        CarSynthSpec spec = Only(s => s.Kerb = 1);
        TireSoundState kerb = Rolling with { Kerb01 = 1, KerbPitchMeters = pitch };
        Assert.InRange(Beat(Play(spec, speed, kerb), speed / pitch), .9, 1.1);
        Assert.True(Level(Play(spec, speed, kerb with { KerbHeightMeters = .016 })) > 1.5 * Level(Play(spec, speed, kerb)));
        Assert.True(Level(Play(spec, speed, Rolling)) < 1e-6);
    }

    [Fact(DisplayName = "sols meubles et freins : chacun s'entend, muet à l'arrêt et sans charge")]
    public void GroundAndBrakes()
    {
        CarSynthSpec spec = Only(s => (s.Loose, s.Brakes) = (1, 1));
        TireSoundState soft = Rolling with { Paved01 = 0 };
        foreach (TireSoundState w in new[] { soft with { Gravel01 = 1 }, soft with { Grass01 = 1 }, soft with { Sand01 = 1 } })
        {
            Assert.True(Level(Play(spec, 25, w)) > .01);
            Assert.True(Level(Play(spec, 0, w)) < 1e-4);
            Assert.True(Level(Play(spec, 25, w with { Load01 = 0 })) < 1e-4);
        }
        Assert.True(Level(Play(spec, 60, Rolling with { Brake01 = 1 })) > .005);
        Assert.True(Level(Play(spec, 0, Rolling with { Brake01 = 1 })) < 1e-5);
    }

    [Fact(DisplayName = "bruits de contact : bornés et finis sur des entrées extrêmes, sans allocation")]
    public void Extremes()
    {
        CarSoundCore core = new(new CarSynthSpec(), GearboxRatios.Default, Rate);
        TireSoundState wild = new(1, 60, 1.5, 1, 0) { Kerb01 = 1, KerbPitchMeters = 0, KerbHeightMeters = .05, Grass01 = 1, Gravel01 = 1, Sand01 = 1, Brake01 = 1, FlatSpotMm = 20 };
        CarSoundState c = new() { SpeedMps = 150, AirMps = 150, ShakeMps = 5, FrontLeft = wild, FrontRight = wild, RearLeft = wild, RearRight = wild };
        double peak = 0;
        // Une seconde de chauffe : le compilateur à la volée alloue lui-même en optimisant la boucle.
        for (int i = 0; i < Rate; i++) core.Step(in c);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < Rate; i++)
        {
            core.Step(in c);
            peak = Math.Max(peak, Math.Max(Math.Abs(core.Outside), Math.Abs(core.CabinLeft)));
        }
        long after = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(0, after - before);
        Assert.True(double.IsFinite(peak) && peak < 40, $"crête {peak}");
    }

    [Fact(DisplayName = "dents de vibreur : pas et hauteur de la bande sous la roue, rien ailleurs")]
    public void TeethLookup()
    {
        KerbTeethField field = new([new("a", .5f, .4f, .012f, 0, [[0, 0], [1, 0], [2, 0]])]);
        Assert.True(field.TryTeethAt(new(1, .3f), out float pitch, out float height));
        Assert.Equal((.4f, .012f), (pitch, height));
        Assert.False(field.TryTeethAt(new(1, 1.2f), out _, out _));
        Assert.False(field.TryTeethAt(new(40, 40), out _, out _));
    }

    [Fact(DisplayName = "moteur à tubes : chaque complément change le son, reste borné ; hors bornes refusé")]
    public void Realism()
    {
        float[] bare = Engine(_ => { });
        Assert.Equal(bare, Engine(_ => { }));
        foreach (Action<PipeRealism> on in new Action<PipeRealism>[]
            { r => r.Shock = 1, r => r.Heat = 1, r => r.Uneven = 1, r => r.Mechanics = 1, r => r.Jet = 1, r => r.Trim = 1, r => r.Width = 1, r => { r.Shock = r.Heat = r.Uneven = 2; r.Mechanics = r.Jet = r.Trim = r.Width = 2; } })
        {
            float[] x = Engine(on);
            Assert.NotEqual(bare, x);
            Assert.True(x.All(float.IsFinite) && x.Max(Math.Abs) <= 1);
        }
        Assert.Throws<InvalidDataException>(() => Engine(r => r.Jet = 3));
    }

    private static float[] Engine(Action<PipeRealism> on)
    {
        PipeEngineSpec spec = new() { Cabin = 1 };
        on(spec.Realism);
        PipeEngine engine = new(spec, Rate);
        engine.Follow(new PipeEngineTests.Script(spec));
        float[] sound = new float[Rate * 3 / PipeEngine.BlockSize * PipeEngine.BlockSize], right = new float[PipeEngine.BlockSize];
        float[] exhaust = new float[PipeEngine.BlockSize], side = new float[PipeEngine.BlockSize], bay = new float[PipeEngine.BlockSize];
        for (int i = 0; i < sound.Length; i += PipeEngine.BlockSize)
        {
            engine.Process(sound.AsSpan(i, PipeEngine.BlockSize), right, exhaust, side, bay);
        }
        return sound;
    }

    private static CarSynthSpec Only(Action<CarSynthSpec> on)
    {
        CarSynthSpec s = new() { GearWhine = 0, FinalWhine = 0, GearRattle = 0, Squeal = 0, Scrub = 0, Roll = 0, Kerb = 0, Loose = 0, Brakes = 0, Wind = 0, Whistle = 0, Rattle = 0, Thump = 0 };
        on(s);
        return s;
    }

    private static double[] Play(CarSynthSpec spec, double speed, TireSoundState wheel)
    {
        CarSoundCore core = new(spec, GearboxRatios.Default, Rate);
        CarSoundState c = new() { SpeedMps = speed, FrontLeft = wheel };
        double[] x = new double[Rate];
        for (int i = -Rate / 2; i < x.Length; i++)
        {
            core.Step(in c);
            if (i >= 0) x[i] = core.Outside;
        }
        return x;
    }

    private static double Level(double[] x) => Math.Sqrt(x.Average(v => v * v));

    /// <summary>Fréquence la plus forte, au pas de 10 Hz.</summary>
    private static double Peak(double[] x, double from, double to)
    {
        double best = 0, at = 0;
        for (double hz = from; hz <= to; hz += 10)
        {
            double size = 0;
            // Moyenne sur des tranches courtes : la hauteur flotte.
            for (int start = 0; start + 4800 <= x.Length; start += 4800) size += Tone(x, start, 4800, hz);
            if (size > best) (best, at) = (size, hz);
        }
        return at;
    }

    private static double Tone(double[] x, int start, int count, double hz)
    {
        double c = 0, s = 0, w = 2 * Math.PI * hz / Rate;
        for (int i = 0; i < count; i++)
        {
            c += x[start + i] * Math.Cos(w * i);
            s += x[start + i] * Math.Sin(w * i);
        }
        return c * c + s * s;
    }

    /// <summary>Cadence des chocs, rapportée à celle attendue : période où l'enveloppe se ressemble le plus.</summary>
    private static double Beat(double[] x, double expectedHz)
    {
        double[] envelope = new double[x.Length / 24];
        for (int i = 0; i < envelope.Length; i++) for (int k = 0; k < 24; k++) envelope[i] += Math.Abs(x[24 * i + k]);
        double mean = envelope.Average(), best = double.MinValue, at = 0, expected = Rate / 24.0 / expectedHz;
        for (int lag = (int)(.6 * expected); lag <= (int)(1.5 * expected); lag++)
        {
            double sum = 0;
            for (int i = 0; i + lag < envelope.Length; i++) sum += (envelope[i] - mean) * (envelope[i + lag] - mean);
            if (sum > best) (best, at) = (sum, lag);
        }
        return expected / at;
    }
}
