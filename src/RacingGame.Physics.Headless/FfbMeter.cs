using System.Diagnostics;
using RacingGame.ForceFeedback;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Passe le couple de colonne d'une manœuvre dans la chaîne de sortie réelle (<see cref="ForceFeedbackProcessor"/>, réglages par défaut :
/// poids 0,19, base 12 N·m, aucun filtre ni rampe) et rend le couple demandé à la base avant l'écrêtage de sécurité. Mesure seulement.
/// </summary>
internal sealed class FfbMeter
{
    private readonly ForceFeedbackProcessor _processor;
    private readonly SimulatedForceFeedbackOutput _output = new();
    private readonly int _hz;
    private long _tick;

    public FfbMeter(VehicleSpecs specs, int hz, SteeringSystemSpecs? system = null, ForceFeedbackSettings? settings = null)
    {
        _hz = hz;
        _processor = new(settings ?? new ForceFeedbackSettings(GainRampSeconds: 0f), 100, new SimulationRate(hz), system ?? specs.Steering?.System);
    }

    /// <summary>
    /// Couple demandé à la base (N·m, signé, avant le plafond de sécurité) pour le pas qui vient d'être calculé, et sa part due au poids et aux
    /// gains seuls (sans la mécanique de direction du véhicule, effort physique additionnel de la colonne : inertie, frottement, amortissement).
    /// <paramref name="ticks"/> : pas du solveur écoulés depuis l'appel précédent (la chaîne de sortie tourne plus lentement que le solveur).
    /// </summary>
    public (float Total, float Weighted) Update(in ForceFeedbackOutput? output, float wheelAngleRad, int ticks = 1)
    {
        if (output is not { } value) return (0f, 0f);
        _tick += ticks;
        long stamp = (long)(_tick * (double)Stopwatch.Frequency / _hz);
        ForceFeedbackTelemetry mixed = _processor.Update(SteeringTorqueSample.From(in value, 1, _tick, stamp, 0f, wheelAngleRad), 1, true, stamp, _output);
        float total = mixed.BeforeLimitNm.GetValueOrDefault();
        return (total, total - mixed.SteeringSystemNm.GetValueOrDefault());
    }

    /// <summary>Plus petit rang atteint par <paramref name="sorted"/> pour le centile <paramref name="fraction"/> (0 à 1) d'une liste triée.</summary>
    public static float Percentile(List<float> sorted, float fraction) =>
        sorted.Count == 0 ? float.NaN : sorted[Math.Min(sorted.Count - 1, (int)MathF.Ceiling(fraction * sorted.Count) - 1)];
}
