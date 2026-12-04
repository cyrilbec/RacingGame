namespace RacingGame.Host;

public enum HostControlsResult : byte { Applied = 0, Rejected = 1, Conflict = 2, ReadOnly = 3 }
public enum HostBindingSlot : byte { Axis = 0, Primary = 1, Secondary = 2 }
public sealed record HostDevice(string Id, string Name, bool IsAvailable, bool HasForceFeedback, IReadOnlyList<HostInputInfo> Inputs);
public sealed record HostInputInfo(int Index, string Name, bool IsAxis);
public readonly record struct HostDeviceSample(ReadOnlyMemory<float> Values);
public sealed record HostDeviceIssue(string ProfileDeviceName, string Message, IReadOnlyList<string> CandidateDeviceIds);
public sealed record HostProfileInfo(string Id, string Name);
public sealed record HostActionInfo(string Id, string Label, string Group, bool IsAxis, bool CanHold);
public sealed record HostBindingView(string DeviceId, string Label, bool Held);
public sealed record HostActionBindings(HostBindingView? Axis, HostBindingView? Primary, HostBindingView? Secondary,
    float StartDeadzone, float EndDeadzone, bool Inverted, bool IsSteering);
public enum HostCapturePhase : byte { Idle = 0, Baseline = 1, Listen = 2, Choose = 3, Measure = 4, Conflict = 5 }
public sealed record HostCaptureCandidate(string Label, float Level, bool CanHold);
public readonly record struct HostCaptureState(HostCapturePhase Phase, string? ActionId, string Prompt,
    IReadOnlyList<HostCaptureCandidate> Candidates, int MeasureStep, int MeasureSteps, string? ConflictActionId);
public sealed record HostFfbOutput(string DeviceId, int ActuatorCode, string Label, bool Selected);
public readonly record struct HostDrivingPreview(float Steering, float Throttle, float Brake, float Clutch, float Handbrake,
    int? HPatternPosition, int? RequestedGear, int? EngagedGear, string? GearDiagnostic, bool GearConfirmationRequired);

/// <summary>Commandes côté hôte, hors partie (contrat-controles.md) ; déclarée au prompt 02, corps aux prompts 10 à 13.</summary>
public sealed class HostControls
{
    internal HostControls() { }

    public long Revision => throw new NotImplementedException();
    public bool IsSuspended => throw new NotImplementedException();
    public IReadOnlyList<string> Messages => throw new NotImplementedException();
    public void NotifyKeyPress(int code) => throw new NotImplementedException();
    public void SetFocused(bool focused) => throw new NotImplementedException();

    public IReadOnlyList<HostDevice> Devices => throw new NotImplementedException();
    public HostDeviceSample GetSample(string deviceId) => throw new NotImplementedException();
    public string? InputStatus => throw new NotImplementedException();
    public IReadOnlyList<HostDeviceIssue> Issues => throw new NotImplementedException();
    public void BeginIdentification(int issueIndex) => throw new NotImplementedException();
    public HostControlsResult TransferDevice(int issueIndex, string deviceId) => throw new NotImplementedException();

    public IReadOnlyList<HostProfileInfo> Profiles => throw new NotImplementedException();
    public string ActiveProfileId => throw new NotImplementedException();
    public HostControlsResult SelectProfile(string id) => throw new NotImplementedException();
    public HostControlsResult NewProfile(string name) => throw new NotImplementedException();
    public HostControlsResult DuplicateProfile(string name) => throw new NotImplementedException();
    public HostControlsResult RenameProfile(string name) => throw new NotImplementedException();
    public HostControlsResult RestoreProfile() => throw new NotImplementedException();

    public IReadOnlyList<HostActionInfo> Actions => throw new NotImplementedException();
    public HostActionBindings GetBindings(string actionId) => throw new NotImplementedException();
    public HostControlsResult ClearBinding(string actionId, HostBindingSlot slot) => throw new NotImplementedException();
    public HostControlsResult SetBindingBehavior(string actionId, HostBindingSlot slot, bool held) => throw new NotImplementedException();
    public HostControlsResult SetAxisTuning(string actionId, float startDeadzone, float endDeadzone, bool inverted) => throw new NotImplementedException();
    public HostControlsResult RestoreAction(string actionId) => throw new NotImplementedException();

    public void BeginCapture(string actionId, HostBindingSlot slot) => throw new NotImplementedException();
    public void BeginCalibration(string actionId) => throw new NotImplementedException();
    public void StartWizard() => throw new NotImplementedException();
    public HostCaptureState Capture => throw new NotImplementedException();
    public void ChooseCandidate(int index, bool held) => throw new NotImplementedException();
    public void ConfirmMeasure() => throw new NotImplementedException();
    public HostControlsResult ResolveConflict(bool replace) => throw new NotImplementedException();
    public void CancelCapture() => throw new NotImplementedException();

    public string FeedbackStatus => throw new NotImplementedException();
    public IReadOnlyList<HostFfbOutput> FeedbackOutputs => throw new NotImplementedException();
    public HostControlsResult SelectFeedbackOutput(string deviceId, int actuatorCode) => throw new NotImplementedException();
    public bool StartFeedbackTest() => throw new NotImplementedException();
    public void StopFeedbackTest() => throw new NotImplementedException();
    public bool IsFeedbackTestRunning => throw new NotImplementedException();

    public HostDrivingPreview Preview => throw new NotImplementedException();
    public void ConfirmGearPosition() => throw new NotImplementedException();
}
