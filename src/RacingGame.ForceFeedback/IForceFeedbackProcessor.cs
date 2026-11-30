using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.ForceFeedback;

/// <summary>Force-feedback processing stage: turns the steering torque samples into the command sent to the output.</summary>
public interface IForceFeedbackProcessor
{
    int GlobalGainPercent { get; set; }
    ForceFeedbackTelemetry Update(SteeringTorqueSample? candidate, long attempt, bool running, long now,
        IForceFeedbackOutput output, bool focused = true, Func<long, bool>? permitSend = null);
    ForceFeedbackTelemetry Stop(long now, IForceFeedbackOutput output);
}

/// <summary>Builds a processor for the given settings, global gain, simulation rate and loaded steering mechanics (null: none).</summary>
public delegate IForceFeedbackProcessor ForceFeedbackProcessorFactory(
    ForceFeedbackSettings settings, int globalGainPercent, SimulationRate rate, SteeringSystemSpecs? system);

/// <summary>A selectable processing stage. <paramref name="UsesMixSettings"/>: the stage reads the mix sliders of the profile.</summary>
public sealed record ForceFeedbackProcessorDescriptor(
    string Id, string DisplayName, bool UsesMixSettings, ForceFeedbackProcessorFactory Create);
