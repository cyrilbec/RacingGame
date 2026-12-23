namespace RacingGame.AI.Limit;

/// <summary>
/// Stagnation rule of <see cref="LimitRefiner"/>, pure: from the best score after each generation, says whether to bring the tightening of the draws forward or to stop.
/// Stagnating means that the best score gained less than <c>minGain</c> over the last <c>patience</c> generations.
/// </summary>
internal static class LimitStagnation
{
    /// <summary>What to do after a generation. <paramref name="History"/> holds the best scores of the last generations, <paramref name="Shift"/> the generations by which the tightening was brought forward.</summary>
    internal readonly record struct Verdict(double[] History, int Shift, bool Stop);

    /// <summary>Share (0 to 1) of the tightening of the draws reached by <paramref name="generation"/> once the schedule was brought forward by <paramref name="shift"/> generations.</summary>
    internal static float Progress(int generation, int shift, int generations) => MathF.Min(1f, (generation + shift) / MathF.Max(1f, generations - 1));

    /// <summary>
    /// Verdict after <paramref name="generation"/> (0-based) which ended on <paramref name="best"/>. With no patience (0) nothing changes: no history, no shift, no stop.
    /// While no valid lap was found (infinite score) the search goes on. A stagnation with the draws still wide brings the tightening forward by <paramref name="patience"/> generations
    /// and opens a new window instead of stopping, so that the fine gain is not lost; it stops only once the draws are already fine.
    /// </summary>
    internal static Verdict After(double[] history, int shift, double best, int generation, int generations, int patience, double minGain)
    {
        if (patience <= 0) return new Verdict(history, shift, false);
        int keep = Math.Min(history.Length, patience);
        double[] window = new double[keep + 1];
        Array.Copy(history, history.Length - keep, window, 0, keep);
        window[keep] = best;
        if (keep < patience || double.IsPositiveInfinity(best) || window[0] - best >= minGain) return new Verdict(window, shift, false);
        if (Progress(generation + 1, shift, generations) >= 1f) return new Verdict(window, shift, true);
        return new Verdict([best], shift + patience, false);
    }
}
