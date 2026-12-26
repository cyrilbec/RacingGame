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

    [Fact(DisplayName = "gravier : un grondement autant qu'un crépitement, des chocs distincts, et le plancher s'entend aussi")]
    public void Gravel()
    {
        LooseGroundSynth ground = new(Rate, 49979687);
        SoilContact wheel = new(0, 1, 0, 1, 0);
        double low = 0, below = 0, high = 0, floor = 0, square = 0, fourth = 0, slowest = 0, slow = 0, dull = 0;
        for (int i = -Rate / 2; i < 2 * Rate; i++)
        {
            double x = ground.Step(in wheel, 1, 33);
            // Trois filtres du premier ordre : moins de 15 Hz, moins de 300 Hz, plus de 1 000 Hz.
            slowest += (x - slowest) * 2 * Math.PI * 15 / Rate;
            slow += (x - slow) * 2 * Math.PI * 300 / Rate;
            dull += (x - dull) * 2 * Math.PI * 1000 / Rate;
            if (i < 0) continue;
            double sharp = x - dull;
            (below, low, high, floor) = (below + slowest * slowest, low + (slow - slowest) * (slow - slowest), high + sharp * sharp, floor + ground.Structure * ground.Structure);
            (square, fourth) = (square + sharp * sharp, fourth + sharp * sharp * sharp * sharp);
        }
        Assert.True(low > .5 * high, $"grave {low:0.0} contre {high:0.0}");
        Assert.True(below < .05 * low, $"composante continue {below:0.0}");
        Assert.True(floor > .3 * high, $"plancher {floor:0.0}");
        double peaky = fourth * 2 * Rate / (square * square);
        Assert.True(peaky > 5, $"chocs noyés dans un souffle : {peaky:0.0}");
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

    [Fact(DisplayName = "transmission : aucun coup sourd ajouté quand le couple tombe et revient, sauf si la voiture le demande")]
    public void Jolt()
    {
        double Heard(Action<CarSynthSpec> on)
        {
            CarSoundCore core = new(Only(on), GearboxRatios.Default, Rate);
            double sum = 0;
            for (int i = 0; i < Rate; i++)
            {
                // Coupure d'un dixième de seconde, puis jeu rattrapé.
                bool cut = i % (Rate / 2) < Rate / 10;
                CarSoundState c = new() { InputRpm = 6000, Gear = 3, SpeedMps = 40, ShaftTorqueNm = cut ? -50 : 400, Knock = i % (Rate / 2) == Rate / 10 ? 1 : 0 };
                core.Step(in c);
                sum += core.CabinLeft * core.CabinLeft;
            }
            return Math.Sqrt(sum / Rate);
        }
        Assert.True(Heard(_ => { }) < 1e-5);
        Assert.True(Heard(s => s.ShiftJolt = .7) > 1e-3);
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
