using RacingGame.Audio;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Modal impact synthesis (<see cref="ImpactSynth"/>): determinism, levels, materials, view, voices, allocations.</summary>
internal static class ImpactSynthScenarios
{
    private const int Rate = 48000;
    private const int Block = 480;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static float[] Render(ImpactSynth synth, double seconds, params (double At, ImpactTrigger T)[] triggers)
    {
        float[] left = new float[(int)(seconds * Rate)], right = new float[left.Length];
        int next = 0;
        for (int i = 0; i < left.Length; i += Block)
        {
            while (next < triggers.Length && triggers[next].At * Rate < i + Block) synth.TryEnqueue(triggers[next++].T);
            int n = Math.Min(Block, left.Length - i);
            synth.Render(left.AsSpan(i, n), right.AsSpan(i, n));
        }
        return left;
    }

    private static ImpactTrigger Hit(ImpactMaterial m, float strength, ImpactCause cause = ImpactCause.Body, uint seed = 7u) =>
        new(cause, m, strength, 1f, seed);

    private static float Peak(float[] x)
    {
        float p = 0f;
        foreach (float v in x) p = Math.Max(p, Math.Abs(v));
        return p;
    }

    private static double Rms(float[] x, double from, double to)
    {
        int a = (int)(from * Rate), b = (int)(to * Rate);
        double s = 0;
        for (int i = a; i < b; i++) s += x[i] * (double)x[i];
        return Math.Sqrt(s / (b - a));
    }

    private static double Centroid(float[] x)
    {
        const int N = 4096;
        double num = 0, den = 0;
        for (int k = 1; k < N / 2; k++)
        {
            double re = 0, im = 0, w = 2d * Math.PI * k / N;
            for (int n = 0; n < N; n++) { re += x[n] * Math.Cos(w * n); im -= x[n] * Math.Sin(w * n); }
            double mag = Math.Sqrt(re * re + im * im);
            num += mag * k * Rate / N; den += mag;
        }
        return num / den;
    }

    public static void Verify()
    {
        // Determinism: same triggers, same bits.
        ImpactSynth a = new(Rate), b = new(Rate);
        var set = new (double, ImpactTrigger)[] { (0, Hit(ImpactMaterial.Armco, .7f, seed: 3)), (.3, Hit(ImpactMaterial.Tyres, .4f, ImpactCause.Ground, 9)), (.8, Hit(ImpactMaterial.Concrete, 1f, ImpactCause.BumpStop, 11)) };
        float[] ra = Render(a, 2, set), rb = Render(b, 2, set);
        Require(ra.AsSpan().SequenceEqual(rb), "ImpactSynth : deux rendus identiques diffèrent");

        // Levels grow with strength.
        float p1 = Peak(Render(new ImpactSynth(Rate), .5, (0, Hit(ImpactMaterial.Concrete, .2f)))),
              p2 = Peak(Render(new ImpactSynth(Rate), .5, (0, Hit(ImpactMaterial.Concrete, .5f)))),
              p3 = Peak(Render(new ImpactSynth(Rate), .5, (0, Hit(ImpactMaterial.Concrete, 1f))));
        Require(p1 < p2 && p2 < p3 && p1 > 0f, $"ImpactSynth : crête non croissante ({p1}, {p2}, {p3})");

        // Spectral centroid by material.
        double Cent(ImpactMaterial m) => Centroid(Render(new ImpactSynth(Rate), 4096d / Rate, (0, Hit(m, .5f))));
        double tyres = Cent(ImpactMaterial.Tyres), concrete = Cent(ImpactMaterial.Concrete), armco = Cent(ImpactMaterial.Armco), fence = Cent(ImpactMaterial.Fence);
        Require(tyres < concrete && concrete < armco && armco < fence,
            $"ImpactSynth : centroïdes {tyres:F0} < {concrete:F0} < {armco:F0} < {fence:F0} attendus croissants");

        // Armco rings, concrete is dead.
        double rArmco = Rms(Render(new ImpactSynth(Rate), .5, (0, Hit(ImpactMaterial.Armco, .5f))), .30, .35);
        double rConcrete = Rms(Render(new ImpactSynth(Rate), .5, (0, Hit(ImpactMaterial.Concrete, .5f))), .30, .35);
        Require(rArmco > 10d * rConcrete, $"ImpactSynth : RMS Armco {rArmco:E2} <= 10 x béton {rConcrete:E2}");

        // Thump view gain.
        ImpactSynth ext = new(Rate) { Interior01 = 0f }, inn = new(Rate) { Interior01 = 1f };
        float pe = Peak(Render(ext, .5, (0, Hit(ImpactMaterial.Concrete, .6f, ImpactCause.Landing)))),
              pi = Peak(Render(inn, .5, (0, Hit(ImpactMaterial.Concrete, .6f, ImpactCause.Landing))));
        Require(Math.Abs(pi / pe - 2f) <= .1f, $"ImpactSynth : thump intérieur/extérieur {pi / pe:F3} hors 2 +- 5 %");

        // Voices and finiteness.
        ImpactSynth many = new(Rate);
        float[] left = new float[Block], right = new float[Block];
        for (int i = 0; i < 40; i++) many.TryEnqueue(Hit(ImpactMaterial.Armco, .5f + i * .01f, seed: (uint)i + 1));
        many.Render(left, right);
        Require(many.ActiveVoices <= ImpactSynth.VoiceCount, $"ImpactSynth : {many.ActiveVoices} voix actives");
        foreach (float v in left) Require(float.IsFinite(v), "ImpactSynth : échantillon non fini");

        // Silence and decay.
        float[] silent = Render(new ImpactSynth(Rate), 1);
        Require(silent.All(v => v == 0f), "ImpactSynth : sortie non nulle sans déclenchement");
        ImpactSynth end = new(Rate);
        Render(end, 1, (0, Hit(ImpactMaterial.Concrete, 1f)));
        Require(end.ActiveVoices == 0, $"ImpactSynth : {end.ActiveVoices} voix encore actives après 1 s");

        // Allocations: 20 s, one trigger every 0.1 s, none after the first second.
        ImpactSynth alloc = new(Rate);
        ImpactMaterial[] mats = [ImpactMaterial.Concrete, ImpactMaterial.Armco, ImpactMaterial.Tyres, ImpactMaterial.Fence];
        long before = 0;
        for (int blockIndex = 0; blockIndex < 20 * Rate / Block; blockIndex++)
        {
            if (blockIndex == Rate / Block) before = GC.GetAllocatedBytesForCurrentThread();
            if (blockIndex % 10 == 0) alloc.TryEnqueue(Hit(mats[blockIndex / 10 % 4], .8f, (ImpactCause)(blockIndex / 10 % 5), (uint)blockIndex + 1));
            alloc.Render(left, right);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"ImpactSynth : {allocated} octets alloués après la première seconde");
    }
}
