using RacingGame.Audio;

namespace EngineSound;

/// <summary>
/// Régime d'un enregistrement. Les raies seules laissent des ambiguïtés (moitié, triple…) : elles ne servent qu'à proposer
/// des candidats, départagés en rendant le synthétiseur à chacun et en comparant la position des raies.
/// </summary>
public static class RpmEstimator
{
    private const int PeakWindow = 32768, PeakLimit = 48, Distinct = 12, Expanded = 4;
    private const double PeakTopHz = 2000, FineTopHz = 1000, PriorWeight = 0.3, SureMargin = 0.05;
    private static readonly double[] Ratios = [1.0 / 3, 0.5, 2.0 / 3, 1.5, 2, 3];

    /// <summary>Le meilleur régime et, s'il reste un doute, le second.</summary>
    public sealed record Estimate(double Rpm, double? Other);

    private sealed record Peak(double Hz, double Weight);

    public static Estimate Find(float[] samples, EnginePreset preset, bool onLoad, bool interior)
    {
        List<Peak> peaks = Peaks(samples);
        double low = preset.IdleRpm * 0.85, high = preset.RedlineRpm * 1.08;
        List<(double Rpm, double Score)> grid = [];
        for (double rpm = low; rpm <= high; rpm *= 1.0004) grid.Add((rpm, Score(peaks, rpm)));
        double max = grid.Max(g => g.Score), min = grid.Min(g => g.Score);
        double[] reference = Fine(samples);
        var ranked = Candidates(grid, low, high).AsParallel().Select(rpm =>
        {
            double prior = (Score(peaks, rpm) - min) / Math.Max(max - min, 1e-12);
            return (Rpm: rpm, Score: Correlation(reference, Fine(Render(preset, rpm, onLoad, interior))) + PriorWeight * prior);
        }).OrderByDescending(r => r.Score).ThenBy(r => r.Rpm).ToList();
        var best = ranked[0];
        var other = ranked.FirstOrDefault(r => Math.Abs(r.Rpm / best.Rpm - 1) > 0.03);
        return new Estimate(Math.Round(best.Rpm), other.Rpm > 0 && best.Score - other.Score < SureMargin ? Math.Round(other.Rpm) : null);
    }

    /// <summary>Vrai si le régime, cherché autour de <paramref name="rpm"/>, diffère d'une moitié du fichier à l'autre.</summary>
    public static bool IsUnstable(float[] samples, double rpm)
    {
        int half = samples.Length / 2;
        if (half < Calibration.Window) return false;
        double Near(float[] part)
        {
            List<Peak> peaks = Peaks(part);
            return Enumerable.Range(-200, 401).Select(i => rpm * (1 + i * 0.0004)).MaxBy(r => Score(peaks, r));
        }
        return Math.Abs(Near(samples[..half]) / Near(samples[half..]) - 1) > 0.02;
    }

    /// <summary>Raies qui émergent de la médiane locale, les plus fortes d'abord.</summary>
    private static List<Peak> Peaks(float[] samples)
    {
        double[] db = Decibels(Calibration.Power(samples, PeakWindow, 4), PeakWindow, PeakTopHz, 1e-8);
        double hzPerBin = LoopSet.Rate / (double)PeakWindow;
        int half = (int)(60 / hzPerBin);
        double[] window = new double[2 * half + 1];
        List<Peak> peaks = [];
        for (int i = (int)(20 / hzPerBin); i < db.Length - 3; i++)
        {
            if (!(db[i] > db[i - 1] && db[i] >= db[i + 1] && db[i] >= db[i - 2] && db[i] >= db[i + 2])) continue;
            int from = Math.Max(1, i - half), count = Math.Min(db.Length - from, window.Length);
            Array.Copy(db, from, window, 0, count);
            Array.Sort(window, 0, count);
            if (db[i] - window[count / 2] <= 3) continue;
            double shift = 0.5 * (db[i - 1] - db[i + 1]) / (db[i - 1] - 2 * db[i] + db[i + 1] - 1e-12);
            peaks.Add(new Peak((i + shift) * hzPerBin, Math.Pow(10, db[i] / 40)));
        }
        return peaks.OrderByDescending(p => p.Weight).Take(PeakLimit).ToList();
    }

    private static double[] Decibels(double[] power, int size, double topHz, double floor)
    {
        double[] db = new double[(int)(topHz * size / LoopSet.Rate) + 3];
        double max = 1e-30;
        for (int i = (int)(20.0 * size / LoopSet.Rate); i < db.Length; i++) max = Math.Max(max, power[i]);
        for (int i = 0; i < db.Length; i++) db[i] = 10 * Math.Log10(power[i] / max + floor);
        return db;
    }

    /// <summary>Poids des raies tombant sur un ordre du cycle moteur, moins ce que le hasard en placerait.</summary>
    private static double Score(List<Peak> peaks, double rpm)
    {
        double cycle = rpm / 120, score = 0;
        foreach (Peak p in peaks)
        {
            double tolerance = Math.Min(2 + p.Hz * 0.002, cycle * 0.4);
            double distance = Math.Abs(p.Hz - Math.Max(1, Math.Round(p.Hz / cycle)) * cycle);
            score += p.Weight * (Math.Max(0, 1 - distance / tolerance) - tolerance / cycle);
        }
        return score;
    }

    private static List<double> Candidates(List<(double Rpm, double Score)> grid, double low, double high)
    {
        List<double> found = [];
        foreach (var (rpm, _) in grid.OrderByDescending(g => g.Score))
        {
            if (found.All(f => Math.Abs(rpm / f - 1) > 0.03)) found.Add(rpm);
            if (found.Count >= Distinct) break;
        }
        foreach (double rpm in found.Take(Expanded).ToList())
            foreach (double ratio in Ratios)
            {
                double target = rpm * ratio;
                if (target < low || target > high) continue;
                double refined = grid.Where(g => Math.Abs(g.Rpm / target - 1) < 0.01).OrderByDescending(g => g.Score)
                    .Select(g => g.Rpm).FirstOrDefault(target);
                if (found.All(f => Math.Abs(refined / f - 1) > 0.015)) found.Add(refined);
            }
        return found;
    }

    /// <summary>Structure fine du spectre : niveau au-dessus de la médiane locale.</summary>
    private static double[] Fine(float[] samples)
    {
        double[] db = Decibels(Calibration.Power(samples, Calibration.Window, 4), Calibration.Window, FineTopHz + 100, 1e-7);
        double[] fine = new double[(int)(FineTopHz * Calibration.Window / LoopSet.Rate)];
        double[] window = new double[33];
        for (int i = 8; i < fine.Length; i++)
        {
            Array.Copy(db, Math.Max(0, i - 16), window, 0, window.Length);
            Array.Sort(window);
            fine[i] = Math.Max(0, db[i] - window[16]);
        }
        return fine;
    }

    private static double Correlation(double[] a, double[] b)
    {
        double ab = 0, aa = 1e-12, bb = 1e-12;
        for (int i = 0; i < a.Length; i++) { ab += a[i] * b[i]; aa += a[i] * a[i]; bb += b[i] * b[i]; }
        return ab / Math.Sqrt(aa * bb);
    }

    private static float[] Render(EnginePreset preset, double rpm, bool onLoad, bool interior)
    {
        EngineSynthCore core = new(preset.Spec, LoopSet.Rate, preset.IdleRpm, preset.RedlineRpm, 7);
        double load = onLoad ? 1 : 0;
        for (int i = 0; i < LoopSet.Rate / 3; i++) core.Step(rpm, load, false, out _);
        float[] x = new float[LoopSet.Rate];
        for (int i = 0; i < x.Length; i++)
        {
            double ext = core.Step(rpm, load, false, out double inside);
            x[i] = (float)(interior ? inside : ext);
        }
        return x;
    }
}
