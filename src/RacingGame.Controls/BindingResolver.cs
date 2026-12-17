namespace RacingGame.Controls;

public sealed record ResolvedDigital(DigitalBinding Binding, ControlDevice? Device, bool IsDown, bool IsAvailable);

public readonly record struct ResolvedAction(float? Axis, ResolvedDigital? Primary, ResolvedDigital? Secondary)
{
    public bool IsDown => Primary?.IsDown == true || Secondary?.IsDown == true;
}

public sealed class ResolvedControls
{
    private readonly Dictionary<ControlAction, ResolvedAction> _actions = [];

    // Collections de travail de BindingResolver.Resolve(profile, samples, reuse) : conservées d'une image à l'autre, sans allocation en régime établi.
    private readonly Dictionary<ControlAction, ActionSlots> _slots = [];
    private readonly List<ControlAction> _stale = [];
    private readonly List<DeviceIdentity> _matchKeys = [];
    private readonly List<DeviceSample?> _matchSamples = [];
    private int _stamp;

    /// <summary>Résolution vide, à remplir par <c>BindingResolver.Resolve(profile, samples, reuse)</c>.</summary>
    public ResolvedControls() { }

    /// <summary>
    /// Instances de <see cref="ResolvedDigital"/> d'une liaison, recréées seulement si la liaison ou l'appareil change.
    /// Le banc d'échantillons alterne trois jeux d'appareils : les variantes sont gardées par appareil (au plus <see cref="MaxDevices"/>).
    /// </summary>
    private sealed class DigitalCache
    {
        private const int MaxDevices = 8;
        private DigitalBinding? _binding;
        private readonly List<DeviceVariants> _devices = [];

        private sealed class DeviceVariants(ControlDevice? device)
        {
            public readonly ControlDevice? Device = device;
            public readonly ResolvedDigital?[] Variants = new ResolvedDigital?[4];
        }

        public ResolvedDigital Get(DigitalBinding binding, ControlDevice? device, bool isDown, bool isAvailable)
        {
            if (!ReferenceEquals(_binding, binding) || _devices.Count >= MaxDevices)
            {
                _binding = binding;
                _devices.Clear();
            }
            DeviceVariants? entry = null;
            for (int i = 0; i < _devices.Count; i++)
                if (ReferenceEquals(_devices[i].Device, device)) { entry = _devices[i]; break; }
            if (entry is null) _devices.Add(entry = new DeviceVariants(device));
            int index = (isDown ? 2 : 0) | (isAvailable ? 1 : 0);
            return entry.Variants[index] ??= new ResolvedDigital(binding, device, isDown, isAvailable);
        }
    }

    private sealed class ActionSlots
    {
        public int Stamp;
        public readonly DigitalCache Primary = new();
        public readonly DigitalCache Secondary = new();
    }

    internal void Fill(ControlProfile profile, IReadOnlyList<DeviceSample> samples)
    {
        int stamp = ++_stamp;
        int touched = 0;
        _matchKeys.Clear();
        _matchSamples.Clear();
        List<ActionBindings> rows = profile.Bindings;
        for (int i = 0; i < rows.Count; i++)
        {
            ActionBindings row = rows[i];
            if (!_slots.TryGetValue(row.Action, out ActionSlots? slots)) _slots.Add(row.Action, slots = new ActionSlots());
            if (slots.Stamp != stamp) { slots.Stamp = stamp; touched++; }
            // La dernière ligne d'une action l'emporte (comme FastAxisMap.Compile).
            _actions[row.Action] = new(ReadAxis(row.Axis, samples), ReadDigital(row.Primary, slots.Primary, samples), ReadDigital(row.Secondary, slots.Secondary, samples));
        }

        if (_slots.Count == touched) return;
        _stale.Clear();
        foreach (KeyValuePair<ControlAction, ActionSlots> pair in _slots)
            if (pair.Value.Stamp != stamp) _stale.Add(pair.Key);
        for (int i = 0; i < _stale.Count; i++)
        {
            _slots.Remove(_stale[i]);
            _actions.Remove(_stale[i]);
        }
    }

    private DeviceSample? FindSample(DeviceIdentity reference, IReadOnlyList<DeviceSample> samples)
    {
        for (int i = 0; i < _matchKeys.Count; i++)
            if (ReferenceEquals(_matchKeys[i], reference) || _matchKeys[i].Equals(reference)) return _matchSamples[i];
        DeviceSample? sample = DeviceMatcher.ResolveExact(reference, samples);
        _matchKeys.Add(reference);
        _matchSamples.Add(sample);
        return sample;
    }

    private float? ReadAxis(AxisBinding? binding, IReadOnlyList<DeviceSample> samples) =>
        binding is not null && FindSample(binding.Device, samples) is { } sample && sample.TryRead(InputKind.Axis, binding.Code, out float raw)
            ? binding.Calibration.Normalize(raw) : null;

    private ResolvedDigital? ReadDigital(DigitalBinding? binding, DigitalCache cache, IReadOnlyList<DeviceSample> samples)
    {
        if (binding is null) return null;
        DeviceSample? sample = FindSample(binding.Device, samples);
        float raw = 0;
        bool available = sample?.TryRead(binding.Kind, binding.Code, out raw) == true;
        return cache.Get(binding, sample?.Device, available && raw > 0.5f, available);
    }

    public ResolvedAction Get(ControlAction action) => _actions.GetValueOrDefault(action);
    public float? Axis(ControlAction action) => Get(action).Axis;
    public bool IsDown(ControlAction action) => Get(action).IsDown;

    public float Steering()
    {
        bool left = IsDown(ControlActionKind.SteerLeft);
        bool right = IsDown(ControlActionKind.SteerRight);
        if (left || right) return (left ? 1f : 0f) - (right ? 1f : 0f);
        return Axis(ControlActionKind.Steering) ?? 0f;
    }

    public float Pedal(ControlAction action) => IsDown(action) ? 1f : Axis(action) ?? 0f;
}

public static class BindingResolver
{
    public static ResolvedControls Resolve(ControlProfile profile, IReadOnlyList<DeviceSample> samples) =>
        Resolve(profile, samples, new ResolvedControls());

    /// <summary>
    /// Remplit puis renvoie <paramref name="reuse"/> : aucune allocation en régime établi, aucune valeur de l'appel précédent ne survit,
    /// les actions du profil précédent absentes de <paramref name="profile"/> sont retirées.
    /// </summary>
    public static ResolvedControls Resolve(ControlProfile profile, IReadOnlyList<DeviceSample> samples, ResolvedControls reuse)
    {
        reuse.Fill(profile, samples);
        return reuse;
    }
}
