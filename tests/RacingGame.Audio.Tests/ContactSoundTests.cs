using RacingGame.Physics.Track;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Freins et sols meubles synthétisés, et compléments du moteur à tubes.</summary>
public sealed class ContactSoundTests
{
    private const int Rate = 48000;

    [Fact(DisplayName = "sols meubles : chacun s'entend, muet à l'arrêt et sans charge")]
    public void Ground()
    {
        foreach (SoilContact w in new[] { new SoilContact(0, 1, 0, 1, 0), new SoilContact(0, 1, 1, 0, 0), new SoilContact(0, 1, 0, 0, 1) })
        {
            Assert.True(Soil(25, w) > .01);
            Assert.True(Soil(0, w) < 1e-4);
            Assert.True(Soil(25, w with { Load01 = 0 }) < 1e-4);
        }
    }

    [Fact(DisplayName = "freins : ils s'entendent en roulant, muets à l'arrêt, roue bloquée et pédale relâchée")]
    public void Brakes()
    {
        CarSynthSpec spec = Only(s => s.Brakes = 1);
        Assert.True(Level(Play(spec, 60, new WheelBrakeState(1, 0))) > .005);
        Assert.True(Level(Play(spec, 0, new WheelBrakeState(1, 0))) < 1e-5);
        Assert.True(Level(Play(spec, 60, new WheelBrakeState(1, 60))) < 1e-5);
        Assert.True(Level(Play(spec, 60, default)) < 1e-5);
    }

    [Fact(DisplayName = "sons de la voiture : bornés et finis sur des entrées extrêmes, sans allocation")]
    public void Extremes()
    {
        CarSoundCore core = new(new CarSynthSpec(), GearboxRatios.Default, Rate);
        WheelBrakeState wild = new(1, 60);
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

    [Fact(DisplayName = "moteur à tubes : chaque complément change le son, reste borné ; hors bornes refusé")]
    public void Realism()
    {
        float[] bare = Engine(_ => { });
        Assert.Equal(bare, Engine(_ => { }));
        foreach (Action<PipeRealism> on in new Action<PipeRealism>[]
            { r => r.Shock = 1, r => r.Heat = 1, r => r.Uneven = 1, r => r.Mechanics = 1, r => r.Jet = 1, r => r.Trim = 1, r => r.Width = 1, r => r.Buzz = 1, r => r.Microphone = 1,
              r => { r.Shock = r.Heat = r.Uneven = r.Mechanics = r.Jet = r.Trim = r.Width = r.Buzz = r.Microphone = 2; } })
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
        CarSynthSpec s = new() { GearWhine = 0, FinalWhine = 0, GearRattle = 0, Brakes = 0, Wind = 0, Whistle = 0, Rattle = 0, Thump = 0 };
        on(s);
        return s;
    }

    private static double[] Play(CarSynthSpec spec, double speed, WheelBrakeState wheel)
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

    private static double Soil(double speed, SoilContact wheel)
    {
        LooseGroundSynth ground = new(Rate, 49979687);
        double[] x = new double[Rate];
        for (int i = 0; i < Rate / 2; i++) ground.Step(in wheel, 1, speed);
        for (int i = 0; i < x.Length; i++) x[i] = ground.Step(in wheel, 1, speed);
        return Level(x);
    }

    private static double Level(double[] x) => Math.Sqrt(x.Average(v => v * v));
}
