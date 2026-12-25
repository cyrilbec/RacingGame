using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Écoute au casque, habitacle, et partage des rôles avec les anciens sons.</summary>
[Collection("Allocations")]
public sealed class HeadphoneTests
{
    private const int Rate = 48000;

    [Fact(DisplayName = "casque : un son de droite arrive plus tôt et plus clair à l'oreille droite")]
    public void SoundGoesAroundTheHead()
    {
        double[] left = new double[2400], right = new double[2400];
        Hear(new SoundPath(3.43f, 1, 1, 1), i => i == 0 ? 1 : 0, left, right);
        // 8,75 cm de rayon : 0,66 ms de retard, 31 échantillons.
        Assert.InRange(First(left) - First(right), 29, 34);
        double[] low = new double[2], high = new double[2];
        foreach (var (hz, levels) in new[] { (200.0, low), (6000.0, high) })
        {
            left = new double[9600];
            right = new double[9600];
            Hear(new SoundPath(3.43f, 1, 1, 1), i => Math.Sin(2 * Math.PI * hz * i / Rate), left, right);
            (levels[0], levels[1]) = (Rms(left), Rms(right));
        }
        Assert.True(low[1] < 1.4 * low[0], $"grave : gauche {low[0]:0.000}, droite {low[1]:0.000}");
        Assert.True(high[1] > 3 * high[0], $"aigu : gauche {high[0]:0.000}, droite {high[1]:0.000}");
    }

    [Fact(DisplayName = "casque : un son de derrière est plus sourd que le même devant")]
    public void BehindIsDuller()
    {
        double Level(float front)
        {
            double[] left = new double[9600], right = new double[9600];
            Hear(new SoundPath(3.43f, 1, 0, 1) { Front = front }, i => Math.Sin(2 * Math.PI * 6000 * i / Rate), left, right);
            return Rms(left);
        }
        Assert.True(Level(-1) < .75 * Level(1));
    }

    [Fact(DisplayName = "casque : deux voies ordinaires gardent leur niveau, et chaque oreille entend les deux")]
    public void CrossfeedKeepsTheLevel()
    {
        Crossfeed crossfeed = new(Rate);
        double same = 0, near = 0, far = 0;
        for (int i = 0; i < 9600; i++)
        {
            double x = Math.Sin(2 * Math.PI * 500 * i / Rate), l = x, r = x;
            crossfeed.Process(ref l, ref r);
            Assert.Equal(l, r, 9);
            same += l * l;
        }
        crossfeed.Clear();
        for (int i = 0; i < 9600; i++)
        {
            double l = Math.Sin(2 * Math.PI * 500 * i / Rate), r = 0;
            crossfeed.Process(ref l, ref r);
            (near, far) = (near + l * l, far + r * r);
        }
        Assert.InRange(Math.Sqrt(2 * same / 9600), .8, 1.25);
        Assert.InRange(Math.Sqrt(far / near), .3, .95);
    }

    [Fact(DisplayName = "habitacle : tourner la tête déplace les sons, une coque fermée étouffe l'aigu, une monoplace le laisse entrer")]
    public void CockpitFollowsTheHead()
    {
        PlateMaterial shell = new ContactSoundSpec().Panel;
        Vector3 head = new(-.1f, .35f, 1), wheel = new(-1.3f, -.8f, .05f);
        (double Left, double Right) Play(double open, double hz, Vector3 right, Vector3 facing)
        {
            CockpitSound cockpit = new(Rate, new(1.9, 1.4, 1.02, open), in shell, 1);
            cockpit.Set(0, wheel, head, right, facing, headphones: true, snap: true);
            double l = 0, r = 0;
            for (int i = 0; i < Rate / 2; i++)
            {
                cockpit.Add(0, Math.Sin(2 * Math.PI * hz * i / Rate));
                cockpit.Step(0, 0, out double left, out double heard);
                (l, r) = (l + left * left, r + heard * heard);
            }
            return (Math.Sqrt(l), Math.Sqrt(r));
        }
        // Roue arrière droite, monoplace : à droite, puis à gauche quand on se retourne.
        var ahead = Play(1, 3000, -Vector3.UnitY, Vector3.UnitX);
        var back = Play(1, 3000, Vector3.UnitY, -Vector3.UnitX);
        Assert.True(ahead.Right > 1.5 * ahead.Left, $"droit devant : {ahead}");
        Assert.True(back.Left > 1.5 * back.Right, $"retourné : {back}");
        double Dulling(double open) => Play(open, 4000, -Vector3.UnitY, Vector3.UnitX).Right / Play(open, 80, -Vector3.UnitY, Vector3.UnitX).Right;
        Assert.True(Dulling(0) < .6 * Dulling(1));
    }

    [Theory(DisplayName = "casque : reconnu au nom du périphérique")]
    [InlineData("Casque (Realtek(R) Audio)", true)]
    [InlineData("Headphones (WH-1000XM4)", true)]
    [InlineData("Écouteurs (AirPods Pro)", true)]
    [InlineData("Haut-parleurs (Realtek(R) Audio)", false)]
    [InlineData("Audio à distance", false)]
    [InlineData(null, false)]
    public void KnowsHeadphones(string? device, bool headphones) => Assert.Equal(headphones, HeadphoneNames.Matches(device));

    [Fact(DisplayName = "casque : le choix se garde dans audio.json, écrit en toutes lettres")]
    public void ChoiceIsKept()
    {
        string folder = Directory.CreateTempSubdirectory("audio-").FullName;
        try
        {
            Assert.Equal(SoundOutput.Auto, AudioSettings.Load(folder).Output);
            Assert.True(new AudioSettings(Output: SoundOutput.Headphones).Save(folder));
            Assert.Contains("Headphones", File.ReadAllText(Path.Combine(folder, "audio.json")));
            Assert.Equal(SoundOutput.Headphones, AudioSettings.Load(folder).Output);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact(DisplayName = "contacts calculés : les anciens pneus se taisent, les niveaux de l'utilisateur passent")]
    public void OldTiresAreSilent()
    {
        AudioWheelState wheel = new(true, true, default, 2, 8, 3000, SurfaceType.TarmacDry, new(1, 0, 0, 0));
        AudioVehicleState car = new(0, 0, true, true, true, 3000, 8000, 0, 0, false, default, default, wheel, wheel, wheel, wheel);
        double Tires(bool elsewhere)
        {
            CarSynth voice = new(new AudioProfile(), Rate) { ContactsElsewhere = elsewhere };
            voice.SetVehicle(in car);
            double sum = 0;
            for (int i = 0; i < Rate; i++) { voice.NextSample(out float l, out _); sum += l * l; }
            return Math.Sqrt(sum / Rate);
        }
        Assert.True(Tires(false) > .01 && Tires(true) < 1e-3, $"avant {Tires(false):0.0000}, calculés {Tires(true):0.0000}");

        RecordingAudioBackend backend = new();
        ContactQueue queue = new(1000);
        AudioRuntime runtime = new(backend, new AudioProfile()) { Settings = new AudioSettings(WheelImpactsEnabled: false, DrivingSoundVolumeDb: -6f) };
        runtime.Update(null, 0, new SimulationAudioEventQueue(), new AudioListener(default, Vector3.UnitX, Vector3.UnitZ, default), .016f, contacts: queue);
        Assert.Same(queue, backend.Contacts);
        Assert.Equal((0f, 1f), (backend.ContactGains.Bumps, backend.ContactGains.Body));
        Assert.Equal(.5012f, backend.ContactGains.Tires, 3);
    }

    private static void Hear(SoundPath path, Func<int, double> input, double[] left, double[] right)
    {
        SpatialSource source = new(Rate, 1) { Headphones = true };
        source.Set(0, in path);
        source.Snap();
        for (int i = 0; i < left.Length; i++) source.Next(input(i), 0, 1, 1, out left[i], out right[i]);
    }

    private static int First(double[] x) => Array.FindIndex(x, v => Math.Abs(v) > .02);
    private static double Rms(double[] x) => Math.Sqrt(x.Skip(x.Length / 2).Average(v => v * v));
}
