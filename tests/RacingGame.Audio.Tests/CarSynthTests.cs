using System.Numerics;
using System.Text.Json;
using RacingGame.Physics.Track;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Sons de la voiture hors moteur (<c>audio.carSynth</c>) et leur place dans l'espace.</summary>
public sealed class CarSynthTests
{
    private const int Rate = 48000;

    [Fact(DisplayName = "voiture synthétisée : clés et bornes vérifiées, identiques à celles du schéma")]
    public void Parse()
    {
        Assert.Equal(1.2, Read("""{ "gearWhine": 1.2 }""").GearWhine);
        Assert.Throws<InvalidDataException>(() => Read("""{ "gearWhine": 5 }"""));
        Assert.Throws<InvalidDataException>(() => Read("""{ "unknown": 1 }"""));
        Assert.Throws<InvalidDataException>(() => Read("[]"));

        string file = Path.Combine(Path.GetDirectoryName(TestPaths.VehicleManifest("porsche_992_gt3_cup"))!, "..", "vehicle.schema.json");
        using JsonDocument schema = JsonDocument.Parse(File.ReadAllText(file));
        JsonElement keys = Find(schema.RootElement, "carSynth")!.Value.GetProperty("properties");
        Assert.Equal(CarSynthSpec.Fields.Select(f => (f.Key, f.Min, f.Max)).Order(),
            keys.EnumerateObject().Select(k => (k.Name, k.Value.GetProperty("minimum").GetDouble(), k.Value.GetProperty("maximum").GetDouble())).Order());
    }

    [Fact(DisplayName = "voiture synthétisée : les pignons chantent à leur fréquence d'engrènement et plus fort sous le couple")]
    public void GearWhine()
    {
        CarSynthSpec spec = new() { GearTeeth = 50, FinalWhine = 0, GearRattle = 0 };
        GearboxRatios box = new([3, 2, 1.5], 3, 4);
        double[] Whine(int gear, double torque)
        {
            TransmissionSynth gears = new(Rate);
            double[] x = new double[Rate];
            for (int i = 0; i < Rate / 2; i++) gears.Step(spec, box, 6000, gear, torque);
            for (int i = 0; i < x.Length; i++) x[i] = gears.Step(spec, box, 6000, gear, torque);
            return x;
        }
        // 6000 tr/min, rapport 1,5 : pignon menant de 20 dents, 100 tours par seconde, 2000 Hz.
        double[] third = Whine(3, 400);
        Assert.True(Magnitude(third, 2000) > 10 * Magnitude(third, 2150));
        Assert.True(Rms(third) > 2.5 * Rms(Whine(3, 0)));
        Assert.Equal(0, Rms(Whine(0, 0)), 4);
    }

    [Fact(DisplayName = "voiture synthétisée : la glisse, la vitesse, les bosses et le passage de rapport s'entendent")]
    public void Driving()
    {
        double still = Drive(new CarSoundState()), rolling = Drive(Car(40, 0, .02)), sliding = Drive(Car(40, 8, .02)), fast = Drive(Car(80, 0, .02)), rough = Drive(Car(40, 0, .8));
        Assert.Equal(0, still, 4);
        Assert.True(rolling > 1e-3);
        Assert.True(fast > 2 * rolling, $"vitesse : {fast} contre {rolling}");
        Assert.True(sliding > 3 * rolling, $"glisse : {sliding} contre {rolling}");
        Assert.True(rough > 1.3 * rolling, $"bosses : {rough} contre {rolling}");
        Assert.True(Drive(new CarSoundState(), shift: true) > 10 * Math.Max(still, 1e-5), "passage de rapport muet");
    }

    [Fact(DisplayName = "voiture synthétisée : voix muette à l'arrêt, bornée sur des entrées invalides, sans allocation au rendu")]
    public void Voice()
    {
        CarSynth voice = new(new AudioProfile(), Rate);
        Assert.Equal(0, Peak(voice, Rate / 4), 4);

        AudioWheelState broken = new(true, true, default, float.NaN, float.PositiveInfinity, 3000, SurfaceType.TarmacDry);
        voice.SetVehicle(new AudioVehicleState(1, 1, true, true, true, 7000, 8500, 1, 0, false, Vector3.Zero, new Vector3(float.NaN), broken, broken, broken, broken,
            SuspensionSpeedMps: float.NaN, AirSpeedMps: float.PositiveInfinity, Gear: 99, GearboxInputRpm: float.NaN, GearboxTorqueNm: float.NegativeInfinity));
        voice.SetPath(new SoundPath(float.NaN, float.NaN, float.NaN, float.NaN));
        Assert.InRange(Peak(voice, Rate / 4), 0, 1);

        AudioWheelState slides = new(true, true, default, 2, 6, 4000, SurfaceType.TarmacDry);
        voice.SetInteriorView(1);
        voice.SetVehicle(new AudioVehicleState(1, 1, true, true, true, 7000, 8500, 1, 0, false, Vector3.Zero, new Vector3(50, 0, 0), slides, slides, slides, slides,
            Gear: 3, GearboxInputRpm: 7000, GearboxTorqueNm: 400));
        Peak(voice, Rate / 4);
        voice.Shift(down: true);
        long before = GC.GetAllocatedBytesForCurrentThread();
        float peak = Peak(voice, Rate);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.InRange(peak, .05f, 1f);
    }

    [Fact(DisplayName = "son dans l'espace : l'échappement s'assourdit devant la voiture, un mur ajoute une image à la bonne distance")]
    public void Geometry()
    {
        Vector3 exhaust = new(-2, 0, 0);
        SoundPath behind = SpatialModel.Direct(exhaust, new(-12, 0, 0), -Vector3.UnitY, Vector3.UnitX, .7f);
        SoundPath ahead = SpatialModel.Direct(exhaust, new(8, 0, 0), -Vector3.UnitY, Vector3.UnitX, .7f);
        Assert.Equal(behind.DistanceMeters, ahead.DistanceMeters, 3);
        Assert.True(ahead.Gain < .8f * behind.Gain && ahead.Bright01 < .5f * behind.Bright01);

        SoundPath[] paths = new SoundPath[SpatialModel.Paths];
        AudioSurroundings wall = new(5, 1, 0, 0, 0, 0);
        SpatialModel.Fill(paths, Vector3.Zero, Vector3.Zero, new(0, -6, 0), Vector3.UnitX, Vector3.UnitX, in wall, 0, 1);
        // Mur à 5 m à gauche, auditeur à 6 m à droite : 5 + 5 + 6 m.
        Assert.Equal(16, paths[1].DistanceMeters, 3);
        Assert.InRange(paths[1].Gain, .05f, paths[0].Gain);
        Assert.Equal((0f, 0f), (paths[2].Gain, paths[3].Gain));
    }

    [Fact(DisplayName = "son dans l'espace : le trajet retarde le son, une source qui approche monte en hauteur")]
    public void DelayAndDoppler()
    {
        SpatialSource source = new(Rate, 1);
        source.Set(0, new SoundPath(34.3f, 1, 0, 1));
        // Laisse le niveau s'établir, puis une impulsion : 34,3 m font 100 ms.
        for (int i = 0; i < Rate; i++) source.Next(0, 0, 1, 1, out _, out _);
        int peakAt = 0;
        double peak = 0;
        for (int i = 0; i < Rate / 4; i++)
        {
            source.Next(i == 0 ? 1 : 0, 0, 1, 1, out double left, out _);
            if (Math.Abs(left) > peak) (peak, peakAt) = (Math.Abs(left), i);
        }
        Assert.InRange(peakAt, 4798, 4804);

        const double hz = 500, speed = 34.3;
        SpatialSource moving = new(Rate, 1);
        double[] heard = new double[Rate];
        for (int i = 0; i < 2 * Rate; i++)
        {
            double t = (double)i / Rate;
            if (i % 480 == 0) moving.Set(0, new SoundPath((float)(100 - speed * t), 1, 0, 1));
            moving.Next(Math.Sin(2 * Math.PI * hz * t), 0, 1, 1, out double left, out _);
            if (i >= Rate) heard[i - Rate] = left;
        }
        // Un dixième de la vitesse du son : 550 Hz.
        Assert.True(Magnitude(heard, 550) > 5 * Magnitude(heard, 500), "pas d'effet Doppler");
    }

    [Fact(DisplayName = "son dans l'espace : le champ acoustique du circuit donne la distance du mur et le toit")]
    public void Surroundings()
    {
        // Grille de 8 x 8 cellules de 2 m : un mur en béton sur la rangée 6 (y de -8 à -6), un toit partout.
        string directory = AcousticFieldScenarios.Write(fill: d =>
        {
            const int layer = AcousticFieldScenarios.W * AcousticFieldScenarios.H;
            for (int x = 0; x < AcousticFieldScenarios.W; x++) d[5 * layer + 6 * AcousticFieldScenarios.W + x] = (byte)ImpactMaterial.Concrete;
            Array.Fill(d, (byte)16, 2 * layer, layer);
            Array.Fill(d, (byte)255, 3 * layer, layer);
            Array.Fill(d, (byte)20, 4 * layer, layer);
        });
        AcousticField field = AcousticField.Load(directory, null)!;
        SurroundingsProbe probe = new();
        AudioSurroundings found = default;
        for (int i = 0; i < 200; i++) found = probe.Update(field, new Vector3(18, -13, 0), Vector3.UnitX, .02f);
        // Voiture vers +x, à y = -13 : mur à gauche (+y), à 5 m, au pas de la recherche près.
        Assert.InRange(found.LeftMeters, 4.5f, 6.5f);
        Assert.InRange(found.Left01, .9f, 1f);
        Assert.Equal(0, found.Right01, 3);
        Assert.Equal(5, found.RoofMeters, 2);
        Assert.True(found.Roof01 > .8f);
        Assert.Equal(default, probe.Update(null, Vector3.Zero, Vector3.UnitX, .02f));
    }

    private static CarSoundState Car(double speed, double slide, double shake)
    {
        TireSoundState tire = new(Math.Clamp((slide - 1.5) / 6.5, 0, 1), slide, 1, 1, 0);
        return new CarSoundState { SpeedMps = speed, AirMps = speed, ShakeMps = shake, FrontLeft = tire, FrontRight = tire, RearLeft = tire, RearRight = tire };
    }

    private static double Drive(CarSoundState state, bool shift = false)
    {
        CarSoundCore core = new(new CarSynthSpec(), GearboxRatios.Default, Rate);
        if (shift) core.Shift(1, down: false);
        double[] x = new double[Rate];
        double shake = state.ShakeMps;
        for (int i = 0; i < 2 * Rate; i++)
        {
            // La suspension travaille par à-coups, dix fois par seconde.
            state.ShakeMps = shake * Math.Abs(Math.Sin(2 * Math.PI * 5 * i / Rate));
            core.Step(in state);
            if (i >= Rate || shift) x[i % Rate] += core.CabinLeft;
        }
        return Rms(x);
    }

    private static CarSynthSpec Read(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return CarSynthSpec.Parse(document.RootElement);
    }

    private static JsonElement? Find(JsonElement e, string name)
    {
        if (e.ValueKind != JsonValueKind.Object) return null;
        if (e.TryGetProperty(name, out JsonElement found) && found.ValueKind == JsonValueKind.Object) return found;
        foreach (JsonProperty p in e.EnumerateObject())
            if (Find(p.Value, name) is { } inner) return inner;
        return null;
    }

    private static double Magnitude(double[] x, double hz)
    {
        Complex sum = Complex.Zero;
        for (int i = 0; i < x.Length; i++) sum += x[i] * Complex.FromPolarCoordinates(1, -2 * Math.PI * hz * i / Rate);
        return sum.Magnitude / x.Length;
    }

    private static double Rms(double[] x) => Math.Sqrt(x.Sum(v => v * v) / x.Length);

    private static float Peak(CarSynth voice, int samples)
    {
        float peak = 0;
        for (int i = 0; i < samples; i++)
        {
            voice.NextSample(out float left, out float right);
            Assert.True(float.IsFinite(left) && float.IsFinite(right));
            peak = Math.Max(peak, Math.Max(Math.Abs(left), Math.Abs(right)));
        }
        return peak;
    }
}
