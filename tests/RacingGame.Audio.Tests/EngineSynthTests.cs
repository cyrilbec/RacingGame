using System.Numerics;
using System.Text.Json;
using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Moteur synthétisé (<c>audio.engineSynth</c>).</summary>
public sealed class EngineSynthTests
{
    private const int Rate = 48000;

    [Fact(DisplayName = "moteur synthétisé : section absente ou désactivée ignorée, valeurs et clés invalides refusées")]
    public void Parse()
    {
        Assert.Null(Read("""{ "enabled": false }"""));
        Assert.NotNull(Read("{}"));
        Assert.Throws<InvalidDataException>(() => Read("""{ "drive": 100 }"""));
        Assert.Throws<InvalidDataException>(() => Read("""{ "unknown": 1 }"""));
        Assert.Throws<InvalidDataException>(() => Read("""{ "firingOrder": [1, 1, 2, 3, 4, 5] }"""));
        Assert.Throws<InvalidDataException>(() => Read("""{ "headerPattern": [0, 1] }"""));
        Assert.Throws<InvalidDataException>(() => Read("""{ "cylinderPattern": [0, 0, 0, 0, 0, 2] }"""));
        Assert.Throws<InvalidDataException>(() => Read("""{ "induction": "steam" }"""));
        Assert.Throws<InvalidDataException>(() => Read("""{ "blowOff": 1 }"""));
        EngineSynthSpec read = Read("""{ "induction": "turbo", "blowOff": "flutter", "exhaustValve": "rpm", "popCracks": 5 }""")!;
        Assert.Equal((InductionKind.Turbo, BlowOffKind.Flutter, ExhaustValveMode.Rpm, 5.0), (read.Induction, read.BlowOff, read.ExhaustValve, read.PopCracks));
    }

    [Fact(DisplayName = "moteur synthétisé : les quatre véhicules livrés déclarent un moteur valide")]
    public void ShippedVehicles()
    {
        foreach (string id in new[] { "porsche_992_gt3_cup", "2024_porsche_992_gt3_r", "mercedes_amg_gt3", "indycar_2026_road" })
        {
            using FileStream manifest = File.OpenRead(TestPaths.VehicleManifest(id));
            AudioProfile profile = AudioProfile.FromVehicle(VehicleConfigLoader.LoadPackage(manifest).Audio);
            Assert.NotNull(profile.EngineSynth);
            // Chaque voiture place ses sources : les valeurs par défaut décrivent un moteur arrière.
            Assert.NotEqual(new CarSynthSpec().ExhaustX, profile.CarSynth.ExhaustX);
        }
    }

    [Fact(DisplayName = "moteur synthétisé : l'énergie tombe sur les ordres moteur et la charge monte le niveau")]
    public void OrdersAndLoad()
    {
        const double rpm = 6000;
        double[] full = Render(rpm, 1), lifted = Render(rpm, 0);
        // Flat-6 à 6000 tr/min : allumage à 300 Hz, cycle à 50 Hz ; 325 Hz n'est multiple d'aucun des deux.
        Assert.True(Magnitude(full, 300) > 8 * Magnitude(full, 325), "la fréquence d'allumage ne domine pas");
        Assert.True(Rms(full) > 1.2 * Rms(lifted), "la charge ne monte pas le niveau");
    }

    [Fact(DisplayName = "moteur synthétisé : au ralenti les allumages dominent malgré les écarts de longueur, idleSpread les laisse s'entendre")]
    public void IdleEvenness()
    {
        // Flat-6 à 1200 tr/min : allumages à 60 Hz ; les écarts entre bancs sonnent aux multiples impairs de 30 Hz.
        static double Uneven(double spread, double skew = .6, double header = .39)
        {
            EngineSynthSpec spec = new() { Pops = 0, CycleJitter = 0, CylinderSpread = 0, Roughness = 0, BankSkew = skew, HeaderSpreadMeters = header, IdleSpread = spread };
            EngineSynthCore core = new(spec, Rate, 1200, 8500);
            double[] x = new double[Rate];
            for (int i = -2 * Rate; i < Rate; i++)
            {
                double y = core.Step(1200, .07, false, out _);
                if (i >= 0) x[i] = y;
            }
            return (Magnitude(x, 30) + Magnitude(x, 90) + Magnitude(x, 150)) / (Magnitude(x, 60) + Magnitude(x, 120) + Magnitude(x, 180));
        }
        double equal = Uneven(0, 0, 0), even = Uneven(0), rough = Uneven(1);
        Assert.True(even < 1.1 * equal && rough > 4 * equal, $"écarts au ralenti : {equal:0.000} tubes égaux, {even:0.000} sans idleSpread, {rough:0.000} avec");
    }

    [Fact(DisplayName = "moteur synthétisé : la Cup garde ses ordres de banc et son niveau pied levé")]
    public void CupCharacter()
    {
        using FileStream manifest = File.OpenRead(TestPaths.VehicleManifest("porsche_992_gt3_cup"));
        EngineSynthSpec spec = AudioProfile.FromVehicle(VehicleConfigLoader.LoadPackage(manifest).Audio).EngineSynth!;
        spec.Pops = 0;
        const double rpm = 7200;
        double[] full = Render(rpm, 1, spec), lifted = Render(rpm, 0, spec);
        // Ordre 1,5 (180 Hz) : allumages d'un seul banc. S'il s'éteint devant l'ordre 3, les bancs s'annulent et le son devient un orgue.
        Assert.True(Magnitude(full, 180) > .3 * Magnitude(full, 360), "les bancs s'annulent");
        Assert.InRange(20 * Math.Log10(Rms(full) / Rms(lifted)), 0, 6);
    }

    [Fact(DisplayName = "moteur synthétisé : la largeur sépare les deux sorties sans changer le mono annoncé")]
    public void Stereo()
    {
        static double Side(double width)
        {
            EngineSynthCore core = new(new EngineSynthSpec { Pops = 0, Width = width }, Rate, 1200, 8500);
            double side = 0, mid = 0;
            for (int i = 0; i < Rate; i++)
            {
                double x = core.Step(6000, 1, false, out _);
                mid += x * x;
                side += core.Side * core.Side;
            }
            return Math.Sqrt(side / mid);
        }

        Assert.Equal(0, Side(0), 6);
        Assert.InRange(Side(.5), .2, 1.5);
        Assert.True(Side(1) > Side(.3));
    }

    [Fact(DisplayName = "moteur synthétisé : le clapet étouffe l'échappement sous son régime d'ouverture")]
    public void ExhaustValve()
    {
        EngineSynthSpec Valve(ExhaustValveMode mode) => new() { Pops = 0, ExhaustValve = mode, ValveOpensRpm = 5000, ValveOpenOnStart = 0 };
        double open = Rms(Render(4000, 1, Valve(ExhaustValveMode.Open)));
        Assert.True(Rms(Render(4000, 1, Valve(ExhaustValveMode.Closed))) < .8 * open);
        Assert.True(Rms(Render(4000, 1, Valve(ExhaustValveMode.Rpm))) < .8 * open);
        Assert.InRange(Rms(Render(6000, 1, Valve(ExhaustValveMode.Rpm))) / Rms(Render(6000, 1, Valve(ExhaustValveMode.Open))), .98, 1.02);
    }

    [Fact(DisplayName = "moteur synthétisé : le turbo monte en pression, suit la pression publiée et décharge au lever de pied")]
    public void Turbo()
    {
        static (EngineInduction Turbo, double[] Loaded, double[] Lifted) Drive(BlowOffKind blowOff, double boostBar)
        {
            EngineInduction turbo = new();
            turbo.Configure(new EngineSynthSpec { Induction = InductionKind.Turbo, BlowOff = blowOff, BoostBar = .8 }, Rate);
            double[] loaded = new double[2 * Rate], lifted = new double[Rate / 2];
            for (int i = 0; i < loaded.Length; i++) loaded[i] = turbo.Step(6000, .8, 1, boostBar);
            for (int i = 0; i < lifted.Length; i++) lifted[i] = turbo.Step(6000, .8, 0, boostBar);
            return (turbo, loaded, lifted);
        }

        double[] rising = Drive(BlowOffKind.None, double.NaN).Loaded;
        Assert.True(Rms(rising[^4800..]) > 4 * Rms(rising[..4800]), "la turbine ne prend pas ses tours");
        Assert.Equal(0, Drive(BlowOffKind.None, 0).Turbo.Boost01, 6);
        Assert.Equal(.5, Drive(BlowOffKind.None, .4).Turbo.Boost01, 3);
        double silent = Rms(Drive(BlowOffKind.None, double.NaN).Lifted);
        Assert.True(Rms(Drive(BlowOffKind.Vent, double.NaN).Lifted) > 1.5 * silent, "décharge inaudible");
        Assert.True(Rms(Drive(BlowOffKind.Flutter, double.NaN).Lifted) > 1.5 * silent, "pompage inaudible");
    }

    [Fact(DisplayName = "moteur synthétisé : muet moteur coupé, borné sur des entrées invalides, sans allocation au rendu")]
    public void Voice()
    {
        EngineSynthSpec spec = new() { Induction = InductionKind.Turbo, BlowOff = BlowOffKind.Flutter, ExhaustValve = ExhaustValveMode.Rpm, Bangs = .5, PopTone = 1, RecoveryWhine = 1 };
        EngineSynth voice = new(spec, Rate, 1200, 8500);
        Assert.Equal(0, Peak(voice, Rate / 4));

        voice.SetVehicle(new ConditionedAudioState(float.NaN, true), State(float.PositiveInfinity, true));
        SoundPath broken = new(float.NaN, float.NaN, float.NaN, float.NaN);
        voice.SetPaths([broken, broken, broken, broken], in broken);
        voice.SetInteriorView(float.NaN);
        Assert.InRange(Peak(voice, Rate / 4), 0, 2);

        voice.SetVehicle(new ConditionedAudioState(1, false), State(7000, true));
        SoundPath near = new(5, 1, 0, 1);
        voice.SetPaths([near], in near);
        Peak(voice, Rate / 4);
        voice.Pop(1);
        long before = GC.GetAllocatedBytesForCurrentThread();
        float peak = Peak(voice, Rate);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.InRange(peak, .05f, 1.5f);

        voice.SetVehicle(new ConditionedAudioState(0, false), State(0, false));
        Peak(voice, Rate * 2);
        Assert.Equal(0, Peak(voice, Rate / 4));
    }

    private static EngineSynthSpec? Read(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return EngineSynthSpec.Parse(document.RootElement);
    }

    private static double[] Render(double rpm, double load, EngineSynthSpec? spec = null)
    {
        EngineSynthCore core = new(spec ?? new EngineSynthSpec { Pops = 0 }, Rate, 1200, 8500);
        double[] samples = new double[Rate];
        for (int i = 0; i < Rate / 2; i++) core.Step(rpm, load, false, out _);
        for (int i = 0; i < samples.Length; i++) samples[i] = core.Step(rpm, load, false, out _);
        return samples;
    }

    private static double Magnitude(double[] x, double hz)
    {
        Complex sum = Complex.Zero;
        for (int i = 0; i < x.Length; i++) sum += x[i] * Complex.FromPolarCoordinates(1, -2 * Math.PI * hz * i / Rate);
        return sum.Magnitude / x.Length;
    }

    private static double Rms(double[] x) => Math.Sqrt(x.Sum(v => v * v) / x.Length);

    private static AudioVehicleState State(float rpm, bool running) =>
        new(1, 1, true, true, running, rpm, 8500, 1, 0, false, Vector3.Zero, Vector3.Zero, default, default, default, default);

    private static float Peak(EngineSynth voice, int samples)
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
