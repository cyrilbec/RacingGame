using System.Diagnostics;
using RacingGame.ForceFeedback;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace CarWorkshop;

/// <summary>Le traitement du jeu, alimenté pas à pas hors temps réel : couple de colonne en entrée, consigne à la base en N·m en sortie.</summary>
public sealed class Chain
{
    private readonly ForceFeedbackProcessor _processor;
    private readonly SimulatedForceFeedbackOutput _output = new();
    private readonly ForceFeedbackSettings _settings;
    private readonly int _hz, _ffbHz;
    private SteeringTorqueAccumulator _mean;
    private long _tick, _sent;

    public Chain(Built car, Player player, int hz = Runner.Hz)
    {
        (_settings, _hz, _ffbHz) = (car.Settings, hz, Math.Min(player.FfbHz, hz));
        _processor = new ForceFeedbackProcessor(car.Settings, player.GainPercent, new SimulationRate(hz), car.System);
    }

    /// <summary>Consigne à la base, positive à gauche quelle que soit l'option « Sens » du joueur.</summary>
    public float OutputNm { get; private set; }

    /// <summary>Un pas de physique. À une cadence FFB plus basse, les pas sont moyennés comme en jeu et la consigne tient entre deux envois.</summary>
    public float Push(in ForceFeedbackOutput torque, float wheelRad, float lockExcessRad = 0)
    {
        long now = Stopwatch.Frequency + ++_tick * Stopwatch.Frequency / _hz;
        SteeringTorqueSample sample = SteeringTorqueSample.From(in torque, 1, _tick, now, lockExcessRad, wheelRad);
        _mean.Add(in sample);
        if (_tick * _ffbHz / _hz == (_tick - 1) * _ffbHz / _hz) return OutputNm;
        ForceFeedbackTelemetry point = _processor.Update(_mean.Mean(in sample) with { Batches = _mean.Count }, 1, true, now, _output);
        _mean = default;
        _sent++;
        return OutputNm = point.ProcessedTorqueNm.GetValueOrDefault() * _settings.Sign;
    }
}
