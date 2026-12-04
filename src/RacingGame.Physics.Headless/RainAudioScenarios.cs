using System.Numerics;
using RacingGame.Audio;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Rain, roof and tyre-spray sound (<see cref="RainAudioSynth"/>), squeal on a wet patch, wipers on wet glass.</summary>
internal static class RainAudioScenarios
{
    private const int OutputRate = 48000;
    private const int Block = 480;
    private static long _attempt;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static RainAudioSynth Synth(RainAudioSpec? spec = null) => new(spec ?? new RainAudioSpec(), OutputRate);

    /// <summary>Renders <paramref name="seconds"/> after a <c>Reset</c>; the inputs are set once, before the first block.</summary>
    private static (float[] Left, float[] Right) Render(RainAudioSynth synth, double seconds, float rain, float speed, float view, float[]? spray = null,
        float pan = 0f, float gain = 1f)
    {
        synth.Reset(++_attempt);
        synth.SetRain(rain, speed);
        synth.SetViewGain(view);
        for (int w = 0; w < RainAudioSynth.Wheels; w++) synth.SetWheel(w, spray?[w] ?? 0f, pan, gain);
        float[] left = new float[(int)(seconds * OutputRate)], right = new float[left.Length];
        for (int frames = 0; frames < left.Length; frames += Block)
        {
            int n = Math.Min(Block, left.Length - frames);
            synth.Render(left.AsSpan(frames, n), right.AsSpan(frames, n));
        }
        return (left, right);
    }

    // Level over the last second, after the fades.
    private static float Rms(float[] data)
    {
        int from = Math.Max(0, data.Length - OutputRate);
        double sum = 0d;
        for (int i = from; i < data.Length; i++) sum += data[i] * (double)data[i];
        return (float)Math.Sqrt(sum / (data.Length - from));
    }

    private static bool Same(float[] a, float[] b)
    {
        for (int i = 0; i < a.Length; i++)
            if (BitConverter.SingleToInt32Bits(a[i]) != BitConverter.SingleToInt32Bits(b[i])) return false;
        return a.Length == b.Length;
    }

    public static void Verify()
    {
        Dry();
        RainLevels();
        Determinism();
        Tires();
        Squeal();
        Wipers();
        Runtime();
        Allocations();
    }

    private static void Dry()
    {
        foreach (float view in new[] { 0f, 1f })
        {
            (float[] left, float[] right) = Render(Synth(), 1d, 0f, 30f, view);
            Require(left.All(x => x == 0f) && right.All(x => x == 0f), $"sans pluie ni gerbe la sortie doit être exactement nulle (vue {view})");
        }
        // Rain that stops: the layer returns to exact silence.
        RainAudioSynth synth = Synth();
        Render(synth, 1d, .8f, 20f, 1f);
        synth.SetRain(0f, 20f);
        float[] left2 = new float[OutputRate], right2 = new float[OutputRate];
        for (int i = 0; i < OutputRate; i += Block) synth.Render(left2.AsSpan(i, Block), right2.AsSpan(i, Block));
        Require(left2[^1] == 0f && right2[^1] == 0f, "après l'arrêt de la pluie la sortie doit revenir à zéro");
    }

    private static void RainLevels()
    {
        foreach (float view in new[] { 0f, 1f })
        {
            float previous = 0f;
            string text = "";
            foreach (float intensity in new[] { .1f, .5f, 1f })
            {
                float rms = Rms(Render(Synth(), 2d, intensity, 25f, view).Left);
                Require(float.IsFinite(rms) && rms > previous, $"niveau de pluie croissant avec l'intensité (vue {view}) : {text}{rms:F4} après {previous:F4}");
                previous = rms;
                text += $"{rms:F4}, ";
            }
            Console.WriteLine($"  niveau RMS de la pluie à 10, 50 et 100 (vue {(view > 0f ? "intérieure" : "extérieure")}) : {text.TrimEnd(',', ' ')}");
        }
        // The roof: the interior view hears impacts that the exterior view does not, and more of them at speed.
        float still = Rms(Render(Synth(), 2d, .6f, 0f, 1f).Left);
        float fast = Rms(Render(Synth(), 2d, .6f, 45f, 1f).Left);
        float noRoof = Rms(Render(Synth(new RainAudioSpec { RoofGain = 0f }), 2d, .6f, 0f, 1f).Left);
        Require(still > noRoof * 1.02f, $"les impacts du toit doivent s'entendre en vue intérieure ({still:F4} contre {noRoof:F4} sans toit)");
        Require(fast > still * 1.1f, $"les impacts du toit doivent croître avec la vitesse ({fast:F4} à 45 m/s contre {still:F4} à l'arrêt)");
        float exteriorBed = Rms(Render(Synth(), 2d, .6f, 0f, 0f).Left);
        float exteriorNoRoof = Rms(Render(Synth(new RainAudioSpec { RoofGain = 0f }), 2d, .6f, 0f, 0f).Left);
        Require(BitConverter.SingleToInt32Bits(exteriorBed) == BitConverter.SingleToInt32Bits(exteriorNoRoof), "la vue extérieure n'entend pas le toit");
        Require(Rms(Render(Synth(), 2d, .6f, 0f, 1f).Left) < exteriorBed * 2f && still > 0f, "la pluie intérieure reste bornée");
    }

    private static void Determinism()
    {
        RainAudioSynth synth = Synth();
        (float[] a, float[] aRight) = Render(synth, 1d, .7f, 30f, 1f, [1f, 0f, 0f, 2f], .3f);
        (float[] b, float[] bRight) = Render(synth, 1d, .7f, 30f, 1f, [1f, 0f, 0f, 2f], .3f);
        (float[] c, float[] cRight) = Render(Synth(), 1d, .7f, 30f, 1f, [1f, 0f, 0f, 2f], .3f);
        Require(Same(a, b) && Same(aRight, bRight), "Reset : même rendu");
        Require(Same(a, c) && Same(aRight, cRight), "mêmes graines : même rendu");
        Require(a.All(float.IsFinite) && a.Max(MathF.Abs) <= synth.Spec.LimiterCeiling + 1e-6f, "sortie finie et bornée par le limiteur");
        // Extreme inputs stay finite.
        RainAudioSynth wild = Synth();
        wild.SetRain(float.NaN, float.PositiveInfinity);
        wild.SetViewGain(float.NaN);
        for (int w = 0; w < 4; w++) wild.SetWheel(w, float.PositiveInfinity, float.NaN, float.NaN);
        float[] l = new float[Block], r = new float[Block];
        wild.Render(l, r);
        Require(l.All(float.IsFinite) && r.All(float.IsFinite), "entrées non finies : sortie finie");
    }

    private static void Tires()
    {
        float zero = Rms(Render(Synth(), 1.5d, 0f, 30f, 0f, [0f, 0f, 0f, 0f]).Left);
        Require(zero == 0f, $"sans gerbe le souffle des pneus doit être nul ({zero})");
        float previous = 0f;
        string text = "";
        foreach (float spray in new[] { .2f, 1f, 5f })
        {
            float rms = Rms(Render(Synth(), 1.5d, 0f, 30f, 0f, [spray, spray, spray, spray]).Left);
            Require(rms > previous, $"souffle croissant avec la gerbe : {rms:F4} à {spray} kg/s après {previous:F4}");
            previous = rms;
            text += $"{rms:F4}, ";
        }
        Console.WriteLine($"  niveau RMS du souffle des pneus à 0,2, 1 et 5 kg/s : {text.TrimEnd(',', ' ')}");
        // One wheel, placed to the left: the left channel is the louder; the distance gain applies in the exterior view only.
        (float[] left, float[] right) = Render(Synth(), 1.5d, 0f, 30f, 0f, [2f, 0f, 0f, 0f], -1f);
        Require(Rms(left) > Rms(right) * 4f, $"roue à gauche : canal gauche {Rms(left):F4} contre {Rms(right):F4}");
        float near = Rms(Render(Synth(), 1.5d, 0f, 30f, 0f, [2f, 0f, 0f, 0f], 0f, 1f).Left);
        float far = Rms(Render(Synth(), 1.5d, 0f, 30f, 0f, [2f, 0f, 0f, 0f], 0f, .25f).Left);
        float interior = Rms(Render(Synth(), 1.5d, 0f, 30f, 1f, [2f, 0f, 0f, 0f], 0f, .25f).Left);
        float interiorNear = Rms(Render(Synth(), 1.5d, 0f, 30f, 1f, [2f, 0f, 0f, 0f], 0f, 1f).Left);
        Require(far < near * .5f, $"la distance atténue la gerbe en vue extérieure ({far:F4} contre {near:F4})");
        Require(BitConverter.SingleToInt32Bits(interior) == BitConverter.SingleToInt32Bits(interiorNear), "la vue intérieure entend la gerbe à gain unité");
    }

    private static void Squeal()
    {
        AudioProfile profile = new();
        StudioAudioMapper mapper = new(profile);
        // Three times the saturation of the tyre, tread sliding at 10 m/s.
        AudioWheelState sliding = new(true, true, Vector3.Zero, 3f, 10f, 4000f, SurfaceType.TarmacDry);
        float dry = mapper.RawSkid(sliding);
        float zeroDepth = mapper.RawSkid(sliding with { WaterDepthMeters = 0f, WaterSprayKgPerS = 3f });
        float wet = mapper.RawSkid(sliding with { WaterDepthMeters = .001f });
        float half = mapper.RawSkid(sliding with { WaterDepthMeters = .0005f });
        Require(dry > .2f, $"crissement sec audible ({dry:F2})");
        Require(BitConverter.SingleToInt32Bits(dry) == BitConverter.SingleToInt32Bits(zeroDepth), "sans eau le crissement est identique au bit près");
        Require(wet < dry * .5f && half < dry && half > wet, $"crissement atténué avec la part mouillée : sec {dry:F2}, moitié {half:F2}, mouillé {wet:F2}");
        float tarmacWet = mapper.RawSkid(sliding with { SurfaceWeights0To3 = new Vector4(0f, 1f, 0f, 0f) });
        Require(tarmacWet < dry * .5f, "une empreinte entièrement sur asphalte mouillé atténue aussi le crissement");
    }

    private static int Chatter(float wetness, float seconds)
    {
        const float Dt = 1f / 400f;
        WiperSystem system = new(new WiperSpecs());
        int events = 0;
        bool inEvent = false;
        float[] wet = [wetness];
        for (int i = 0; i < seconds / Dt; i++)
        {
            system.Step(Dt, WiperMode.Low, false, Vector3.Zero, new Vector3(0f, 8.7f, 0f), wet);
            bool chatter = system.Blade(0).StickSlip01 > .05f;
            if (chatter && !inEvent) events++;
            inEvent = chatter;
        }
        return events;
    }

    private static void Wipers()
    {
        int dry = Chatter(0f, 6f), wet = Chatter(1f, 6f);
        Console.WriteLine($"  événements de broutement des balais en 6 s : {dry} sur vitre sèche, {wet} sur vitre mouillée");
        Require(dry > 0, "broutement sur vitre sèche inchangé");
        Require(wet == 0, $"aucun broutement sur vitre mouillée ({wet})");
    }

    private static void Runtime()
    {
        RecordingAudioBackend backend = new();
        AudioRuntime runtime = new(backend);
        SimulationAudioEventQueue events = new(8);
        AudioListener listener = new(Vector3.Zero, Vector3.UnitX, Vector3.UnitZ, Vector3.Zero);
        runtime.Update(null, 0, events, in listener, .016f, null, 1f, null, .7f);
        Require(backend.RainIntensity == .7f && backend.RainViewGain == 1f, "le runtime relaie la pluie et la vue au backend");
        runtime.Update(null, 0, events, in listener, .016f, null, 0f, null, float.NaN);
        Require(backend.RainIntensity == 0f && backend.RainViewGain == 0f, "intensité non finie : zéro");
        runtime.Update(null, 0, events, in listener, .016f);
        Require(backend.RainIntensity == 0f, "sans paramètre : pas de pluie");
        StudioParameterSet defaults = new();
        Require(defaults.RainIntensity == "rain_intensity" && defaults.TireSpray == "tire_spray", "noms des paramètres du manifeste par défaut");
        Require(new RainAudioSpec().LimiterCeiling > 0f && Throws(() => new RainAudioSpec { BedGain = -1f }.Validate()), "valeurs hors plage rejetées");
    }

    private static bool Throws(Action action)
    {
        try { action(); return false; } catch (InvalidDataException) { return true; }
    }

    private static void Allocations()
    {
        RainAudioSynth synth = Synth();
        synth.Reset(1);
        synth.SetRain(.8f, 30f);
        synth.SetViewGain(1f);
        for (int w = 0; w < 4; w++) synth.SetWheel(w, 2f, .2f, .8f);
        float[] left = new float[Block], right = new float[Block];
        for (int i = 0; i < 20; i++) synth.Render(left, right);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 400; i++)
        {
            synth.SetRain(.8f, 30f + i % 5);
            synth.SetWheel(i % 4, 2f, .2f, .8f);
            synth.Render(left, right);
        }
        long used = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(used == 0, $"0 octet alloué par bloc audio ({used} octets en 400 blocs)");
    }
}
