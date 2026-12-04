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
/// Capture, calibration et assistant : HostControls.Capture.cs ; le retour de force (prompt 12) n'est pas encore branché.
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

    /// <summary>Une image : échantillons, détection de périphériques, aperçu. Appelé par <see cref="HostUserData.Update"/>.</summary>
    internal void Update(double deltaSeconds)
    {
        _service.Update(deltaSeconds);
        if (DevicesChanged()) { Rebuild(); _revision++; }
        UpdatePreview();
        UpdateCapture(deltaSeconds);
        if (_testEditing && !_service.IsFeedbackTestRunning) EndFeedbackTest();
    }

    internal void SetSuspended(bool suspended)
    {
        if (suspended == _service.IsSuspended) return;
        if (suspended) Abort(null);
        _service.SetSuspended(suspended);
        Rebuild();
        _revision++;
    }

    internal Action? ProfileChanged { get; set; }

    private void Changed()
    {
        Rebuild();
        ProfileChanged?.Invoke();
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

    // Retour de force : le test exige l'état d'édition du service, levé le temps du test.
    private bool _testEditing;
    private string? _testRefusal;

    public string FeedbackStatus => _service.IsSuspended ? "Volant utilisé par le jeu." : _testRefusal ?? _service.GetFeedbackStatus(Active);

    public IReadOnlyList<HostFfbOutput> FeedbackOutputs
    {
        get
        {
            if (_service.IsSuspended) return [];
            List<HostFfbOutput> outputs = [];
            ProfileFfb ffb = Active.Ffb;
            foreach (ControlDevice device in _listed)
            {
                if (IsKeyboard(device.Identity)) continue;
                foreach (FfbActuator actuator in device.Actuators)
                {
                    bool selected = ffb.Device == device.Identity && (ffb.ActuatorCode == actuator.Code || (ffb.ActuatorCode is null && device.Actuators.Count == 1));
                    outputs.Add(new HostFfbOutput(DeviceId(device.Identity), actuator.Code, $"{device.Identity.Name} · {actuator.Name}", selected));
                }
            }
            return outputs;
        }
    }

    public HostControlsResult SelectFeedbackOutput(string deviceId, int actuatorCode)
    {
        if (_readOnly()) return HostControlsResult.ReadOnly;
        ControlDevice? device = _listed.FirstOrDefault(d => !IsKeyboard(d.Identity) && DeviceId(d.Identity) == deviceId);
        if (device is null || !device.Actuators.Any(a => a.Code == actuatorCode)) return Reject("Cette sortie de retour de force n'existe pas.");
        StopFeedbackTest();
        ControlProfile draft = Active.Clone();
        draft.Ffb = draft.Ffb with { Device = device.Identity, ActuatorCode = actuatorCode };
        return Write(draft);
    }

    public bool StartFeedbackTest()
    {
        _testRefusal = null;
        if (_readOnly() || _service.IsSuspended) return false;
        _service.Feedback.SetEditing(true);
        _testEditing = true;
        string? refusal = _service.Feedback.StartTest(Active.Ffb);
        if (refusal is null) return true;
        _testRefusal = refusal;
        EndFeedbackTest();
        return false;
    }

    public void StopFeedbackTest()
    {
        _service.Feedback.StopTest();
        EndFeedbackTest();
    }

    public bool IsFeedbackTestRunning => _testEditing && _service.IsFeedbackTestRunning;

    private void EndFeedbackTest()
    {
        if (!_testEditing) return;
        _testEditing = false;
        _service.Feedback.SetEditing(false);
    }
}
