using System.Numerics;
using System.Text.RegularExpressions;
using RacingGame.Audio;

namespace EngineSound;

/// <summary>Un enregistrement à régime stable et les conditions dans lesquelles il a été fait.</summary>
public sealed class Recording
{
    public required string Path { get; init; }
    public required float[] Samples { get; init; }
    public double Rpm { get; set; }
    public bool OnLoad { get; set; } = true;
    public bool Interior { get; set; }
    /// <summary>Le régime diffère d'une moitié à l'autre : le fichier n'est sans doute pas stable.</summary>
    public bool Unstable { get; init; }
    public required string Note { get; init; }

    public string Name => System.IO.Path.GetFileName(Path);

    /// <summary>
    /// Charge, vue et régime lus dans un nom « …ext|int_on|off_RÉGIME.wav » ; « …6000rpm… » donne le seul régime ;
    /// sinon le régime est estimé.
    /// </summary>
    public static Recording Load(string path, EnginePreset preset)
    {
        float[] samples = Wav.Read(path);
        if (samples.Length < Calibration.Window) throw new InvalidDataException($"{System.IO.Path.GetFileName(path)} : au moins 0,4 s est nécessaire.");
        if (samples.Length > LoopSet.Rate * 10) samples = samples[..(LoopSet.Rate * 10)];
        string stem = System.IO.Path.GetFileNameWithoutExtension(path);
        Match named = Regex.Match(stem, @"(ext|int)_(on|off)_(\d+)$", RegexOptions.IgnoreCase);
        Match tagged = Regex.Match(stem, @"(\d{3,5})[ _-]?(rpm|tr)", RegexOptions.IgnoreCase);
        bool onLoad = !named.Success || named.Groups[2].Value.Equals("on", StringComparison.OrdinalIgnoreCase);
        bool interior = named.Success && named.Groups[1].Value.Equals("int", StringComparison.OrdinalIgnoreCase);
        double rpm;
        string note = "";
        if (named.Success) rpm = double.Parse(named.Groups[3].Value);
        else if (tagged.Success) rpm = double.Parse(tagged.Groups[1].Value);
        else
        {
            RpmEstimator.Estimate estimate = RpmEstimator.Find(samples, preset, onLoad, interior);
            rpm = estimate.Rpm;
            note = estimate.Other is { } other ? $"estimé ; aussi possible : {other:0}" : "estimé";
        }
        bool unstable = RpmEstimator.IsUnstable(samples, rpm);
        if (unstable) note = note.Length > 0 ? note + " ; régime instable ?" : "régime instable ?";
        return new Recording
        {
            Path = path, Samples = samples, Rpm = rpm, OnLoad = onLoad, Interior = interior, Unstable = unstable, Note = note
        };
    }
}

public sealed record FitProgress(int Step, int Steps, double Best);
public sealed record FitResult(EngineSynthSpec Spec, double Before, double After);

/// <summary>
/// Cherche les réglages du synthétiseur dont le son ressemble le plus aux enregistrements (stratégie d'évolution à
/// covariance diagonale). La comparaison porte sur le timbre par bandes, les ordres moteur, la part de bruit et les écarts
/// de niveau entre fichiers ; le niveau absolu d'un enregistrement est ignoré.
/// </summary>
public static class Calibration
{
    public const int Window = 16384;
    private const int Bands = 48, Population = 32;
    private const double LowHz = 30, HighHz = 12000, FloorDb = 55;

    private sealed record Features(double[] Bands, double[] Orders, double HarmonicDb, double LevelDb);

    public static void Fft(Complex[] a)
    {
        int n = a.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) (a[i], a[j]) = (a[j], a[i]);
        }
        for (int length = 2; length <= n; length <<= 1)
        {
            Complex root = Complex.FromPolarCoordinates(1, -2 * Math.PI / length);
            for (int i = 0; i < n; i += length)
            {
                Complex w = Complex.One;
                for (int k = 0; k < length / 2; k++, w *= root)
                {
                    Complex u = a[i + k], v = a[i + k + length / 2] * w;
                    a[i + k] = u + v;
                    a[i + k + length / 2] = u - v;
                }
            }
        }
    }

    /// <summary>Densité de puissance moyenne (Welch, fenêtre de Hann limitée à la durée disponible).</summary>
    public static double[] Power(float[] x, int size, int hopDivisor = 2)
    {
        double[] power = new double[size / 2];
        Complex[] a = new Complex[size];
        int blocks = 0, length = Math.Min(size, x.Length);
        for (int at = 0; at == 0 || at + size <= x.Length; at += size / hopDivisor, blocks++)
        {
            for (int i = 0; i < size; i++)
                a[i] = i < length ? x[at + i] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (length - 1))) : 0;
            Fft(a);
            for (int i = 0; i < power.Length; i++) power[i] += a[i].Real * a[i].Real + a[i].Imaginary * a[i].Imaginary;
        }
        for (int i = 0; i < power.Length; i++) power[i] /= blocks;
        return power;
    }

    private static int Bin(double hz) => (int)Math.Round(hz * Window / LoopSet.Rate);

    private static Features Analyze(float[] x, double rpm)
    {
        double[] power = Power(x, Window);
        double total = 0;
        for (int i = Bin(LowHz); i < Bin(HighHz); i++) total += power[i];
        double[] bands = new double[Bands];
        for (int b = 0; b < Bands; b++)
        {
            int from = Bin(LowHz * Math.Pow(HighHz / LowHz, b / (double)Bands));
            int to = Math.Max(from + 1, Bin(LowHz * Math.Pow(HighHz / LowHz, (b + 1.0) / Bands)));
            double sum = 0;
            for (int i = from; i < to; i++) sum += power[i];
            bands[b] = 10 * Math.Log10(sum / (to - from) + 1e-20);
        }
        // Ordres : multiples de la fréquence du cycle moteur (rpm / 120).
        double cycle = rpm / 120, harmonic = 0, range = 0;
        int count = Math.Min(64, (int)(4000 / cycle));
        double[] orders = new double[count];
        for (int k = 1; k <= count; k++)
        {
            int centre = Bin(k * cycle);
            double sum = 0;
            for (int i = Math.Max(1, centre - 1); i <= centre + 1; i++) sum += power[i];
            orders[k - 1] = 10 * Math.Log10(sum + 1e-20);
            harmonic += sum;
        }
        for (int i = Bin(cycle * 0.5); i <= Bin(count * cycle); i++) range += power[i];
        double share = Math.Clamp(harmonic / (range + 1e-20), 0.001, 0.999);
        return new Features(bands, orders, 10 * Math.Log10(share / (1 - share)), 10 * Math.Log10(total + 1e-20));
    }

    private static float[] Render(EngineSynthSpec spec, EnginePreset preset, Recording r)
    {
        EngineSynthCore core = new(spec, LoopSet.Rate, preset.IdleRpm, preset.RedlineRpm, 7);
        for (int i = 0; i < LoopSet.Rate / 3; i++) core.Step(r.Rpm, r.OnLoad ? 1 : 0, false, out _);
        float[] x = new float[LoopSet.Rate];
        for (int i = 0; i < x.Length; i++)
        {
            double ext = core.Step(r.Rpm, r.OnLoad ? 1 : 0, false, out double inside);
            x[i] = (float)(r.Interior ? inside : ext);
        }
        return x;
    }

    private static double Distance(IReadOnlyList<Features> reference, IReadOnlyList<Features> synth)
    {
        int n = reference.Count;
        double timbre = 0, orders = 0, noise = 0;
        double[] gain = new double[n];
        for (int f = 0; f < n; f++)
        {
            Features r = reference[f], s = synth[f];
            double top = r.Bands.Max(), shift = 0;
            for (int b = 0; b < Bands; b++) shift += r.Bands[b] - s.Bands[b];
            shift /= Bands;
            double sum = 0;
            for (int b = 0; b < Bands; b++)
            {
                double d = Math.Max(r.Bands[b], top - FloorDb) - Math.Max(s.Bands[b] + shift, top - FloorDb);
                sum += d * d;
            }
            timbre += Math.Sqrt(sum / Bands);

            double peak = r.Orders.Max(), weights = 0, mean = 0;
            double[] w = new double[r.Orders.Length];
            for (int k = 0; k < w.Length; k++)
            {
                // Les ordres forts comptent davantage.
                w[k] = Math.Clamp((r.Orders[k] - peak + 40) / 40, 0.05, 1);
                weights += w[k];
                mean += w[k] * (r.Orders[k] - s.Orders[k]);
            }
            mean /= weights;
            double error = 0;
            for (int k = 0; k < w.Length; k++)
            {
                double d = Math.Clamp(r.Orders[k] - s.Orders[k] - mean, -30, 30);
                error += w[k] * d * d;
            }
            orders += Math.Sqrt(error / weights);
            noise += Math.Abs(r.HarmonicDb - s.HarmonicDb);
            gain[f] = r.LevelDb - s.LevelDb;
        }
        double common = gain.Average(), level = gain.Sum(g => Math.Abs(g - common));
        return (timbre + 0.6 * orders + 0.3 * noise + 0.3 * level) / n;
    }

    public static EngineSynthSpec Copy(EngineSynthSpec source)
    {
        EngineSynthSpec copy = new()
        {
            FiringOrder = (int[])source.FiringOrder.Clone(), BankOfCylinder = (int[])source.BankOfCylinder.Clone(),
            FiringIntervals = (double[])source.FiringIntervals.Clone(), BankAngleDeg = source.BankAngleDeg,
            HeaderPattern = (double[])source.HeaderPattern.Clone(), CylinderPattern = (double[])source.CylinderPattern.Clone()
        };
        foreach (Tunable t in Tunable.All) t.Set(copy, t.Get(source));
        return copy;
    }

    /// <summary>Réglages que les enregistrements permettent de déterminer.</summary>
    private static Tunable[] Free(EngineSynthSpec spec, IReadOnlyList<Recording> recordings) => Tunable.All.Where(t => t.Group is not ("Détonations" or "Suralimentation" or "Vie du moteur") && t.Choices.Length == 0 && t.Property switch
    {
        nameof(EngineSynthSpec.Gain) or nameof(EngineSynthSpec.Width) or nameof(EngineSynthSpec.Roughness) or nameof(EngineSynthSpec.ValveOpensRpm) => false,
        nameof(EngineSynthSpec.Turbine) => spec.Turbine > 0,
        nameof(EngineSynthSpec.CabinHz) or nameof(EngineSynthSpec.CabinBoomDb) or nameof(EngineSynthSpec.CabinExhaust) or nameof(EngineSynthSpec.CabinStructure) => recordings.Any(r => r.Interior),
        nameof(EngineSynthSpec.OffLoadLevel) => recordings.Any(r => !r.OnLoad),
        nameof(EngineSynthSpec.Crack) => recordings.Any(r => r.OnLoad),
        _ => true
    }).ToArray();

    public static FitResult Fit(EnginePreset preset, IReadOnlyList<Recording> recordings, int steps = 120,
        IProgress<FitProgress>? progress = null, CancellationToken cancel = default)
    {
        if (recordings.Count == 0) throw new InvalidOperationException("Aucun enregistrement.");
        if (recordings.Any(r => !(r.Rpm >= 300 && r.Rpm <= 25000))) throw new InvalidOperationException("Régime invalide pour un enregistrement.");
        Features[] reference = recordings.Select(r => Analyze(r.Samples, r.Rpm)).ToArray();
        Tunable[] free = Free(preset.Spec, recordings);
        int n = free.Length, mu = Population / 2;
        double[] start = free.Select(t => Math.Clamp((t.Get(preset.Spec) - t.Min) / (t.Max - t.Min), 0, 1)).ToArray();

        EngineSynthSpec Candidate(double[] x)
        {
            EngineSynthSpec spec = Copy(preset.Spec);
            for (int i = 0; i < n; i++) free[i].Set(spec, free[i].Min + Math.Clamp(x[i], 0, 1) * (free[i].Max - free[i].Min));
            spec.Pops = 0; // les détonations, aléatoires, fausseraient la comparaison
            return spec;
        }
        double Score(double[] x)
        {
            EngineSynthSpec spec = Candidate(x);
            Features[] synth = recordings.Select((r, i) => Analyze(Render(spec, preset, r), r.Rpm)).ToArray();
            // Léger rappel vers le départ : un réglage sans effet audible ne dérive pas.
            double drift = 0;
            for (int i = 0; i < n; i++) drift += (x[i] - start[i]) * (x[i] - start[i]);
            return Distance(reference, synth) + 0.5 * drift / n;
        }

        double[] weights = Enumerable.Range(0, mu).Select(i => Math.Log(mu + 0.5) - Math.Log(i + 1)).ToArray();
        double norm = weights.Sum();
        for (int i = 0; i < mu; i++) weights[i] /= norm;
        double effective = 1 / weights.Sum(w => w * w);
        double cs = (effective + 2) / (n + effective + 5), damping = 1 + cs + 2 * Math.Max(0, Math.Sqrt((effective - 1) / (n + 1.0)) - 1);
        double cc = (4 + effective / n) / (n + 4 + 2 * effective / n);
        double c1 = 2 / ((n + 1.3) * (n + 1.3) + effective) * (n + 2) / 3.0;
        double cmu = Math.Min(1 - c1, 2 * (effective - 2 + 1 / effective) / ((n + 2.0) * (n + 2) + effective) * (n + 2) / 3.0);
        double expected = Math.Sqrt(n) * (1 - 1.0 / (4 * n) + 1.0 / (21 * n * n));

        double[] mean = (double[])start.Clone(), variance = Enumerable.Repeat(1.0, n).ToArray(), ps = new double[n], pc = new double[n];
        double sigma = 0.2, before = Score(start), bestScore = before;
        double[] best = (double[])start.Clone();
        Random random = new(1);
        for (int step = 0; step < steps && sigma > 0.004; step++)
        {
            cancel.ThrowIfCancellationRequested();
            double[][] z = new double[Population][], x = new double[Population][];
            for (int k = 0; k < Population; k++)
            {
                z[k] = new double[n];
                x[k] = new double[n];
                for (int i = 0; i < n; i++)
                {
                    z[k][i] = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
                    x[k][i] = Math.Clamp(mean[i] + sigma * Math.Sqrt(variance[i]) * z[k][i], 0, 1);
                    z[k][i] = (x[k][i] - mean[i]) / (sigma * Math.Sqrt(variance[i]));
                }
            }
            double[] scores = new double[Population];
            Parallel.For(0, Population, new ParallelOptions { CancellationToken = cancel }, k => scores[k] = Score(x[k]));
            int[] order = Enumerable.Range(0, Population).OrderBy(k => scores[k]).ToArray();
            if (scores[order[0]] < bestScore) (bestScore, best) = (scores[order[0]], (double[])x[order[0]].Clone());

            double[] zw = new double[n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < mu; j++) zw[i] += weights[j] * z[order[j]][i];
                mean[i] += sigma * Math.Sqrt(variance[i]) * zw[i];
                ps[i] = (1 - cs) * ps[i] + Math.Sqrt(cs * (2 - cs) * effective) * zw[i];
            }
            double length = Math.Sqrt(ps.Sum(v => v * v));
            bool stall = length / Math.Sqrt(1 - Math.Pow(1 - cs, 2.0 * (step + 1))) / expected < 1.4 + 2 / (n + 1.0);
            for (int i = 0; i < n; i++)
            {
                pc[i] = (1 - cc) * pc[i] + (stall ? Math.Sqrt(cc * (2 - cc) * effective) * Math.Sqrt(variance[i]) * zw[i] : 0);
                double rank = 0;
                for (int j = 0; j < mu; j++) rank += weights[j] * variance[i] * z[order[j]][i] * z[order[j]][i];
                variance[i] = (1 - c1 - cmu) * variance[i] + c1 * pc[i] * pc[i] + cmu * rank;
            }
            sigma = Math.Min(0.4, sigma * Math.Exp(cs / damping * (length / expected - 1)));
            progress?.Report(new FitProgress(step + 1, steps, bestScore));
        }
        EngineSynthSpec fitted = Candidate(best);
        fitted.Pops = preset.Spec.Pops;
        foreach (Tunable t in free) t.Set(fitted, Math.Round(t.Get(fitted), 3));
        return new FitResult(fitted, before, bestScore);
    }
}
