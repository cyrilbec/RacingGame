namespace RacingGame.ForceFeedback;

public enum ForceFeedbackStatus
{
    Disabled, Ready, Active, Simulated, DeviceNotFound, Unsupported, AcquisitionLost, Unfocused,
    Resetting, Stale, SessionStopped, NoTorque, ZeroGain, OutputFault
}

/// <summary>Called by a single output worker. StopForce must neutralize and stop any active effect.</summary>
public interface IForceFeedbackOutput
{
    ForceFeedbackStatus Status { get; }
    bool IsSimulated => false;
    float? LastSentNormalized => null;
    /// <summary>Fresh torque measured by the actuator, when the adapter can obtain it.</summary>
    float? MeasuredTorqueNm => null;
    bool TrySend(float normalized);
    void StopForce();
}

/// <summary>In-memory output for replay, tests and the in-game preview.</summary>
public sealed class SimulatedForceFeedbackOutput : IForceFeedbackOutput
{
    public ForceFeedbackStatus Status { get; set; } = ForceFeedbackStatus.Ready;
    public bool IsSimulated => true;
    public float Command { get; private set; }
    public long SendCount { get; private set; }
    public long StopCount { get; private set; }

    public bool TrySend(float normalized)
    {
        if (Status != ForceFeedbackStatus.Ready) return false;
        Command = normalized;
        SendCount++;
        return true;
    }

    public void StopForce()
    {
        Command = 0f;
        StopCount++;
    }
}
