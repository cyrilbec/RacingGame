using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Place de chaque source de contact autour de l'auditeur, et limiteur qui voit venir les crêtes.</summary>
[Collection("Allocations")]
public sealed class ContactPlacesTests
{
    private const int Rate = 48000, Steps = 1000, Block = 480;
    private static readonly ContactAcoustics Car = new(TireAcoustics.Default, TireAcoustics.Default,
        new BodyAcoustics(1300, [.. Enumerable.Repeat(150000.0, 16)], [.. Enumerable.Repeat(200.0, 16)]));

    [Fact(DisplayName = "contacts dans l'espace : trajet direct, reflet du sol et écho du mur arrivent à leur distance")]
    public void PathsArriveOnTime()
    {
        // Source à 0,5 m du sol, auditeur à 10 m à droite et 1,5 m de haut, mur à 5 m à gauche.
        ContactPlaces places = new(Rate, 1);
        places.Move(new ContactListener(Vector3.Zero, Vector3.UnitX, Vector3.UnitZ, new(0, -10, 1.5f), Vector3.UnitX, Vector3.UnitY, new(5, 1, 0, 0, 0, 0)));
        places.Refresh();
        places.Set(0, new(0, 0, .5f), ground: true, snap: true);
        double[] heard = new double[Rate / 10];
        for (int i = 0; i < heard.Length; i++)
        {
            double left = 0, right = 0;
            places.Add(0, i == 0 ? 1 : 0, false, ref left, ref right);
            heard[i] = Math.Abs(left);
        }
        foreach (double meters in new[] { Math.Sqrt(101), Math.Sqrt(104), Math.Sqrt(401) })
        {
            int at = (int)(meters / SpatialSource.SoundSpeed * Rate);
            Assert.True(heard[(at - 2)..(at + 4)].Max() > .02, $"rien à {meters:0.00} m");
            Assert.True(heard[(at - 8)..(at - 4)].Max() < .002, $"déjà du son avant {meters:0.00} m");
        }
        Assert.True(heard[..(int)(9.9 / SpatialSource.SoundSpeed * Rate)].Max() < 1e-9, "son en avance");
    }

    [Fact(DisplayName = "contacts dans l'espace : au bord de la piste, la note baisse et le son culmine au passage de la voiture")]
    public void PassingBy()
    {
        // 180 km/h, à dix mètres de l'auditeur ; la voiture est devant lui après deux secondes.
        const double speed = 50, hz = 500, seconds = 4;
        ContactPlaces places = new(Rate, 1);
        double[] left = new double[(int)(seconds * Rate)];
        for (int i = 0; i < left.Length; i++)
        {
            if (i % Block == 0)
            {
                Vector3 car = new((float)(speed * ((double)i / Rate - 2)), 0, 0);
                places.Move(new ContactListener(car, Vector3.UnitX, Vector3.UnitZ, new(0, -10, 1.5f), Vector3.UnitX, Vector3.UnitY, default));
                places.Refresh();
                places.Set(0, new(1.3f, .8f, .05f), ground: false, snap: i == 0);
            }
            double right = 0;
            places.Add(0, Math.Sin(2 * Math.PI * hz * i / Rate), false, ref left[i], ref right);
        }
        // Rapproché puis éloigné à 14,5 % de la vitesse du son : 584 puis 437 Hz.
        Assert.InRange(Pitch(left, .8), 570, 592);
        Assert.InRange(Pitch(left, 3.2), 430, 446);
        double[] levels = [.. left.Chunk(Rate / 20).Select(x => Math.Sqrt(x.Average(v => v * v)))];
        Assert.InRange(Array.IndexOf(levels, levels.Max()) / 20.0, 1.85, 2.2);
        Assert.True(levels.Max() > 2 * levels[16] && levels.Max() > 2 * levels[64], "le niveau ne culmine pas au passage");
    }

    /// <summary>Hauteur sur trois dixièmes de seconde, par les passages à zéro.</summary>
    private static double Pitch(double[] x, double from)
    {
        int crossings = 0, start = (int)(from * Rate), count = 3 * Rate / 10;
        for (int i = start; i < start + count; i++) if (x[i] <= 0 && x[i + 1] > 0) crossings++;
        return crossings / (count / (double)Rate);
    }

    [Fact(DisplayName = "contacts dans l'espace : un pneu gauche s'entend à gauche, un pneu droit à droite")]
    public void WheelsHaveTheirSide()
    {
        ContactListener behind = ContactListener.Behind with { Ear = new(-4, 0, 1) };
        var (l, r) = Play(behind, i => Sliding(left: true));
        Assert.True(Level(l) > 1.1 * Level(r), $"pneus gauches : gauche {Level(l):0.0000}, droite {Level(r):0.0000}");
        (l, r) = Play(behind, i => Sliding(left: false));
        Assert.True(Level(r) > 1.1 * Level(l), $"pneus droits : gauche {Level(l):0.0000}, droite {Level(r):0.0000}");
    }

    [Fact(DisplayName = "contacts dans l'espace : un raclement à l'avant arrive avant un raclement à l'arrière pour qui se tient devant")]
    public void ContactsComeFromTheirZone()
    {
        ContactListener ahead = ContactListener.Behind with { Ear = new(12, 0, 1.5f), Right = Vector3.UnitY };
        // Raclement seul : la coque, qu'un choc fait sonner depuis le milieu de la voiture, se tait.
        int front = Onset(Play(ahead, i => Rub(i, DamageZone.Front, 2)).Left), rear = Onset(Play(ahead, i => Rub(i, DamageZone.Rear, -2)).Left);
        // Quatre mètres de plus : 11,7 ms.
        Assert.InRange((rear - front) * 1000.0 / Rate, 10.5, 13);
    }

    [Theory(DisplayName = "contacts dans l'espace : sans toit, un son s'affaiblit avec la distance du pilote ; fermé, il entre par la paroi")]
    [InlineData(1, .5)]
    [InlineData(0, 1)]
    public void DistanceInTheCockpit(double open, double expected)
    {
        PlateMaterial shell = new(60e9, 1550, .002, .03);
        double Heard(float ahead)
        {
            CockpitSound cockpit = new(Rate, new(1.9, 1.4, 1.02, open), in shell, 1);
            cockpit.Set(0, new Vector3(ahead, 0, .8f), new Vector3(0, 0, .8f), -Vector3.UnitY, Vector3.UnitX, headphones: false, snap: true);
            double sum = 0;
            for (int i = 0; i < Rate / 2; i++)
            {
                cockpit.Add(0, Math.Sin(2 * Math.PI * 300 * i / Rate));
                cockpit.Step(0, 0, out double left, out _);
                if (i > Rate / 4) sum += left * left;
            }
            return Math.Sqrt(sum);
        }
        Assert.InRange(Heard(4) / Heard(2), expected - .02, expected + .02);
    }

    [Fact(DisplayName = "limiteur : sous le seuil, le son sort intact, seulement retardé")]
    public void QuietIsUntouched()
    {
        LookAheadLimiter limiter = new(Rate);
        double[] x = [.. Enumerable.Range(0, 4800).Select(i => .49 * Math.Sin(.13 * i))];
        for (int i = 0; i < x.Length; i++)
        {
            double l = x[i], r = -x[i];
            limiter.Next(ref l, ref r);
            double wanted = i < limiter.Delay ? 0 : x[i - limiter.Delay];
            Assert.Equal(wanted, l, 12);
            Assert.Equal(-wanted, r, 12);
        }
    }

    [Theory(DisplayName = "limiteur : une attaque brutale passe sans écrêtage ni distorsion, sous le plafond")]
    [InlineData(5)]
    [InlineData(400)]
    [InlineData(1e6)]
    public void SuddenPeakKeepsItsShape(double size)
    {
        LookAheadLimiter limiter = new(Rate);
        const double w = 2 * Math.PI * 1000 / Rate;
        double c = 0, s = 0, power = 0, most = 0;
        const int from = 4800, count = 960;
        for (int i = 0; i < from + count + limiter.Delay; i++)
        {
            double l = i < from ? .01 * Math.Sin(w * i) : size * Math.Sin(w * i), r = 0;
            limiter.Next(ref l, ref r);
            most = Math.Max(most, Math.Abs(l));
            int at = i - limiter.Delay;
            if (at < from) continue;
            (c, s, power) = (c + l * Math.Cos(w * at), s + l * Math.Sin(w * at), power + l * l);
        }
        double pure = 2 * (c * c + s * s) / count;
        Assert.InRange(most, .5, LookAheadLimiter.Ceiling + 1e-9);
        // Dès le premier cycle, le reste après retrait de la note est la distorsion.
        Assert.True((power - pure) / power < .001, $"distorsion {100 * Math.Sqrt(Math.Max(0, (power - pure) / power)):0.00} %");
    }

    private static ContactSample Sliding(bool left)
    {
        ContactSample s = new() { SpeedMps = 30 };
        for (int i = left ? 0 : 1; i < WheelContactSamples.Count; i += 2)
            s.Wheels[i] = new() { LoadNewtons = 3300, LateralForceNewtons = 4300, SlideMps = 4, TreadMps = 30, Sliding01 = 1, TreadTemperatureC = 80, Paved01 = 1 };
        return s;
    }

    private static ContactSample Rub(int step, DamageZone zone, float x)
    {
        ContactSample s = new() { SpeedMps = 5 };
        if (step < 100) return s;
        s.BodyCount = 1;
        s.Bodies[0] = new() { Zone = zone, Kind = BodyContactKind.Obstacle, NormalImpulseNs = 5, SlideMps = 20, LocalPointMeters = new(x, 0, .5f) };
        return s;
    }

    private static (float[] Left, float[] Right) Play(ContactListener listener, Func<int, ContactSample> at)
    {
        ContactQueue queue = new(Steps);
        ContactVoice voice = new(Car, new ContactSoundSpec { Roll = 0, Crush = 0 }, Rate);
        voice.Attach(queue);
        voice.SetListener(in listener);
        float[] left = new float[Rate], right = new float[Rate];
        for (int block = 0, step = 0; block < Rate / Block; block++)
        {
            for (int i = 0; i < Block * Steps / Rate; i++) queue.TryWrite(at(step++));
            voice.BeginBlock(Block);
            for (int i = 0; i < Block; i++) voice.NextSample(out left[block * Block + i], out right[block * Block + i]);
        }
        return (left, right);
    }

    private static double Level(float[] sound) => Math.Sqrt(sound.Skip(Rate / 2).Average(x => (double)x * x));

    /// <summary>Premier échantillon qui atteint un centième de la crête.</summary>
    private static int Onset(float[] sound)
    {
        float most = sound.Max(Math.Abs);
        return Array.FindIndex(sound, x => Math.Abs(x) > .01f * most);
    }
}
