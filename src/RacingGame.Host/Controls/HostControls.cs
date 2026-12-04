using RacingGame.Controls;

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

/// <summary>
/// Commandes côté hôte, hors partie (contrat-controles.md) : périphériques, profils, liaisons, aperçu. Partage le
/// <see cref="ControlsService"/> de <see cref="HostUserData"/>. Édition immédiate : chaque écriture clone le profil actif, le valide,
/// puis l'écrit par <see cref="ControlsService.Apply"/> ; refus → <see cref="HostControlsResult.Rejected"/>, rien n'est écrit.
/// La capture, la calibration et l'assistant (prompt 11), le retour de force (prompt 12) ne sont pas encore branchés.
/// </summary>
public sealed partial class HostControls
{
    private readonly ControlsService _service;
    private readonly Func<bool> _readOnly;
    private readonly List<string> _messages = [];
    private long _revision;

    internal HostControls(ControlsService service, Func<bool> readOnly)
    {
        _service = service;
        _readOnly = readOnly;
        Rebuild();
    }

    public long Revision => _revision;
    public bool IsSuspended => _service.IsSuspended;
    public IReadOnlyList<string> Messages => _messages;

    public void NotifyKeyPress(int code) { }   // capture : prompt 11
    public void SetFocused(bool focused) => _service.SetFocused(focused);

    /// <summary>Une image : échantillons, détection de périphériques, aperçu. Appelé par <see cref="HostUserData.Update"/>.</summary>
    internal void Update(double deltaSeconds)
    {
        _service.Update(deltaSeconds);
        if (DevicesChanged()) { Rebuild(); _revision++; }
        UpdatePreview();
    }

    internal void SetSuspended(bool suspended)
    {
        if (suspended == _service.IsSuspended) return;
        _service.SetSuspended(suspended);
        Rebuild();
        _revision++;
    }

    private void Changed()
    {
        Rebuild();
        ResetPreview();
        _revision++;
    }

    private HostControlsResult Reject(string message)
    {
        _messages.Clear();
        _messages.Add(message);
        _revision++;
        return HostControlsResult.Rejected;
    }

    /// <summary>Valide puis écrit le profil ; le profil actif devient <paramref name="draft"/>.</summary>
    private HostControlsResult Write(ControlProfile draft)
    {
        if (_readOnly()) return HostControlsResult.ReadOnly;
        string name = draft.Name.Trim();
        if (name.Length == 0) return Reject("Le nom du profil est vide.");
        if (name.Length > MaxNameLength) return Reject($"Le nom du profil dépasse {MaxNameLength} caractères.");
        if (_service.Library.Profiles.Any(p => p.Id != draft.Id && StringComparer.OrdinalIgnoreCase.Equals(p.Name.Trim(), name)))
            return Reject("Un profil porte déjà ce nom.");
        IReadOnlyList<ProfileIssue> issues = ProfileValidation.Validate(draft, _service.Devices);
        if (issues.Count > 0)
        {
            _messages.Clear();
            foreach (ProfileIssue issue in issues) _messages.Add(issue.Message);
            _revision++;
            return HostControlsResult.Rejected;
        }
        if (_service.Apply(draft) is { } error) return Reject(error);
        _messages.Clear();
        Changed();
        return HostControlsResult.Applied;
    }

    private const int MaxNameLength = 80;

    private ControlProfile Active => _service.ActiveProfile;

    private static string DeviceId(DeviceIdentity identity) => $"{identity.Backend}:{identity.InstanceId}";

    private static bool IsKeyboard(DeviceIdentity device) => device.Backend == ControlDefaults.KeyboardDevice.Backend;

    // Prompts 11 et 12 : capture, calibration, assistant, retour de force.
    public void BeginIdentification(int issueIndex) { }
    public void BeginCapture(string actionId, HostBindingSlot slot) { }
    public void BeginCalibration(string actionId) { }
    public void StartWizard() { }
    public HostCaptureState Capture { get; } = new(HostCapturePhase.Idle, null, "", [], 0, 0, null);
    public void ChooseCandidate(int index, bool held) { }
    public void ConfirmMeasure() { }
    public HostControlsResult ResolveConflict(bool replace) => HostControlsResult.Rejected;
    public void CancelCapture() { }

    public string FeedbackStatus => throw new NotImplementedException();
    public IReadOnlyList<HostFfbOutput> FeedbackOutputs => throw new NotImplementedException();
    public HostControlsResult SelectFeedbackOutput(string deviceId, int actuatorCode) => throw new NotImplementedException();
    public bool StartFeedbackTest() => throw new NotImplementedException();
    public void StopFeedbackTest() => throw new NotImplementedException();
    public bool IsFeedbackTestRunning => throw new NotImplementedException();
}
