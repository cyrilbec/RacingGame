namespace RacingGame.Controls;

/// <summary>Axis of one action, resolved to the instance of its device and calibrated like the image path.</summary>
public sealed record FastAxisBinding(string InstanceId, int AxisCode, AxisCalibration Calibration);

/// <summary>Compiled fast-axis bindings for the four driving axes; a null entry means no axis is read on the fast path.</summary>
public sealed record FastAxisMap(long Generation, FastAxisBinding? Steering, FastAxisBinding? Throttle,
    FastAxisBinding? Brake, FastAxisBinding? Clutch)
{
    public static FastAxisMap Compile(ControlProfile profile, IReadOnlyList<ControlDevice> devices, long generation)
    {
        return new(generation, Find(ControlActionKind.Steering), Find(ControlActionKind.Throttle),
            Find(ControlActionKind.Brake), Find(ControlActionKind.Clutch));

        FastAxisBinding? Find(ControlActionKind kind)
        {
            // Same selection as BindingResolver.Resolve: the last row of the action wins.
            AxisBinding? axis = profile.Bindings.FindLast(binding => binding.Action == new ControlAction(kind))?.Axis;
            if (axis is null) return null;
            ControlDevice? device = DeviceMatcher.Resolve(axis.Device, devices).Device;
            return device is null ? null : new FastAxisBinding(device.Identity.InstanceId, axis.Code, axis.Calibration);
        }
    }
}
