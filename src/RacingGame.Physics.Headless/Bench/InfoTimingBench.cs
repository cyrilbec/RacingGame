using System.Diagnostics;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Durée murale mesurée dans un contrôle bloquant pour information seulement : à afficher sur une ligne « ~ », hors empreinte.
/// Elle ne décide d'aucun verdict : une mesure avec seuil relève du banc (<see cref="CostBench"/>).
/// </summary>
internal readonly struct InfoTimingBench
{
    private readonly long _start;

    private InfoTimingBench(long start) => _start = start;

    public static InfoTimingBench Start() => new(Stopwatch.GetTimestamp());

    /// <summary>Ticks écoulés, à l'échelle de <see cref="Stopwatch.Frequency"/>.</summary>
    public long Ticks => Stopwatch.GetTimestamp() - _start;

    public double Seconds => Stopwatch.GetElapsedTime(_start).TotalSeconds;

    public double Microseconds => Stopwatch.GetElapsedTime(_start).TotalMilliseconds * 1000;
}
