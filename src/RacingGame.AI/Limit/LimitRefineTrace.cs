using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.AI.Limit;

/// <summary>One sample of the path a trial really drove: ground position (X, Y) and speed, in metres and metres per second.</summary>
public readonly record struct LimitTracePoint(float X, float Y, float Speed);

/// <summary>
/// One trial of a generation of <see cref="LimitRefiner"/>, as it was judged. <paramref name="ZoneCost"/> is the time plus the penalties of each zone, averaged over the counted laps (NaN: zone not
/// judged). <paramref name="Path"/> is the lap shown: the one that was lost, otherwise the fastest counted one; <paramref name="Lap"/> is its index (0 starts from the grid).
/// </summary>
public sealed record LimitRefineTrial(double Score, bool Lost, string? LossReason, int LossZone, int Contacts, int Offences, double[] ZoneCost, int Lap, LimitTracePoint[] Path);

/// <summary>
/// Everything a generation tried and what the search kept of it. The first trial is the centre of the draws, <paramref name="Centre"/>. <paramref name="Shrink"/> is the width of the draws, as a share of
/// the first ones. <paramref name="Winners"/> gives for each zone the trial that weighed most in the move of the centre there (-1: nothing was learnt in that zone).
/// </summary>
public sealed record LimitRefineGeneration(int Generation, float Shrink, double BestScore, LimitTuning Centre, LimitTuning Best, int[] Winners, LimitRefineTrial[] Trials);

/// <summary>Samples the path of a trial next to its <see cref="LimitLapWatch"/>; only reads the state, so the solver still builds no presentation.</summary>
internal sealed class LimitPathRecorder(LimitLapWatch watch, AiDriver driver) : IPresentationFreeObserver
{
    private readonly List<List<LimitTracePoint>> _laps = [];
    private double _next;

    public void See(PublishedStep step)
    {
        int lap = driver.LoopsCompleted;
        watch.See(step);
        bool opens = _laps.Count <= lap;
        while (_laps.Count <= lap) _laps.Add([]);
        double now = step.SimulationTimeSeconds;
        // Each lap has its own clock: its first sample is its start.
        if (!opens && now < _next) return;
        _next = (opens ? now : _next) + LimitRefiner.TraceSeconds;
        VehicleState state = step.Vehicle.State;
        Vector3 at = state.PositionMeters;
        _laps[lap].Add(new LimitTracePoint(at.X, at.Y, state.LinearVelocityMps.Length()));
    }

    public LimitTracePoint[] Lap(int lap) => lap >= 0 && lap < _laps.Count ? [.. _laps[lap]] : [];
}
