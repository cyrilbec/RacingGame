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
    // Dernière image qui a lu chaque pédale : remplace l'ensemble « vivant » (aucune allocation en régime établi).
    private readonly Dictionary<(DeviceIdentity Device, int Code), int> _pedalStamp = [];
    private readonly List<(DeviceIdentity Device, int Code)> _stalePedals = [];
    private int _pedalFrame;
    // Prédicat de ReleaseUnheld créé une fois : un lambda capturant l'argument allouerait à chaque appel.
    private readonly Predicate<(DeviceIdentity Device, InputElementId Input)> _isReleasable;
    private IReadOnlyDictionary<DeviceIdentity, DeviceSample> _releaseAvailable = EmptyAvailable;
    private static readonly Dictionary<DeviceIdentity, DeviceSample> EmptyAvailable = [];

    public CommandGates() => _isReleasable = entry => !_releaseAvailable.TryGetValue(entry.Device, out var sample)
        || !sample.TryRead(entry.Input.Kind, entry.Input.Code, out float value) || value < 0.5f;

    /// <summary>True while a maintained gear gate that is already held when a screen closes must stay armed.</summary>
    public bool AllowHeldGearOnClose { get; set; }

    public bool IsBlocked(DeviceIdentity device, InputElementId input) => _mustRelease.Contains((device, input));

    /// <summary>Forgets the blocked inputs that are no longer held on an available device.</summary>
    public void ReleaseUnheld(IReadOnlyDictionary<DeviceIdentity, DeviceSample> available)
    {
        if (_mustRelease.Count == 0) return;
        _releaseAvailable = available;
        _mustRelease.RemoveWhere(_isReleasable);
        _releaseAvailable = EmptyAvailable;
    }

    public bool IsDown(ResolvedAction action) => IsDown(action.Primary) || IsDown(action.Secondary);

    public bool IsDown(ResolvedDigital? slot) => slot is { IsDown: true, Device: { } device } &&
        !_mustRelease.Contains((device.Identity, new(slot.Binding.Kind, slot.Binding.Code)));

    public static bool SlotMatches(ResolvedDigital? slot, DeviceIdentity pressDevice, InputElementId pressInput) =>
        slot is { IsAvailable: true, Device: { } device } && device.Identity == pressDevice &&
        slot.Binding.Code == pressInput.Code && slot.Binding.Kind == pressInput.Kind;

    /// <summary>
    /// Échantillons avec les pédales non armées tenues à leur point de repos. Sans allocation en régime établi, y compris tant qu'une
    /// pédale n'est pas armée : la liste et les jeux de valeurs retournés sont des réserves valables jusqu'au prochain appel.
    /// </summary>
    public IReadOnlyList<DeviceSample> GatePedals(ControlProfile profile, IReadOnlyList<DeviceSample> samples)
    {
        int frame = ++_pedalFrame, touched = 0;
        bool anyGated = false;
        Dictionary<DeviceIdentity, DeviceSample>? replaced = null; // repli : valeurs d'un type inattendu
        List<ActionBindings> rows = profile.Bindings;
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Axis is not { Calibration.Kind: AxisCalibrationKind.Pedal } axis) continue;
            DeviceSample? sample = DeviceMatcher.ResolveExact(axis.Device, samples);
            if (sample is null || !sample.TryRead(InputKind.Axis, axis.Code, out float raw)) continue;
            var key = (sample.Device.Identity, axis.Code);
            if (!_pedalStamp.TryGetValue(key, out int seen) || seen != frame)
            {
                _pedalStamp[key] = frame;
                touched++;
            }
            if (!_pedalState.TryGetValue(key, out var state)) state = (raw, false);
            if (!state.Armed && raw != state.Baseline) state = (state.Baseline, true);
            _pedalState[key] = state;
            if (state.Armed) continue;
            // Pédale pas encore armée : le jeu d'échantillons est remplacé par une copie dont l'axe est au repos.
            if (sample.Values is Dictionary<InputElementId, float> source)
            {
                if (!_gated.TryGetValue(sample.Device.Identity, out GatedDevice? gated)) _gated[sample.Device.Identity] = gated = new();
                if (gated.Frame != frame)
                {
                    gated.Frame = frame;
                    gated.Values.Clear();
                    foreach (KeyValuePair<InputElementId, float> pair in source) gated.Values[pair.Key] = pair.Value;
                    // La banque d'échantillons tourne sur trois jeux : la description est comparée par valeur, pas par référence.
                    if (gated.Sample is null || !gated.Sample.Device.Equals(sample.Device))
                        gated.Sample = new DeviceSample(sample.Device, gated.Values);
                }
                gated.Values[new InputElementId(InputKind.Axis, axis.Code)] = axis.Calibration.First;
                anyGated = true;
                continue;
            }
            replaced ??= [];
            var values = replaced.TryGetValue(sample.Device.Identity, out var current)
                ? new Dictionary<InputElementId, float>(current.Values) : new Dictionary<InputElementId, float>(sample.Values);
            values[new InputElementId(InputKind.Axis, axis.Code)] = axis.Calibration.First;
            replaced[sample.Device.Identity] = sample with { Values = values };
        }
        if (_pedalState.Count != touched)
        {
            _stalePedals.Clear();
            foreach (var pair in _pedalStamp)
                if (pair.Value != frame) _stalePedals.Add(pair.Key);
            for (int i = 0; i < _stalePedals.Count; i++)
            {
                _pedalState.Remove(_stalePedals[i]);
                _pedalStamp.Remove(_stalePedals[i]);
            }
        }
        if (replaced is not null) return anyGated ? Replace(samples, replaced, frame) : Replace(samples, replaced);
        if (!anyGated) return samples;
        _gatedList.Clear();
        for (int i = 0; i < samples.Count; i++)
        {
            DeviceSample sample = samples[i];
            _gatedList.Add(_gated.TryGetValue(sample.Device.Identity, out GatedDevice? gated) && gated.Frame == frame && gated.Sample is { } copy
                ? copy : sample);
        }
        return _gatedList;
    }

    private sealed class GatedDevice
    {
        public readonly Dictionary<InputElementId, float> Values = [];
        public DeviceSample? Sample;
        public int Frame;
    }

    private readonly Dictionary<DeviceIdentity, GatedDevice> _gated = [];
    private readonly List<DeviceSample> _gatedList = [];

    // À part : une fermeture dans GatePedals allouerait sa classe d'environnement à chaque appel.
    private static DeviceSample[] Replace(IReadOnlyList<DeviceSample> samples, Dictionary<DeviceIdentity, DeviceSample> replaced) =>
        samples.Select(s => replaced.TryGetValue(s.Device.Identity, out var r) ? r : s).ToArray();

    private DeviceSample[] Replace(IReadOnlyList<DeviceSample> samples, Dictionary<DeviceIdentity, DeviceSample> replaced, int frame) =>
        samples.Select(s => replaced.TryGetValue(s.Device.Identity, out var r) ? r
            : _gated.TryGetValue(s.Device.Identity, out GatedDevice? g) && g.Frame == frame && g.Sample is { } copy ? copy : s).ToArray();

    public static IEnumerable<ControlAction> HeldGateActions(ControlProfile profile) => profile.Bindings
        .Where(row => row.Action.Kind is ControlActionKind.Gear or ControlActionKind.Reverse &&
            (row.Primary?.Behavior == DigitalBehavior.Held || row.Secondary?.Behavior == DigitalBehavior.Held))
        .Select(row => row.Action);

    /// <summary>Comme <see cref="HeldGateActions(ControlProfile)"/>, dans <paramref name="into"/> (vidé d'abord) : sans allocation.</summary>
    public static void HeldGateActions(ControlProfile profile, List<ControlAction> into)
    {
        into.Clear();
        List<ActionBindings> rows = profile.Bindings;
        for (int i = 0; i < rows.Count; i++)
        {
            ActionBindings row = rows[i];
            if (row.Action.Kind is ControlActionKind.Gear or ControlActionKind.Reverse &&
                (row.Primary?.Behavior == DigitalBehavior.Held || row.Secondary?.Behavior == DigitalBehavior.Held))
                into.Add(row.Action);
        }
    }

    /// <summary>Comme <see cref="HeldGears(ResolvedControls, ControlAction[], bool)"/>, dans <paramref name="into"/> (vidé d'abord) : sans allocation.</summary>
    public void HeldGears(ResolvedControls resolved, List<ControlAction> gates, List<int> into, bool requireReleased = true)
    {
        into.Clear();
        for (int i = 0; i < gates.Count; i++)
        {
            ControlAction action = gates[i];
            var row = resolved.Get(action);
            if (IsHeldGate(row.Primary, requireReleased) || IsHeldGate(row.Secondary, requireReleased))
                into.Add(action.Kind == ControlActionKind.Reverse ? -1 : action.Gear);
        }
    }

    /// <summary>Comme <see cref="ConnectedGearDevices(ResolvedControls, ControlAction[])"/>, dans <paramref name="into"/> (vidé d'abord) : sans allocation.</summary>
    public static void ConnectedGearDevices(ResolvedControls resolved, List<ControlAction> gates, HashSet<DeviceIdentity> into)
    {
        into.Clear();
        for (int i = 0; i < gates.Count; i++)
        {
            var row = resolved.Get(gates[i]);
            if (row.Primary is { IsAvailable: true, Binding.Behavior: DigitalBehavior.Held, Device: { } primary })
                into.Add(primary.Identity);
            if (row.Secondary is { IsAvailable: true, Binding.Behavior: DigitalBehavior.Held, Device: { } secondary })
                into.Add(secondary.Identity);
        }
    }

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
