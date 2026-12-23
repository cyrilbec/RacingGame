using RacingGame.AI.Limit;
using Xunit;

namespace RacingGame.AI.Tests.Limite;

/// <summary>Règle de stagnation de l'affinage du pilote à la limite : arrêt, resserrement avancé, reprise, désactivation. Sans simuler de tour.</summary>
public sealed class LimitStagnationTests
{
    private const int Generations = 40, Patience = 4;
    private const double MinGain = .02;

    private sealed record Trace(int Stopped, int Shift, int Ran);

    /// <summary>Déroule la règle sur les meilleurs scores donnés ; <paramref name="from"/> reprend à mi-chemin d'un état déjà lu.</summary>
    private static (Trace Trace, double[] History, int Shift) Play(Func<int, double> best, int patience, double[]? history = null, int shift = 0, int from = 0, int until = Generations)
    {
        history ??= [];
        for (int g = from; g < until; g++)
        {
            LimitStagnation.Verdict v = LimitStagnation.After(history, shift, best(g), g, Generations, patience, MinGain);
            (history, shift) = (v.History, v.Shift);
            if (v.Stop) return (new Trace(g, shift, g + 1), history, shift);
        }
        return (new Trace(-1, shift, until), history, shift);
    }

    [Fact]
    public void Disabled_changes_nothing()
    {
        (Trace trace, double[] history, int shift) = Play(_ => 100.0, 0);
        Assert.Equal(-1, trace.Stopped);
        Assert.Empty(history);
        Assert.Equal(0, shift);
        for (int g = 0; g < Generations; g++) Assert.Equal(g / MathF.Max(1f, Generations - 1), LimitStagnation.Progress(g, 0, Generations));
    }

    [Fact]
    public void Progress_is_the_plain_schedule_unless_brought_forward_and_never_exceeds_one()
    {
        Assert.Equal(0f, LimitStagnation.Progress(0, 0, Generations));
        Assert.Equal(1f, LimitStagnation.Progress(Generations - 1, 0, Generations));
        Assert.Equal(1f, LimitStagnation.Progress(30, 20, Generations));
        Assert.True(LimitStagnation.Progress(10, 8, Generations) > LimitStagnation.Progress(10, 0, Generations));
        Assert.Equal(0f, LimitStagnation.Progress(0, 0, 1));
    }

    [Fact]
    public void Infinite_score_never_stops_nor_moves_the_schedule()
    {
        (Trace trace, _, int shift) = Play(_ => double.PositiveInfinity, Patience);
        Assert.Equal(-1, trace.Stopped);
        Assert.Equal(0, shift);
    }

    [Fact]
    public void First_valid_lap_after_infinite_scores_is_a_gain()
    {
        // 100 from the 10th generation on: flat once the first lap is found, so the first window to stagnate ends 4 generations later, not before.
        (Trace trace, _, int shift) = Play(g => g < 10 ? double.PositiveInfinity : 100.0, Patience);
        Assert.True(shift >= Patience);
        Assert.True(trace.Stopped == -1 || trace.Stopped >= 10 + Patience);
    }

    [Fact]
    public void Steady_progress_never_reacts()
    {
        (Trace trace, _, int shift) = Play(g => 100.0 - g * .01, Patience);
        Assert.Equal(-1, trace.Stopped);
        Assert.Equal(0, shift);
    }

    [Fact]
    public void Stagnation_with_wide_draws_brings_the_tightening_forward_then_stops_once_fine()
    {
        (Trace trace, _, int shift) = Play(_ => 100.0, Patience);
        Assert.True(trace.Stopped > 0 && trace.Stopped < Generations - 1, "stops before the end of the schedule");
        // Stopped with draws already fine, after having been brought forward each time by the patience.
        Assert.True(shift > 0 && shift % Patience == 0);
        Assert.Equal(1f, LimitStagnation.Progress(trace.Stopped + 1, shift, Generations));
        // The step before the last shift had not reached the fine draws yet, otherwise it would have stopped there.
        Assert.True(LimitStagnation.Progress(trace.Stopped + 1 - Patience, shift - Patience, Generations) < 1f);
    }

    [Fact]
    public void A_gain_after_a_shift_reopens_the_window()
    {
        // Flat, then .01 per generation: below the minimum over the first window (one shift), above it over the following ones.
        (Trace trace, _, int shift) = Play(g => g < Patience ? 100.0 : 100.0 - (g - Patience + 1) * .01, Patience);
        Assert.Equal(-1, trace.Stopped);
        Assert.Equal(Patience, shift);
    }

    [Fact]
    public void Resuming_mid_way_gives_the_same_verdicts_as_one_go()
    {
        Func<int, double> best = g => g < 6 ? 100.0 - g * .05 : 99.75;
        (Trace whole, double[] historyAll, int shiftAll) = Play(best, Patience);
        Assert.True(whole.Stopped > 0);
        for (int cut = 1; cut <= whole.Stopped; cut++)
        {
            (_, double[] history, int shift) = Play(best, Patience, until: cut);
            (Trace tail, double[] historyEnd, int shiftEnd) = Play(best, Patience, history, shift, cut);
            Assert.Equal(whole.Stopped, tail.Stopped);
            Assert.Equal(historyAll, historyEnd);
            Assert.Equal(shiftAll, shiftEnd);
        }
    }

    [Fact]
    public void Options_default_to_disabled_and_the_state_reads_without_the_new_fields()
    {
        LimitRefineOptions options = new();
        Assert.Equal(0, options.PatienceGenerations);
        Assert.Equal(.02, options.MinGainSeconds);
        Assert.Null(options.Scheduler);
        LimitRefineState state = new(3, [0f], [0f], 99.5, null!);
        Assert.Null(state.History);
        Assert.Equal(0, state.Shift);
        Assert.False(state.Stopped);
    }
}
