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

    private const int SpectrumSize = 4096;

    /// <summary>Magnitudes of bins 1..N/2-1 of the first <see cref="SpectrumSize"/> samples, optionally Hann-windowed.</summary>
    private static double[] Spectrum(float[] x, bool hann)
    {
        const int N = SpectrumSize;
        double[] mags = new double[N / 2];
        for (int k = 1; k < N / 2; k++)
        {
            double re = 0, im = 0, w = 2d * Math.PI * k / N;
            for (int n = 0; n < N; n++)
            {
                double v = hann ? x[n] * (.5d - .5d * Math.Cos(2d * Math.PI * n / (N - 1))) : x[n];
                re += v * Math.Cos(w * n); im -= v * Math.Sin(w * n);
            }
            mags[k] = Math.Sqrt(re * re + im * im);
        }
        return mags;
    }

    private static double Centroid(float[] x)
    {
        double[] mags = Spectrum(x, hann: false);
        double num = 0, den = 0;
        for (int k = 1; k < mags.Length; k++) { num += mags[k] * k * Rate / SpectrumSize; den += mags[k]; }
        return num / den;
    }

    /// <summary>Spectral flatness (geometric / arithmetic mean): near 0 for a few pure tones, larger for noise.</summary>
    private static double Flatness(double[] mags)
    {
        double logSum = 0, sum = 0;
        for (int k = 1; k < mags.Length; k++) { logSum += Math.Log(mags[k] + 1e-12); sum += mags[k]; }
        int count = mags.Length - 1;
        return Math.Exp(logSum / count) / (sum / count);
    }

    private static int PeakBin(double[] mags)
    {
        int best = 1;
        for (int k = 2; k < mags.Length; k++) if (mags[k] > mags[best]) best = k;
        return best;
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
        // Synthèse dominée par le bruit : le grillage n'est plus le plus aigu, il reste au-dessus des pneus.
        Require(tyres < concrete && concrete < armco && tyres < fence,
            $"ImpactSynth : centroïdes pneus {tyres:F0} < béton {concrete:F0} < glissière {armco:F0} et pneus < grillage {fence:F0} attendus");

        // Armco rings briefly, concrete is dead.
        double rArmco = Rms(Render(new ImpactSynth(Rate), .5, (0, Hit(ImpactMaterial.Armco, .5f))), .10, .15);
        double rConcrete = Rms(Render(new ImpactSynth(Rate), .5, (0, Hit(ImpactMaterial.Concrete, .5f))), .10, .15);
        Require(rArmco > 3d * rConcrete, $"ImpactSynth : RMS Armco {rArmco:E2} <= 3 x béton {rConcrete:E2}");

        // Body hits are a crash, not a bell: short tail, noise-like spectrum, a different pitch at every hit.
        foreach (ImpactMaterial m in new[] { ImpactMaterial.Concrete, ImpactMaterial.Armco, ImpactMaterial.Fence, ImpactMaterial.Tyres })
        {
            float[] hit = Render(new ImpactSynth(Rate), .5, (0, Hit(m, 1f)));
            double head = Rms(hit, 0, .05), tail = Rms(hit, .25, .30);
            Require(tail < .1d * head, $"ImpactSynth : {m} encore à {20 * Math.Log10(tail / head):F1} dB après 0,25 s (< -20 dB attendu)");
        }
        foreach (ImpactMaterial m in new[] { ImpactMaterial.Concrete, ImpactMaterial.Armco, ImpactMaterial.Fence })
        {
            double[] s1 = Spectrum(Render(new ImpactSynth(Rate), (double)SpectrumSize / Rate, (0, Hit(m, .7f, seed: 1))), hann: true);
            double[] s2 = Spectrum(Render(new ImpactSynth(Rate), (double)SpectrumSize / Rate, (0, Hit(m, .7f, seed: 2))), hann: true);
            double flat = Flatness(s1);
            Require(flat > .5d, $"ImpactSynth : {m} trop tonal (planéité {flat:F3} <= 0,5)");
            Require(PeakBin(s1) != PeakBin(s2), $"ImpactSynth : {m} même raie dominante pour deux chocs ({PeakBin(s1) * Rate / SpectrumSize} Hz)");
        }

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
