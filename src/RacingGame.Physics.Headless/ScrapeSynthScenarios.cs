using System.Runtime.InteropServices;
using RacingGame.Audio;

namespace RacingGame.Physics.Headless;

/// <summary>Chassis scrape synthesis (<see cref="ScrapeSynth"/>): silence, levels, centroid by speed and material, finiteness, determinism, allocations.</summary>
internal static class ScrapeSynthScenarios
{
    private const int Rate = 48000;
    private const int Block = 480;

    private readonly record struct Target(bool Active, float Speed, float Force, ImpactMaterial Material, float Gain);

    private static readonly Target Off = new(false, 0f, 0f, ImpactMaterial.Concrete, 1f);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static float[] Render(ScrapeSynth synth, double seconds, Func<double, Target> at)
    {
        float[] left = new float[(int)(seconds * Rate)], right = new float[left.Length];
        for (int i = 0; i < left.Length; i += Block)
        {
            Target t = at(i / (double)Rate);
            synth.SetTarget(t.Active, t.Speed, t.Force, t.Material, t.Gain);
            int n = Math.Min(Block, left.Length - i);
            synth.Render(left.AsSpan(i, n), right.AsSpan(i, n));
        }
        return left;
    }

    private static float Peak(float[] x, double from, double to)
    {
        float p = 0f;
        for (int i = (int)(from * Rate); i < (int)(to * Rate); i++) p = Math.Max(p, Math.Abs(x[i]));
        return p;
    }

    private static double Rms(float[] x, double from, double to)
    {
        int a = (int)(from * Rate), b = (int)(to * Rate);
        double s = 0;
        for (int i = a; i < b; i++) s += x[i] * (double)x[i];
        return Math.Sqrt(s / (b - a));
    }

    /// <summary>Spectral centroid of the 4096 samples starting at <paramref name="start"/>.</summary>
    private static double Centroid(float[] x, int start)
    {
        const int N = 4096;
        double num = 0, den = 0;
        for (int k = 1; k < N / 2; k++)
        {
            double re = 0, im = 0, w = 2d * Math.PI * k / N;
            for (int n = 0; n < N; n++) { re += x[start + n] * Math.Cos(w * n); im -= x[start + n] * Math.Sin(w * n); }
            double mag = Math.Sqrt(re * re + im * im);
            num += mag * k * Rate / N; den += mag;
        }
        return num / den;
    }

    private static Target Schedule(double t) => t switch
    {
        < .5 => new(true, 10f, 4000f, ImpactMaterial.Concrete, 1f),
        < 1 => new(true, 20f, 8000f, ImpactMaterial.Armco, .7f),
        _ => new(true, 5f, 2000f, ImpactMaterial.Tyres, 1.2f),
    };

    public static void Verify()
    {
        // Silence: 1.0 s after deactivation the output is below 1e-4 (sounding before, to make the check meaningful).
        // fenêtre 1,0 s = 12 τ ; 0,5 s laissait 6 τ de queue, au-dessus du seuil.
        float[] decay = Render(new ScrapeSynth(Rate), 4, t => t < 2 ? new(true, 10f, 4000f, ImpactMaterial.Concrete, 1f) : Off);
        Require(Peak(decay, 1, 2) > 1e-2f, "ScrapeSynth : rien n'est entendu avant la désactivation");
        float tail = Peak(decay, 3, 4);
        Require(tail < 1e-4f, $"ScrapeSynth : {tail:E2} après 1,0 s d'arrêt (attendu < 1e-4)");

        // Level grows with the normal force (steady state, v = 10 m/s, Concrete).
        double Rms1(float force) => Rms(Render(new ScrapeSynth(Rate), 2, _ => new(true, 10f, force, ImpactMaterial.Concrete, 1f)), 1, 2);
        double r1 = Rms1(1000f), r2 = Rms1(4000f), r3 = Rms1(16000f);
        Require(r1 > 0 && r1 < r2 && r2 < r3, $"ScrapeSynth : RMS non croissant avec la force ({r1:E2}, {r2:E2}, {r3:E2})");

        // Centroid grows with the slide speed (F = 4000 N, Concrete).
        double Cent(float speed, ImpactMaterial m) =>
            Centroid(Render(new ScrapeSynth(Rate), 1.5, _ => new(true, speed, 4000f, m, 1f)), (int)(1.2 * Rate));
        double v3 = Cent(3f, ImpactMaterial.Concrete), v10 = Cent(10f, ImpactMaterial.Concrete), v30 = Cent(30f, ImpactMaterial.Concrete);
        Require(v3 < v10 && v10 < v30, $"ScrapeSynth : centroïdes {v3:F0} < {v10:F0} < {v30:F0} Hz attendus croissants");

        // Centroid by material at 10 m/s: Tyres < Concrete < Armco.
        double tyres = Cent(10f, ImpactMaterial.Tyres), concrete = Cent(10f, ImpactMaterial.Concrete), armco = Cent(10f, ImpactMaterial.Armco);
        Require(tyres < concrete && concrete < armco, $"ScrapeSynth : centroïdes Tyres {tyres:F0} < Concrete {concrete:F0} < Armco {armco:F0} attendus");

        // Non-finite inputs: finite output, treated as 0 (silence).
        Target[] bad = [new(true, float.NaN, 4000f, ImpactMaterial.Concrete, 1f), new(true, 10f, float.PositiveInfinity, ImpactMaterial.Concrete, 1f), new(true, 10f, 4000f, ImpactMaterial.Concrete, float.NaN)];
        foreach (Target t in bad)
        {
            float[] x = Render(new ScrapeSynth(Rate), .2, _ => t);
            Require(x.All(v => float.IsFinite(v) && v == 0f), $"ScrapeSynth : entrée non finie non traitée comme 0 ({t})");
        }

        // Determinism: two instances, same targets, same bits.
        float[] da = Render(new ScrapeSynth(Rate), 1.5, Schedule), db = Render(new ScrapeSynth(Rate), 1.5, Schedule);
        Require(MemoryMarshal.AsBytes(da.AsSpan()).SequenceEqual(MemoryMarshal.AsBytes(db.AsSpan())), "ScrapeSynth : deux rendus identiques diffèrent au bit");

        // Allocations: 20 s, target changing every 0.1 s, none after the first second.
        ScrapeSynth alloc = new(Rate);
        ImpactMaterial[] mats = [ImpactMaterial.Concrete, ImpactMaterial.Armco, ImpactMaterial.Tyres, ImpactMaterial.Fence, ImpactMaterial.Ground];
        float[] left = new float[Block], right = new float[Block];
        long before = 0;
        for (int blockIndex = 0; blockIndex < 20 * Rate / Block; blockIndex++)
        {
            if (blockIndex == Rate / Block) before = GC.GetAllocatedBytesForCurrentThread();
            int step = blockIndex / 10;
            alloc.SetTarget(true, 3f + step % 25, 1000f + 300f * (step % 13), mats[step % mats.Length], .5f + step % 3 * .5f);
            alloc.Render(left, right);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"ScrapeSynth : {allocated} octets alloués après la première seconde");
    }
}
