using RacingGame.ForceFeedback;

namespace RacingGame.Controls;

public interface IForceFeedbackHardware : IForceFeedbackOutput, IDisposable
{
    string? OutputIssue { get; }
    void SelectOutput(DeviceIdentity? target, int? actuator, long now, bool acquire);
    void ReleaseOutput();
}

public readonly record struct ForceFeedbackHardwareContext(
    nint Window, Func<bool> HasFocus, Action<IForceFeedbackHardware, long> Tick,
    int FrequencyHz, int? BatchFrequencyHz, Func<bool>? WaitForPhysics);

public delegate IForceFeedbackHardware ForceFeedbackHardwareFactory(ForceFeedbackHardwareContext context);
