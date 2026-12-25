using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Pneus et carrosserie calculés depuis les efforts publiés à chaque pas de la physique.</summary>
[Collection("Allocations")]
public sealed class ContactVoiceTests
{
    private const int Rate = 48000, Steps = 1000, Block = 480;
    private static readonly ContactAcoustics Car = new(TireAcoustics.Default, TireAcoustics.Default,
        new BodyAcoustics(1300, [.. Enumerable.Repeat(150000.0, 16)], [.. Enumerable.Repeat(200.0, 16)]));

    [Fact(DisplayName = "contacts calculés : le crissement naît avec la glisse, et reste muet pneu qui adhère")]
    public void SquealNeedsSliding()
    {
        ContactSoundSpec only = Only(s => s.Squeal = 1);
        double grip = Level(Play(only, 1, _ => Tire(0, 0))), slide = Level(Play(only, 1, _ => Tire(4, 1)));
        Assert.True(grip < 1e-5, $"adhérence {grip:0.000000}");
        Assert.True(slide > .01, $"glisse {slide:0.0000}");
    }

    [Fact(DisplayName = "contacts calculés : une gomme deux fois plus mince crisse plus aigu")]
    public void ThinTreadIsHigher()
    {
        double thick = Peak(Play(Only(s => (s.Squeal, s.TreadMm) = (1, 8)), 1, _ => Tire(4, 1))), thin = Peak(Play(Only(s => (s.Squeal, s.TreadMm) = (1, 4)), 1, _ => Tire(4, 1)));
        Assert.True(thin > 1.2 * thick, $"mince {thin:0} Hz, épaisse {thick:0} Hz");
    }

    [Fact(DisplayName = "contacts calculés : un choc plus violent dure plus longtemps, puis le silence revient")]
    public void HarderLastsLonger()
    {
        ContactSoundSpec only = Only(s => s.Crush = 1);
        float[] light = Play(only, 3, i => Hit(i, 300, 2)), hard = Play(only, 3, i => Hit(i, 15000, 20));
        Assert.True(Loud(hard) > 1.3 * Loud(light), $"violent {Loud(hard)} échantillons, léger {Loud(light)}");
        Assert.True(Level(hard[^(Rate / 2)..]) < 1e-4, "le choc ne s'éteint pas");
        Assert.True(Level(Play(only, 1, _ => default)) < 1e-7, "bruit sans contact");
    }

    [Fact(DisplayName = "contacts calculés : un choc violent n'écrête pas, et reste plus fort qu'un choc moyen")]
    public void ShocksDoNotClip()
    {
        ContactSoundSpec only = Only(s => s.Crush = 1);
        float[] medium = Play(only, 1, i => Hit(i, 2000, 4)), hard = Play(only, 1, i => Hit(i, 25000, 17));
        int crushed = hard.Count(x => Math.Abs(x) > .985f);
        Assert.True(crushed == 0, $"{crushed} échantillons contre le plafond");
        Assert.True(hard.Max(Math.Abs) > 1.05f * medium.Max(Math.Abs), $"violent {hard.Max(Math.Abs):0.000}, moyen {medium.Max(Math.Abs):0.000}");
    }

    [Fact(DisplayName = "contacts calculés : dans l'habitacle, un vibreur cogne sourd, avec ses harmoniques graves et peu d'aigu")]
    public void KerbIsDull()
    {
        // Dents de 30 cm à 130 km/h : la charge ondule à 120 Hz, comme la physique la rend.
        const double Teeth = 120;
        float[] sound = Play(Only(s => s.Bumps = 1), 2, i =>
        {
            ContactSample s = Tire(0, 0);
            s.Wheels[0].LoadNewtons = s.Wheels[2].LoadNewtons = (float)(3300 + 1300 * Math.Sin(2 * Math.PI * Teeth * i / Steps));
            return s;
        }, inside: true)[Rate..];
        double Sum(int from, int to) => Math.Sqrt(Enumerable.Range(from, to - from + 1).Sum(k => Math.Pow(Tone(sound, k * Teeth), 2)));
        double first = Tone(sound, Teeth), low = Sum(2, 5), high = Sum(8, 30);
        Assert.True(first > .25, $"note des dents : {first:0.0000}");
        Assert.True(low > .12, $"harmoniques de 240 à 600 Hz : {low:0.0000}");
        Assert.True(low > 40 * high, $"grave {low:0.0000}, aigu {high:0.0000}");
    }

    [Theory(DisplayName = "contacts calculés : toute valeur d'entrée donne un son fini et borné, dehors et dedans")]
    [InlineData(1f)]
    [InlineData(1e9f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void AlwaysBounded(float scale)
    {
        ContactSample At(int i)
        {
            ContactSample s = Hit(i, 20000 * scale, 40 * scale);
            WheelContactSample w = Tire(30, 1).Wheels[0];
            (w.LoadNewtons, w.SlideMps, w.LateralForceNewtons, w.TreadTemperatureC) = (w.LoadNewtons * scale, 30 * scale, 3000 * scale, 80 * scale);
            for (int k = 0; k < WheelContactSamples.Count; k++) s.Wheels[k] = w;
            return s;
        }
        foreach (bool inside in new[] { false, true })
            foreach (float x in Play(new ContactSoundSpec(), 1, At, inside)) Assert.True(float.IsFinite(x) && Math.Abs(x) <= 1, $"{x}");
    }

    [Fact(DisplayName = "contacts calculés : le rendu n'alloue rien")]
    public void NoAllocation()
    {
        ContactQueue queue = new(Steps);
        ContactVoice voice = Voice(new ContactSoundSpec(), queue);
        long before = 0;
        for (int block = 0; block < 100; block++)
        {
            if (block == 20) before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < Block * Steps / Rate; i++)
            {
                ContactSample s = Hit(block * 10 + i - 300, 8000, 12);
                s.Wheels = Tire(5, 1).Wheels;
                queue.TryWrite(in s);
            }
            voice.BeginBlock(Block);
            for (int i = 0; i < Block; i++) voice.NextSample(out _, out _);
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact(DisplayName = "contacts : le niveau de roulement d'une voiture ne change que le roulement")]
    public void RollLevelOfTheCar()
    {
        double Heard(double level, ContactSoundSpec spec, ContactSample wheels)
        {
            ContactQueue queue = new(Steps);
            ContactVoice voice = new(Car with { RollLevel = level }, spec, Rate);
            voice.Attach(queue);
            float[] sound = new float[Rate];
            for (int block = 0; block < Rate / Block; block++)
            {
                for (int i = 0; i < Block * Steps / Rate; i++) queue.TryWrite(in wheels);
                voice.BeginBlock(Block);
                for (int i = 0; i < Block; i++) voice.NextSample(out sound[block * Block + i], out _);
            }
            return Level(sound);
        }
        Assert.InRange(Heard(.5, Only(s => s.Roll = 1), Tire(0, 0)) / Heard(1, Only(s => s.Roll = 1), Tire(0, 0)), .49, .51);
        Assert.Equal(Heard(1, Only(s => s.Scrub = 1), Tire(4, 1)), Heard(.5, Only(s => s.Scrub = 1), Tire(4, 1)));
    }

    private static ContactSoundSpec Only(Action<ContactSoundSpec> set)
    {
        ContactSoundSpec spec = new() { Squeal = 0, Scrub = 0, Roll = 0, Bumps = 0, Loose = 0, Crush = 0, Scrape = 0, Debris = 0 };
        set(spec);
        return spec;
    }

    /// <summary>Quatre roues chargées, à 30 m/s.</summary>
    private static ContactSample Tire(float slide, float sliding)
    {
        ContactSample s = new() { SpeedMps = 30 };
        for (int i = 0; i < WheelContactSamples.Count; i++)
            s.Wheels[i] = new() { LoadNewtons = 3300, LateralForceNewtons = 4300, SlideMps = slide, TreadMps = 30, Sliding01 = sliding, TreadTemperatureC = 80, Paved01 = 1 };
        return s;
    }

    /// <summary>Choc de face au centième pas.</summary>
    private static ContactSample Hit(int step, float impulse, float closing)
    {
        ContactSample s = new() { SpeedMps = closing };
        if (step != 100) return s;
        s.BodyCount = 1;
        s.Bodies[0] = new() { Zone = DamageZone.Front, Kind = BodyContactKind.Obstacle, NormalImpulseNs = impulse, ClosingMps = closing };
        return s;
    }

    private static ContactVoice Voice(ContactSoundSpec spec, ContactQueue queue)
    {
        ContactVoice voice = new(Car, spec, Rate);
        voice.Attach(queue);
        return voice;
    }

    /// <summary>Voie gauche, vue extérieure sauf demande contraire.</summary>
    private static float[] Play(ContactSoundSpec spec, int seconds, Func<int, ContactSample> at, bool inside = false)
    {
        ContactQueue queue = new(Steps);
        ContactVoice voice = Voice(spec, queue);
        voice.SetInteriorView(inside ? 1 : 0);
        float[] sound = new float[seconds * Rate];
        for (int block = 0, step = 0; block < sound.Length / Block; block++)
        {
            for (int i = 0; i < Block * Steps / Rate; i++) queue.TryWrite(at(step++));
            voice.BeginBlock(Block);
            for (int i = 0; i < Block; i++) voice.NextSample(out sound[block * Block + i], out _);
        }
        return sound;
    }

    private static double Level(float[] sound) => Math.Sqrt(sound.Average(x => (double)x * x));

    /// <summary>Tranches de 5 ms à moins de 20 dB de la plus forte.</summary>
    private static int Loud(float[] sound)
    {
        double[] levels = [.. sound.Chunk(Rate / 200).Select(Level)];
        return levels.Count(x => x > .1 * levels.Max());
    }

    /// <summary>Hauteur la plus forte entre 200 et 2 500 Hz, seconde moitié du son.</summary>
    private static double Peak(float[] sound)
    {
        float[] end = sound[(sound.Length / 2)..];
        double best = 0, found = 0;
        for (double hz = 200; hz < 2500; hz *= 1.01)
        {
            double level = Tone(end, hz);
            if (level > best) (best, found) = (level, hz);
        }
        return found;
    }

    /// <summary>Amplitude du son à une fréquence.</summary>
    private static double Tone(float[] sound, double hz)
    {
        double c = 0, s = 0;
        for (int i = 0; i < sound.Length; i++)
        {
            (double sin, double cos) = Math.SinCos(2 * Math.PI * hz * i / Rate);
            (c, s) = (c + sound[i] * cos, s + sound[i] * sin);
        }
        return 2 * Math.Sqrt(c * c + s * s) / sound.Length;
    }
}
