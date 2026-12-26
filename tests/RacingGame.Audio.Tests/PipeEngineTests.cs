using System.Text.Json;
using RacingGame.Physics.Configuration;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>
/// Moteur à tubes : niveaux de ses cinq sorties sur une conduite écrite d'avance, avec le bloc <c>audio.pipeEngine</c> de chaque
/// voiture et quelques réglages qu'aucune n'emploie, et des réglages sûrs. La référence (<c>Son/pipe-drive.json</c>) a été relevée
/// quand le modèle avait encore sa marche autonome, dont l'identité au simulateur keir.is/revving (@probabletrain), échantillon par
/// échantillon, est prouvée à la révision git 16597596 ; depuis, les détonations ont été refaites (<c>DetonationTests</c>). Après un changement voulu du son, la récrire en donnant son chemin à la
/// variable <c>RACINGGAME_PIPE_REFERENCE</c>.
/// </summary>
public sealed class PipeEngineTests
{
    private const int Rate = 48000, BlocksPerLevel = 38, Levels = 70;

    private static readonly (string Name, string Car, Action<PipeEngineSpec> Tune)[] Settings =
    [
        ("porsche_992_gt3_cup", "porsche_992_gt3_cup", _ => { }),
        ("2024_porsche_992_gt3_r", "2024_porsche_992_gt3_r", _ => { }),
        ("mercedes_amg_gt3", "mercedes_amg_gt3", _ => { }),
        ("indycar_2026_road", "indycar_2026_road", _ => { }),
        ("compléments", "porsche_992_gt3_cup", s =>
        {
            s.Realism = PipeRealism.Suggested();
            // Venus après la référence : ContactSoundTests les couvre.
            s.Realism.Buzz = s.Realism.Microphone = 0;
        }),
        ("vent à ciel ouvert", "indycar_2026_road", s => s.Wind = 1),
        ("compresseur", "mercedes_amg_gt3", s => (s.Induction, s.Boost) = (PipeInduction.Supercharger, .7)),
        ("pompage", "indycar_2026_road", s => s.BlowOff = PipeBlowOff.Flutter),
        ("came, clapet et détonations graves", "2024_porsche_992_gt3_r",
            s => (s.HighCamRpm, s.Valve, s.ValveColdSeconds, s.PopTone, s.Pops) = (6000, PipeValve.Auto, 1, -.3, 1))
    ];

    public static TheoryData<string> Cases()
    {
        TheoryData<string> names = [];
        foreach ((string name, _, _) in Settings) names.Add(name);
        return names;
    }

    [Theory(DisplayName = "moteur à tubes : même niveau de chaque sortie que la référence, dixième de seconde par dixième de seconde")]
    [MemberData(nameof(Cases))]
    public void SameAsReference(string name)
    {
        double[][] heard = Play(name);
        if (Environment.GetEnvironmentVariable("RACINGGAME_PIPE_REFERENCE") is { Length: > 0 } path)
        {
            Store(path, name, heard);
            return;
        }
        using Stream stream = typeof(PipeEngineTests).Assembly.GetManifestResourceStream("pipe-drive.json")!;
        using JsonDocument reference = JsonDocument.Parse(stream);
        double[][] levels = reference.RootElement.GetProperty(name).Deserialize<double[][]>()!;
        Assert.Equal(levels.Length, heard.Length);
        for (int k = 0; k < levels.Length; k++)
            for (int output = 0; output < 5; output++)
                Assert.True(Math.Abs(heard[k][output] - levels[k][output]) <= 1e-5 + 1e-4 * levels[k][output],
                    $"tranche {k}, sortie {output} : {heard[k][output]:0.000000} au lieu de {levels[k][output]:0.000000}");
    }

    [Fact(DisplayName = "moteur à tubes : aucune allocation en marche")]
    public void NoAllocation()
    {
        PipeEngineSpec spec = new() { Induction = PipeInduction.Turbo, GearWhine = 1 };
        PipeEngine engine = new(spec, Rate);
        engine.Follow(new Script(spec));
        float[][] outputs = Outputs();
        void Run(int blocks)
        {
            for (int i = 0; i < blocks; i++) engine.Process(outputs[0], outputs[1], outputs[2], outputs[3], outputs[4]);
        }
        Run(600);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Run(1200);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(outputs[0].All(float.IsFinite));
    }

    [Fact(DisplayName = "moteur à tubes : réglages relus à l'identique, valeurs et clés invalides refusées")]
    public void SpecRoundTrip()
    {
        PipeEngineSpec spec = new() { Name = "essai", BankAngleDeg = 180, Induction = PipeInduction.Supercharger, InputTeeth = [13, 17, 20, 24, 24, 28] };
        Assert.Equal(spec.ToJson(), PipeEngineSpec.Parse(spec.ToJson()).ToJson());
        foreach (string wrong in new[] { """{ "unknown": 1 }""", """{ "firing": [] }""", """{ "firing": [{ "angle": 0, "bank": 2 }] }""", """{ "popPitch": 0 }""", """{ "bankAngleDeg": 200 }""",
            """{ "inputTeeth": [13] }""", """{ "redlineRpm": 500 }""", """{ "induction": "moon" }""", """{ "cycleDeg": 360 }""" })
            Assert.Throws<InvalidDataException>(() => PipeEngineSpec.Parse(wrong));
    }

    [Fact(DisplayName = "moteur à tubes : chaque réglage du sifflement de la boîte agit sur ce qu'il annonce")]
    public void GearWhineSettings()
    {
        // Arbre de sortie à 40 tours par seconde (sous le régime de référence) et entrée à 80 : pont à 600 Hz, pignon d'entrée à 1 600 Hz.
        const double final = 600, input = 1600;
        double Heard(double hz, Action<PipeEngineSpec>? tune = null, double turns = 40, double torque = 300) => Magnitude(Whine(tune, turns, torque), hz);
        double reference = Heard(final);
        Assert.True(reference > 1e-3, $"pont muet : {reference}");
        void Near(double expected, double heard, string what) => Assert.True(Math.Abs(heard - expected) < .03 * expected + .01 * reference, $"{what} : {heard / reference:0.000} au lieu de {expected / reference:0.000}");

        Near(2 * reference, Heard(final, s => s.GearWhineFinal = 2), "niveau du pont");
        Near(0, Heard(final, s => s.GearWhineFinal = 0), "pont coupé");
        Near(2 * Heard(input), Heard(input, s => s.GearWhineInput *= 2), "niveau de l'entrée");
        Near(2 * Heard(final * 1.12), Heard(final * 1.12, s => s.GearWhineSecond *= 2), "seconde note");
        Near(0, Heard(2 * final, s => s.GearWhineHarmonics = 0), "note pure");
        Near(0, Heard(final, s => s.FinalTeeth = 20), "ancienne hauteur");
        Assert.True(Heard(800, s => s.FinalTeeth = 20) > .5 * reference, "la hauteur ne suit pas les dents");
        Near(.5 * reference, Heard(final, s => s.GearWhineOutside *= .5), "part du dehors");
        Assert.True(Heard(final, s => s.GearWhineCase = 0) < .9 * reference, "résonances");

        // Vitesse : cube de 40 / 68, puis niveau constant sans montée, puis plafond.
        Near(reference / Math.Pow(40 / 68.0, 3), Heard(final, s => s.GearWhineRise = 0), "montée");
        Near(reference / Math.Pow(40 / 68.0, 3), Heard(final, s => s.GearWhineFullRps = 40), "régime de référence");
        Near(2 * Heard(1500, s => s.GearWhineCeiling = .5, 100), Heard(1500, s => s.GearWhineCeiling = 1, 100), "plafond");

        // Couple.
        Near(.39 / .03 * Heard(final, null, 40, 0), Heard(final, s => s.GearWhineFree = .39, 40, 0), "sans couple");
        Assert.True(Heard(final, s => s.GearWhineOverrun = 1, 40, -300) > 1.8 * Heard(final, null, 40, -300), "au lâcher");

        // Souffle entre les notes ; tremblement : l'énergie quitte la note.
        double Between(Action<PipeEngineSpec> tune) => Enumerable.Range(0, 20).Average(k => Heard(620 + 2 * k, tune));
        Assert.True(Between(s => s.GearWhineBreath = 5) > 3 * Between(s => s.GearWhineBreath = 1), "souffle");
        Assert.True(Heard(final + 40, s => s.GearWhineWobble = 2) > 3 * Heard(final + 40), "tremblement");
    }

    [Fact(DisplayName = "moteur à tubes : un clapet fermé dès le départ étouffe l'échappement")]
    public void ClosedValve()
    {
        double Loud(PipeValve valve)
        {
            PipeEngineSpec spec = new() { Muffler = .1, Valve = valve, Pops = 0, Wind = 0 };
            PipeEngine engine = new(spec, Rate);
            engine.Follow(new Geared(5000, 300));
            float[][] outputs = Outputs();
            double sum = 0;
            for (int block = 0; block < 200; block++)
            {
                engine.Process(outputs[0], outputs[1], outputs[2], outputs[3], outputs[4]);
                if (block >= 100) foreach (float x in outputs[2]) sum += (double)x * x;
            }
            return Math.Sqrt(sum);
        }
        Assert.True(Loud(PipeValve.Closed) < .7 * Loud(PipeValve.Open), $"fermé {Loud(PipeValve.Closed):0.00}, ouvert {Loud(PipeValve.Open):0.00}");
    }

    [Fact(DisplayName = "moteur à tubes : le schéma et le lecteur ont les mêmes bornes pour le sifflement de la boîte")]
    public void GearWhineBounds()
    {
        string file = Path.Combine(Path.GetDirectoryName(TestPaths.VehicleManifest("porsche_992_gt3_cup"))!, "..", "vehicle.schema.json");
        using JsonDocument schema = JsonDocument.Parse(File.ReadAllText(file));
        JsonElement keys = Find(schema.RootElement, "pipeEngine")!.Value.GetProperty("properties");
        string[] added = [.. JsonDocument.Parse(new PipeEngineSpec().ToJson()).RootElement.EnumerateObject().Select(p => p.Name)
            .Where(n => n.StartsWith("gearWhine", StringComparison.Ordinal) && n is not ("gearWhine" or "gearWhineInput"))];
        Assert.Equal(12, added.Length);
        foreach (string key in added)
        {
            double min = keys.GetProperty(key).GetProperty("minimum").GetDouble(), max = keys.GetProperty(key).GetProperty("maximum").GetDouble();
            string With(double value) => $"{{ \"{key}\": {value.ToString(System.Globalization.CultureInfo.InvariantCulture)} }}";
            PipeEngineSpec.Parse(With(min));
            PipeEngineSpec.Parse(With(max));
            Assert.Throws<InvalidDataException>(() => PipeEngineSpec.Parse(With(min - .01)));
            Assert.Throws<InvalidDataException>(() => PipeEngineSpec.Parse(With(max + .01)));
        }

        static JsonElement? Find(JsonElement node, string name)
        {
            if (node.ValueKind != JsonValueKind.Object) return null;
            if (node.TryGetProperty(name, out JsonElement found) && found.ValueKind == JsonValueKind.Object) return found;
            foreach (JsonProperty child in node.EnumerateObject()) if (Find(child.Value, name) is { } inner) return inner;
            return null;
        }
    }

    /// <summary>Une demi-seconde du sifflement seul, au dehors : le même moteur avec et sans lui.</summary>
    private static double[] Whine(Action<PipeEngineSpec>? tune, double turns, double torque)
    {
        double[] Play(double level)
        {
            PipeEngineSpec spec = new() { Gears = [2], FinalTeeth = 15, InputTeeth = [20], GearWhine = level, GearWhineWobble = 0, Pops = 0, Wind = 0 };
            tune?.Invoke(spec);
            PipeEngine engine = new(spec, Rate);
            engine.Follow(new Geared(turns * 120, torque));
            float[][] outputs = Outputs();
            double[] bay = new double[Rate / 2];
            for (int at = -Rate / 4 / PipeEngine.BlockSize * PipeEngine.BlockSize; at < bay.Length; at += PipeEngine.BlockSize)
            {
                engine.Process(outputs[0], outputs[1], outputs[2], outputs[3], outputs[4]);
                for (int i = 0; i < PipeEngine.BlockSize; i++) if (at + i >= 0 && at + i < bay.Length) bay[at + i] = outputs[4][i];
            }
            return bay;
        }
        double[] with = Play(1), without = Play(0);
        return [.. with.Zip(without, (a, b) => a - b)];
    }

    private static double Magnitude(double[] x, double hz)
    {
        double re = 0, im = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double window = .5 - .5 * Math.Cos(2 * Math.PI * i / x.Length), phase = 2 * Math.PI * hz * i / Rate;
            (re, im) = (re + x[i] * window * Math.Cos(phase), im + x[i] * window * Math.Sin(phase));
        }
        return Math.Sqrt(re * re + im * im) * 4 / x.Length;
    }

    /// <summary>Premier rapport engagé, régime et couple tenus.</summary>
    private sealed class Geared : PipeDrive
    {
        public Geared(double rpm, double torque) =>
            (Rpm, InputRpm, ShaftTorqueNm, Gear, Combustion01, Throttle01, CrankDeg, Running) = (rpm, rpm, torque, 1, 1, 1, -1, true);

        public override void Next() { }
    }

    /// <summary>Niveaux efficaces par tranche : gauche, droite, échappement, écart des sorties, compartiment moteur.</summary>
    private static double[][] Play(string name)
    {
        (PipeEngine engine, PipeEngineSpec spec) = Build(name);
        engine.Follow(new Script(spec));
        engine.Rephase();
        float[][] outputs = Outputs();
        double[][] levels = new double[Levels][];
        for (int k = 0, block = 0; k < Levels; k++)
        {
            double[] sums = new double[5];
            for (int b = 0; b < BlocksPerLevel; b++, block++)
            {
                // Retour de flamme demandé par le jeu, au lâcher.
                if (block == 42 * BlocksPerLevel) engine.Pop(.8);
                engine.Process(outputs[0], outputs[1], outputs[2], outputs[3], outputs[4]);
                for (int o = 0; o < 5; o++)
                    foreach (float x in outputs[o]) sums[o] += (double)x * x;
            }
            levels[k] = [.. sums.Select(s => Math.Sqrt(s / (BlocksPerLevel * PipeEngine.BlockSize)))];
        }
        return levels;
    }

    private static float[][] Outputs() => [.. Enumerable.Range(0, 5).Select(_ => new float[PipeEngine.BlockSize])];

    private static (PipeEngine Engine, PipeEngineSpec Spec) Build(string name)
    {
        (_, string car, Action<PipeEngineSpec> tune) = Settings.Single(s => s.Name == name);
        VehiclePackageDefinition package = VehicleConfigLoader.LoadPackage(TestPaths.VehicleManifest(car));
        AudioProfile profile = AudioProfile.FromVehicle(package.Audio).WithPowertrain(package.Physics);
        PipeEngineSpec spec = PipeEngineVoice.Fit(profile.PipeEngine!, profile);
        tune(spec);
        return (new PipeEngine(spec, Rate), spec);
    }

    private static void Store(string path, string name, double[][] levels)
    {
        Dictionary<string, double[][]> all = File.Exists(path) ? JsonSerializer.Deserialize<Dictionary<string, double[][]>>(File.ReadAllText(path))! : [];
        all[name] = [.. levels.Select(k => k.Select(x => double.Parse(x.ToString("G8", System.Globalization.CultureInfo.InvariantCulture),
            System.Globalization.CultureInfo.InvariantCulture)).ToArray())];
        File.WriteAllText(path, "{\n" + string.Join(",\n", all.Select(c => $"  {JsonSerializer.Serialize(c.Key)}: {JsonSerializer.Serialize(c.Value)}")) + "\n}\n");
    }

    /// <summary>
    /// Sept secondes de conduite : ralenti, montée en charge, passage avec coupure, cylindre faible, lâcher, coup de gaz au point
    /// mort, moteur coupé.
    /// </summary>
    internal sealed class Script(PipeEngineSpec spec) : PipeDrive
    {
        private long _sample;
        private double _angle;

        public override void Next()
        {
            double t = _sample++ / (double)Rate, idle = spec.IdleRpm, top = spec.RedlineRpm, torque = spec.PeakTorqueNm;
            static double Ramp(double t, double from, double to, double a, double b) => a + (b - a) * Math.Clamp((t - from) / (to - from), 0, 1);
            double rpm, load, pedal, boost = 0, shaft = 0, speed;
            int gear;
            bool cut = false;
            if (t < 1) (rpm, load, pedal, gear, speed) = (idle * (1 + .02 * Math.Sin(2 * Math.PI * 3 * t)), .08, 0, 0, 0);
            else if (t < 2.5) (rpm, load, pedal, gear, speed, shaft, boost) = (Ramp(t, 1, 2.5, 2.5 * idle, .97 * top), 1, 1, 2, Ramp(t, 1, 2.5, 10, 45), .8 * torque, Ramp(t, 1, 1.6, 0, 1));
            else if (t < 2.6) (rpm, load, pedal, gear, speed, shaft, boost, cut) = (Ramp(t, 2.5, 2.6, .97 * top, .75 * top), 1, 1, 3, 45, -50, 1, true);
            else if (t < 3.8) (rpm, load, pedal, gear, speed, shaft, boost) = (Ramp(t, 2.6, 3.8, .75 * top, .95 * top), 1, 1, 3, Ramp(t, 2.6, 3.8, 45, 70), .8 * torque, 1);
            else if (t < 5.5) (rpm, load, pedal, gear, speed, shaft, boost) = (Ramp(t, 3.8, 5.5, .95 * top, .45 * top), 0, 0, 3, Ramp(t, 3.8, 5.5, 70, 40), -.2 * torque, Ramp(t, 3.8, 3.9, 1, 0));
            else if (t < 6.5)
            {
                bool blip = t is > 5.7 and < 5.9;
                (rpm, load, pedal, gear, speed) = (t < 5.9 ? Ramp(t, 5.7, 5.9, idle, .6 * top) : Ramp(t, 5.9, 6.4, .6 * top, idle), blip ? 1 : .08, blip ? 1 : 0, 0, 30);
            }
            else (rpm, load, pedal, gear, speed) = (Ramp(t, 6.5, 6.9, idle, 0), 0, 0, 0, 20);
            _angle = (_angle + rpm * 6 / Rate) % 720;
            (Rpm, Combustion01, Throttle01, Gear, SpeedMps) = (rpm, load, pedal, gear, speed);
            // Sans angle publié, le modèle tourne sur sa lancée.
            CrankDeg = t is > 6 and < 6.2 ? -1 : _angle;
            (InputRpm, ShaftTorqueNm, BoostBar) = (gear == 0 ? 0 : rpm, shaft, spec.Induction == PipeInduction.None ? 0 : boost * spec.Boost);
            // L'hybride pousse dans la seconde montée et récupère au lever de pied.
            Hybrid01 = t is > 2.6 and < 3.8 ? 1 : t is > 3.8 and < 5 ? .5 : 0;
            Running = t < 6.5;
            for (int c = 0; c < Strength.Length; c++) Strength[c] = cut ? 0 : c == 2 && t is > 3 and < 3.3 ? .6 : 1 - .01 * c;
        }
    }
}
