using RacingGame.Controls;

namespace RacingGame.Host;

// Périphériques et correspondance des périphériques introuvables d'un profil (onglet « Périphériques »).
public sealed partial class HostControls
{
    private static readonly HostDevice[] NoDevices = [];
    private static readonly HostDeviceIssue[] NoIssues = [];

    private IReadOnlyList<ControlDevice> _listed = [];
    private HostDevice[] _devices = NoDevices;
    private HostDeviceIssue[] _issues = NoIssues;
    private DeviceIdentity[] _issueIdentities = [];
    private readonly Dictionary<string, float[]> _sampleBuffers = [];
    private readonly Dictionary<string, ControlDevice> _deviceById = [];

    public IReadOnlyList<HostDevice> Devices => _service.IsSuspended ? NoDevices : _devices;

    public string? InputStatus => _service.IsSuspended ? null : _service.InputStatus;

    public IReadOnlyList<HostDeviceIssue> Issues => _service.IsSuspended ? NoIssues : _issues;

    /// <summary>Valeurs en direct, indexées comme <see cref="HostDevice.Inputs"/>, normalisées de 0 à 1 (tableau réutilisé).</summary>
    public HostDeviceSample GetSample(string deviceId)
    {
        if (_service.IsSuspended || !_sampleBuffers.TryGetValue(deviceId, out float[]? values) ||
            !_deviceById.TryGetValue(deviceId, out ControlDevice? device)) return default;
        DeviceSample? sample = null;
        IReadOnlyList<DeviceSample> samples = _service.Samples;
        for (int s = 0; s < samples.Count; s++)
            if (ReferenceEquals(samples[s].Device.Identity, device.Identity) || samples[s].Device.Identity == device.Identity) { sample = samples[s]; break; }
        for (int i = 0; i < values.Length; i++)
        {
            InputElement element = device.Inputs[i];
            float raw = 0f;
            bool ok = sample is not null && sample.TryRead(element.Kind, element.Code, out raw);
            values[i] = !ok ? 0f : element.Kind == InputKind.Axis && element.Span > 0
                ? Math.Clamp((float)((raw - element.Minimum) / element.Span), 0f, 1f) : Math.Clamp(raw, 0f, 1f);
        }
        return new HostDeviceSample(values);
    }

    public HostControlsResult TransferDevice(int issueIndex, string deviceId)
    {
        if (_readOnly()) return HostControlsResult.ReadOnly;
        if (issueIndex < 0 || issueIndex >= _issueIdentities.Length) return Reject("Ce périphérique n'a pas de remplaçant à choisir.");
        ControlDevice? next = _listed.FirstOrDefault(d => DeviceId(d.Identity) == deviceId && !IsKeyboard(d.Identity));
        if (next is null) return Reject("Ce périphérique n'est pas connecté.");
        ControlProfile draft = Active.Clone();
        draft.ReassociateDevice(_issueIdentities[issueIndex], next.Identity);
        return Write(draft);
    }

    private bool DevicesChanged()
    {
        IReadOnlyList<ControlDevice> now = _service.Devices;
        if (now.Count != _listed.Count) return true;
        for (int i = 0; i < now.Count; i++)
            if (!ReferenceEquals(now[i], _listed[i]) &&
                (now[i].IsAvailable != _listed[i].IsAvailable || now[i].Identity != _listed[i].Identity ||
                 !ReferenceEquals(now[i].Inputs, _listed[i].Inputs)))
                return true;
        return false;
    }

    private void Rebuild()
    {
        _listed = _service.Devices;
        _devices = _listed.Select(d => new HostDevice(DeviceId(d.Identity), d.Identity.Name, d.IsAvailable, d.Actuators.Count > 0,
            d.Inputs.Select((input, index) => new HostInputInfo(index, input.Name, input.Kind == InputKind.Axis)).ToArray())).ToArray();
        _sampleBuffers.Clear();
        _deviceById.Clear();
        foreach (ControlDevice device in _listed) _deviceById[DeviceId(device.Identity)] = device;
        foreach (HostDevice device in _devices) _sampleBuffers[device.Id] = new float[device.Inputs.Count];
        RebuildIssues();
        RebuildActions();
    }

    private void RebuildIssues()
    {
        HashSet<DeviceIdentity> referenced = [];
        foreach (ActionBindings binding in Active.Bindings)
        {
            if (binding.Axis is { } axis) referenced.Add(axis.Device);
            if (binding.Primary is { } primary) referenced.Add(primary.Device);
            if (binding.Secondary is { } secondary) referenced.Add(secondary.Device);
        }
        if (Active.Ffb.Device is { } output) referenced.Add(output);
        List<HostDeviceIssue> issues = [];
        List<DeviceIdentity> identities = [];
        foreach (DeviceIdentity identity in referenced.Where(d => !IsKeyboard(d)).OrderBy(d => d.Name))
        {
            DeviceMatch match = DeviceMatcher.Resolve(identity, _listed);
            if (match.Device is not null) continue;
            ControlDevice[] candidates = match.Candidates.Count != 0 ? match.Candidates.ToArray() :
                _listed.Where(d => !IsKeyboard(d.Identity) && d.Inputs.Count > 0).ToArray();
            string message = match.Status == DeviceMatchStatus.NeedsConfirmation
                ? $"{identity.Name} · association à confirmer parmi {string.Join(", ", candidates.Select(d => d.Identity.Name))}"
                : $"{identity.Name} · périphérique déconnecté";
            issues.Add(new HostDeviceIssue(identity.Name, message, candidates.Select(d => DeviceId(d.Identity)).ToArray()));
            identities.Add(identity);
        }
        _issues = issues.Count == 0 ? NoIssues : issues.ToArray();
        _issueIdentities = identities.ToArray();
    }
}
