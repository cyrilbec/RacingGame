namespace RacingGame.Controls;

public sealed record ResolvedDigital(DigitalBinding Binding, ControlDevice? Device, bool IsDown, bool IsAvailable);

public readonly record struct ResolvedAction(float? Axis, ResolvedDigital? Primary, ResolvedDigital? Secondary)
{
    public bool IsDown => Primary?.IsDown == true || Secondary?.IsDown == true;
}

public sealed class ResolvedControls
{
    private readonly Dictionary<ControlAction, ResolvedAction> _actions;

    internal ResolvedControls(Dictionary<ControlAction, ResolvedAction> actions) => _actions = actions;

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
    public static ResolvedControls Resolve(ControlProfile profile, IReadOnlyList<DeviceSample> samples)
    {
        var matches = new Dictionary<DeviceIdentity, DeviceSample?>();
        var devices = samples.Select(sample => sample.Device).ToArray();
        var actions = new Dictionary<ControlAction, ResolvedAction>(profile.Bindings.Count);
        foreach (ActionBindings binding in profile.Bindings)
            actions[binding.Action] = new(ReadAxis(binding.Axis), ReadDigital(binding.Primary), ReadDigital(binding.Secondary));
        return new ResolvedControls(actions);

        DeviceSample? FindSample(DeviceIdentity reference)
        {
            if (matches.TryGetValue(reference, out DeviceSample? cached)) return cached;
            ControlDevice? device = DeviceMatcher.Resolve(reference, devices).Device;
            DeviceSample? sample = device is null ? null : samples.First(value => ReferenceEquals(device, value.Device));
            matches.Add(reference, sample);
            return sample;
        }

        float? ReadAxis(AxisBinding? binding) => binding is not null &&
            FindSample(binding.Device)?.TryRead(InputKind.Axis, binding.Code, out float raw) == true
            ? binding.Calibration.Normalize(raw) : null;

        ResolvedDigital? ReadDigital(DigitalBinding? binding)
        {
            if (binding is null) return null;
            DeviceSample? sample = FindSample(binding.Device);
            float raw = 0;
            bool available = sample?.TryRead(binding.Kind, binding.Code, out raw) == true;
            return new(binding, sample?.Device, available && raw > 0.5f, available);
        }
    }
}
