using System.Numerics;
using System.Text.Json;
using RacingGame.Physics.Track;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Sons de la voiture hors moteur (<c>audio.carSynth</c>), leur place dans l'espace et la vie du moteur.</summary>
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

    [Fact(DisplayName = "passage de rapport : le régime passe sous sa cible puis oscille, plus vite sur un rapport long ; rigide sans élasticité")]
    public void ShiftRebound()
    {
        double[] short_ = Shift(new CarSynthSpec(), 2.35, 1.85), long_ = Shift(new CarSynthSpec(), 1.5, 1.25);
        foreach (double[] x in new[] { short_, long_ })
        {
            Assert.True(x.Min() is > -900 and < -200, $"creux {x.Min():0}");
            Assert.True(x.Skip(Array.IndexOf(x, x.Min())).Max() > 100, "pas de remontée au-dessus de la cible");
            Assert.True(Math.Abs(x[^1]) < 60, $"écart final {x[^1]:0}");
        }
        Assert.True(Period(long_) < .8 * Period(short_));
        Assert.True(Shift(new CarSynthSpec { ShaftHz = 0 }, 2.35, 1.85).Min() > -20);
    }

    [Fact(DisplayName = "passage de rapport : point mort et embrayage ouvert suivent la physique sans rebond")]
    public void OpenDriveline()
    {
        DrivelineFeel feel = new(Rate);
        CarSynthSpec spec = new();
        foreach (var (gear, input) in new[] { (0, 0.0), (1, 500.0) })
            for (int i = 0; i < Rate / 2; i++)
            {
                double rpm = 3000 + 6000.0 * i / Rate;
                feel.Step(spec, rpm, input, gear, gear, false);
                if (i > Rate / 50) Assert.True(Math.Abs(feel.Rpm - rpm) < 40, $"{feel.Rpm:0} au lieu de {rpm:0}");
            }
    }

    [Fact(DisplayName = "lever de pied et remise des gaz : l'arbre traverse son jeu, cogne puis fait osciller le régime")]
    public void ThrottleSnatch()
    {
        DrivelineFeel feel = new(Rate);
        CarSynthSpec spec = new();
        (double Swing, int Knocks) Snatch(double from, double to)
        {
            feel.Clear();
            double low = 0, high = 0;
            int knocks = 0;
            for (int i = 0; i < Rate * 3; i++)
            {
                feel.Step(spec, 7000, 7000, 3, 1.85, false, i < Rate ? from : to);
                if (i < Rate) continue;
                if (feel.Knock > 0) knocks++;
                (low, high) = (Math.Min(low, feel.Rpm - 7000), Math.Max(high, feel.Rpm - 7000));
            }
            Assert.True(Math.Abs(feel.Rpm - 7000) < 5 && Math.Abs(feel.TorqueNm - to) < 10, $"{feel.Rpm:0} tr/min, {feel.TorqueNm:0} Nm après 2 s");
            return (high - low, knocks);
        }
        var lift = Snatch(400, -80);
        var stab = Snatch(-80, 400);
        Assert.True(lift is { Swing: > 100 and < 700, Knocks: > 0 and < 12 }, $"lever de pied {lift}");
        Assert.True(stab is { Swing: > 100 and < 700, Knocks: > 0 and < 12 }, $"remise des gaz {stab}");
        Assert.True(Snatch(400, 380).Swing < 40);
    }

    [Fact(DisplayName = "vilebrequin : le régime tremble sous les explosions inégales ; régulier sans le réglage")]
    public void CrankShake()
    {
        double Deviation(double shake)
        {
            EngineSynthCore core = new(new EngineSynthSpec { Pops = 0, CrankShake = shake, CycleJitter = .4 }, Rate, 1200, 8500);
            DrivelineFeel feel = new(Rate);
            CarSynthSpec spec = new();
            double sum = 0, square = 0;
            for (int i = 0; i < Rate * 2; i++)
            {
                feel.Step(spec, 7000, 7000, 4, 1.5, false, 400, core.Push);
                core.Step(feel.Rpm, 1, false, out _);
                if (i < Rate) continue;
                sum += feel.Rpm;
                square += feel.Rpm * feel.Rpm;
            }
            double mean = sum / Rate;
            Assert.True(Math.Abs(mean - 7000) < 20, $"régime moyen {mean:0}");
            return Math.Sqrt(Math.Max(0, square / Rate - mean * mean));
        }
        double shaken = Deviation(.3);
        Assert.True(shaken is > 3 and < 40, $"écart type {shaken:0.0} tr/min");
        Assert.True(Deviation(0) < .01);
    }

    [Fact(DisplayName = "passage de rapport : le couple de la boîte bat avec l'arbre, puis se calme")]
    public void ShiftShake()
    {
        DrivelineFeel feel = new(Rate);
        CarSynthSpec spec = new();
        double early = 0, late = 0;
        for (int i = 0; i < Rate * 6 / 5; i++)
        {
            bool shifted = i > Rate / 10;
            double rpm = shifted ? 6800 : 8300;
            feel.Step(spec, rpm, rpm, shifted ? 4 : 3, shifted ? 1.5 : 1.85, false, 400);
            if (i > Rate / 4 && i < Rate / 2) early = Math.Max(early, Math.Abs(feel.Shake));
            if (i > Rate) late = Math.Max(late, Math.Abs(feel.Shake));
        }
        Assert.True(early > .3 && late < .1, $"début {early:0.00}, fin {late:0.00}");
    }

    /// <summary>Écart à la cible (tr/min) après l'engagement : coupure, point mort, puis nouveau rapport, comme la physique les publie.</summary>
    private static double[] Shift(CarSynthSpec spec, double from, double to)
    {
        const double top = 8300;
        double target = top * to / from, rpm = top;
        DrivelineFeel feel = new(Rate);
        double[] gap = new double[Rate];
        for (int i = -Rate / 5; i < gap.Length; i++)
        {
            double t = (double)i / Rate;
            int gear = t < .02 ? 1 : t < .07 ? 0 : 2;
            if (t > 0) rpm = Math.Max(target, rpm - 12000.0 / Rate);
            feel.Step(spec, rpm, t < .07 ? top : target, gear, gear == 0 ? 0 : gear == 1 ? from : to, t is > 0 and < .13);
            if (i >= 0) gap[i] = feel.Rpm - target;
        }
        return gap;
    }

    /// <summary>Durée entre le premier creux et le suivant, prise au retour de la montée.</summary>
    private static double Period(double[] x)
    {
        int low = Array.IndexOf(x, x.Min()), up = low;
        while (x[up] < 0) up++;
        while (x[up] >= 0) up++;
        return (double)(up - low) / Rate;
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

    [Fact(DisplayName = "vie du moteur : l'antipatinage saute des allumages, le froid change le timbre, la coque parle seule dans l'habitacle")]
    public void EngineLife()
    {
        static double[] Run(Action<EngineSynthSpec> tune, double keep = 1, double warmth = 1, bool cabin = false, double load = 1)
        {
            EngineSynthSpec spec = new() { Pops = 0, CycleJitter = 0 };
            tune(spec);
            EngineSynthCore core = new(spec, Rate, 1200, 8500) { TractionKeep = keep, Warmth = warmth };
            double[] x = new double[Rate];
            for (int i = 0; i < 2 * Rate; i++)
            {
                double outside = core.Step(6000, load, false, out double inside);
                if (i >= Rate) x[i - Rate] = cabin ? inside : outside;
            }
            return x;
        }

        // Allumages sautés : le niveau d'un cycle à l'autre varie bien plus qu'avec le papillon seul.
        double skipping = Spread(Run(s => s.TractionSkip = 1, keep: .6, load: .6)), throttled = Spread(Run(s => s.TractionSkip = 0, keep: .6, load: .6));
        Assert.True(skipping > 1.5 * throttled, $"variation {skipping:0.000} contre {throttled:0.000}");

        double[] hot = Run(_ => { }), cold = Run(_ => { }, warmth: 0);
        Assert.True(hot.Zip(cold, (a, b) => Math.Abs(a - b)).Max() > .05);
        Assert.True(Rms(Run(s => (s.CabinExhaust, s.IntakeLevel, s.CabinStructure) = (0, 0, 1), cabin: true)) >
            5 * Rms(Run(s => (s.CabinExhaust, s.IntakeLevel, s.CabinStructure) = (0, 0, 0), cabin: true)));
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

    /// <summary>Écart type du niveau par tranches de 20 ms (un cycle à 6000 tr/min), rapporté à la moyenne.</summary>
    private static double Spread(double[] x)
    {
        double[] levels = x.Chunk(960).Select(Rms).ToArray();
        double mean = levels.Average();
        return Math.Sqrt(levels.Average(v => (v - mean) * (v - mean))) / mean;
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
