namespace RacingGame.Controls;

/// <summary>
/// Gates applied between raw device samples and the driving command: inputs that must be released before they
/// count again, pedals held at rest until they move, and maintained (H-pattern) gear gates. Holds no Godot state.
/// </summary>
public sealed class CommandGates
{
    private readonly HashSet<(DeviceIdentity Device, InputElementId Input)> _mustRelease = [];
    // Some drivers report a stale mid-travel value for a pedal that has not moved since the device was
    // acquired. A pedal axis is held at its rest point until its raw value first differs from that
    // initial reading.
    private readonly Dictionary<(DeviceIdentity Device, int Code), (float Baseline, bool Armed)> _pedalState = [];

    /// <summary>True while a maintained gear gate that is already held when a screen closes must stay armed.</summary>
    public bool AllowHeldGearOnClose { get; set; }

    public bool IsBlocked(DeviceIdentity device, InputElementId input) => _mustRelease.Contains((device, input));

    /// <summary>Forgets the blocked inputs that are no longer held on an available device.</summary>
    public void ReleaseUnheld(IReadOnlyDictionary<DeviceIdentity, DeviceSample> available) =>
        _mustRelease.RemoveWhere(entry => !available.TryGetValue(entry.Device, out var sample)
            || !sample.TryRead(entry.Input.Kind, entry.Input.Code, out float value) || value < 0.5f);

    public bool IsDown(ResolvedAction action) => IsDown(action.Primary) || IsDown(action.Secondary);

    public bool IsDown(ResolvedDigital? slot) => slot is { IsDown: true, Device: { } device } &&
        !_mustRelease.Contains((device.Identity, new(slot.Binding.Kind, slot.Binding.Code)));

    public static bool SlotMatches(ResolvedDigital? slot, DeviceIdentity pressDevice, InputElementId pressInput) =>
        slot is { IsAvailable: true, Device: { } device } && device.Identity == pressDevice &&
        slot.Binding.Code == pressInput.Code && slot.Binding.Kind == pressInput.Kind;

    public IReadOnlyList<DeviceSample> GatePedals(ControlProfile profile, IReadOnlyList<DeviceSample> samples)
    {
        var live = new HashSet<(DeviceIdentity, int)>();
        Dictionary<DeviceIdentity, DeviceSample>? replaced = null;
        foreach (ActionBindings binding in profile.Bindings)
        {
            if (binding.Axis is not { Calibration.Kind: AxisCalibrationKind.Pedal } axis) continue;
            DeviceSample? sample = DeviceMatcher.Resolve(axis.Device, samples.Select(s => s.Device).ToArray()).Device is { } match
                ? samples.First(s => ReferenceEquals(s.Device, match)) : null;
            if (sample is null || !sample.TryRead(InputKind.Axis, axis.Code, out float raw)) continue;
            var key = (sample.Device.Identity, axis.Code);
            live.Add(key);
            if (!_pedalState.TryGetValue(key, out var state)) state = (raw, false);
            if (!state.Armed && raw != state.Baseline) state = (state.Baseline, true);
            _pedalState[key] = state;
            if (state.Armed) continue;
            replaced ??= [];
            var values = replaced.TryGetValue(sample.Device.Identity, out var current)
                ? new Dictionary<InputElementId, float>(current.Values) : new Dictionary<InputElementId, float>(sample.Values);
            values[new InputElementId(InputKind.Axis, axis.Code)] = axis.Calibration.First;
            replaced[sample.Device.Identity] = sample with { Values = values };
        }
        foreach (var key in _pedalState.Keys.Where(k => !live.Contains(k)).ToArray()) _pedalState.Remove(key);
        return replaced is null ? samples
            : samples.Select(s => replaced.TryGetValue(s.Device.Identity, out var r) ? r : s).ToArray();
    }

    public static IEnumerable<ControlAction> HeldGateActions(ControlProfile profile) => profile.Bindings
        .Where(row => row.Action.Kind is ControlActionKind.Gear or ControlActionKind.Reverse &&
            (row.Primary?.Behavior == DigitalBehavior.Held || row.Secondary?.Behavior == DigitalBehavior.Held))
        .Select(row => row.Action);

    public int[] HeldGears(ResolvedControls resolved, ControlAction[] gates, bool requireReleased = true) => gates.Where(action =>
    {
        var row = resolved.Get(action);
        return IsHeldGate(row.Primary, requireReleased) || IsHeldGate(row.Secondary, requireReleased);
    }).Select(action => action.Kind == ControlActionKind.Reverse ? -1 : action.Gear).ToArray();

    private bool IsHeldGate(ResolvedDigital? slot, bool requireReleased) =>
        slot is { IsDown: true, Binding.Behavior: DigitalBehavior.Held } && (!requireReleased || IsDown(slot));

    public static HashSet<DeviceIdentity> ConnectedGearDevices(ResolvedControls resolved, ControlAction[] gates)
    {
        HashSet<DeviceIdentity> devices = [];
        foreach (ControlAction action in gates)
        {
            var row = resolved.Get(action);
            if (row.Primary is { IsAvailable: true, Binding.Behavior: DigitalBehavior.Held, Device: { } primary })
                devices.Add(primary.Identity);
            if (row.Secondary is { IsAvailable: true, Binding.Behavior: DigitalBehavior.Held, Device: { } secondary })
                devices.Add(secondary.Identity);
        }
        return devices;
    }

    /// <summary>Requires every pressed button of the given devices (all available ones when null) to be released first.</summary>
    public void BlockHeld(IReadOnlyList<DeviceSample> samples, ControlProfile profile, HashSet<DeviceIdentity>? filter = null)
    {
        foreach (DeviceSample sample in samples)
        {
            if (!sample.Device.IsAvailable || filter is not null && !filter.Contains(sample.Device.Identity)) continue;
            foreach (var (input, value) in sample.Values)
            {
                if (input.Kind == InputKind.Axis || value < 0.5f) continue;
                var key = (sample.Device.Identity, input);
                if (AllowHeldGearOnClose && IsGateInput(profile, samples, key.Identity, input))
                    _mustRelease.Remove(key);
                else
                    _mustRelease.Add(key);
            }
        }
    }

    /// <summary>Stops requiring release for the inputs bound to a maintained gear gate.</summary>
    public void ReleaseGateInputs(ControlProfile profile, IReadOnlyList<DeviceSample> samples) =>
        _mustRelease.RemoveWhere(key => IsGateInput(profile, samples, key.Device, key.Input));

    private static bool IsGateInput(ControlProfile profile, IReadOnlyList<DeviceSample> samples,
        DeviceIdentity identity, InputElementId input) =>
        HeldGateActions(profile).Select(profile.GetBindings)
            .Any(row => MatchesGate(row.Primary, samples, identity, input) || MatchesGate(row.Secondary, samples, identity, input));

    private static bool MatchesGate(DigitalBinding? binding, IReadOnlyList<DeviceSample> samples,
        DeviceIdentity identity, InputElementId input) =>
        binding is { Behavior: DigitalBehavior.Held } && binding.Code == input.Code && binding.Kind == input.Kind &&
        DeviceMatcher.Resolve(binding.Device, samples.Select(sample => sample.Device)).Device?.Identity == identity;
}
