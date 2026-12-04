using RacingGame.ForceFeedback;

namespace RacingGame.Controls;

public enum DigitalBehavior { Momentary, Held }
public enum FfbMode { Disabled, Simulated, DirectInput }

public sealed record AxisBinding(DeviceIdentity Device, int Code, AxisCalibration Calibration);
public sealed record DigitalBinding(DeviceIdentity Device, int Code, DigitalBehavior Behavior = DigitalBehavior.Momentary)
{
    public InputKind Kind => DeviceIdentity.Same(Device.Backend, DeviceIdentity.KeyboardBackend)
        ? InputKind.Key : InputKind.Button;
}

public sealed record ActionBindings(
    ControlAction Action, AxisBinding? Axis = null, DigitalBinding? Primary = null, DigitalBinding? Secondary = null)
{
    public bool IsEmpty => Axis is null && Primary is null && Secondary is null;
}

public sealed record ProfileFfb(
    FfbMode Mode, ForceFeedbackSettings Settings, bool LowForceTest, int Gain,
    DeviceIdentity? Device = null, int? ActuatorCode = null)
{
    public const float LowForceLimit = 0.05f;

    /// <summary>Identifier of the feedback processing in the catalog; an unknown one is kept and resolved to the default at run time.</summary>
    public string Processor
    {
        get => _processor;
        init => _processor = string.IsNullOrWhiteSpace(value) ? ForceFeedbackProcessorCatalog.DefaultId : value; // the JSON generator passes null for an absent key
    }

    private readonly string _processor = ForceFeedbackProcessorCatalog.DefaultId;

    public ForceFeedbackSettings EffectiveSettings => LowForceTest && Mode == FfbMode.DirectInput
        ? Settings with { OutputLimit = Math.Min(Settings.OutputLimit, LowForceLimit) }
        : Settings;
}

/// <summary>Offset of the interior camera from the driver's eye marker, in the vehicle frame.</summary>
public readonly record struct SeatAdjustment(float ForwardMeters, float UpMeters, float PitchDegrees)
{
    public const float ForwardStepMeters = 0.01f, UpStepMeters = 0.005f, PitchStepDegrees = 0.5f;
    public const float MaxForwardMeters = 0.20f, MaxUpMeters = 0.10f, MaxPitchDegrees = 10f;

    public bool IsZero => this == default;

    /// <summary>Bounds each axis and replaces non-finite values with zero.</summary>
    public SeatAdjustment Clamped() => new(
        Clamp(ForwardMeters, MaxForwardMeters), Clamp(UpMeters, MaxUpMeters), Clamp(PitchDegrees, MaxPitchDegrees));

    private static float Clamp(float value, float limit) => float.IsFinite(value) ? Math.Clamp(value, -limit, limit) : 0f;
}

public sealed class ControlProfile
{

    public const int CurrentVersion = 1;
    public int Version { get; set; } = CurrentVersion;
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public TransmissionMode Transmission { get; set; }
    public ClutchMode Clutch { get; set; }
    public bool LegacyKeyboardReverse { get; set; }
    public bool InputHudEnabled { get; set; }
    /// <summary>Suspension hub drawing shown in game; hidden by default. Remembered when the driver toggles it.</summary>
    public bool SuspensionHubEnabled { get; set; }
    /// <summary>Total steering base rotation, lock to lock, in degrees. Configure the same value in its vendor driver.</summary>
    public float WheelRotationRangeDegrees { get; set; } = 900f;
    public ProfileFfb Ffb { get; set; } = new(FfbMode.Disabled, new(), true, 0);
    public List<ActionBindings> Bindings { get; set; } = [];

    public ActionBindings GetBindings(ControlAction action) =>
        Bindings.Find(binding => binding.Action == action) ?? new ActionBindings(action);

    public void SetBindings(ActionBindings bindings)
    {
        int index = Bindings.FindIndex(binding => binding.Action == bindings.Action);
        if (index >= 0 && bindings.IsEmpty) Bindings.RemoveAt(index);
        else if (index >= 0) Bindings[index] = bindings;
        else if (!bindings.IsEmpty) Bindings.Add(bindings);
    }

    public ControlProfile Clone() => new()
    {
        Version = Version,
        Id = Id,
        Name = Name,
        Transmission = Transmission,
        Clutch = Clutch,
        LegacyKeyboardReverse = LegacyKeyboardReverse,
        InputHudEnabled = InputHudEnabled,
        SuspensionHubEnabled = SuspensionHubEnabled,
        WheelRotationRangeDegrees = WheelRotationRangeDegrees,
        Ffb = Ffb,
        Bindings = [.. Bindings]
    };

    public ControlProfile Duplicate(string name)
    {
        ControlProfile duplicate = Clone();
        duplicate.Id = Guid.NewGuid();
        duplicate.Name = name;
        return duplicate;
    }

    /// <summary>Transfers stored refs. The caller can recalibrate axes against the new device.</summary>
    public int ReassociateDevice(DeviceIdentity from, DeviceIdentity to)
    {
        int count = 0;
        for (int index = 0; index < Bindings.Count; index++)
        {
            ActionBindings row = Bindings[index];
            AxisBinding? axis = row.Axis;
            if (axis is not null && from.ReferencesSameDevice(axis.Device))
            {
                axis = axis with { Device = to };
                count++;
            }
            Bindings[index] = row with { Axis = axis, Primary = Transfer(row.Primary), Secondary = Transfer(row.Secondary) };
        }
        if (Ffb.Device is { } target && from.ReferencesSameDevice(target))
        {
            Ffb = Ffb with { Device = to };
            count++;
        }
        return count;

        DigitalBinding? Transfer(DigitalBinding? binding)
        {
            if (binding is null || !from.ReferencesSameDevice(binding.Device)) return binding;
            count++;
            return binding with { Device = to };
        }
    }
}

public readonly record struct KeyboardBindings(
    int SteerLeft, int SteerRight, int Throttle, int Brake, int Handbrake,
    int Reset, int Camera, int Telemetry, int FfbSettings, int StartEngine = 0, int ActiveAero = 0,
    int FovIncrease = 0, int FovDecrease = 0, int FreeCamera = 0, int SuspensionHub = 0);

public static class ControlDefaults
{
    public static DeviceIdentity KeyboardDevice { get; } = new(DeviceIdentity.KeyboardBackend, "physical", "", "Clavier");

    public static ControlProfile Hardware(string name) => new() { Name = name };

    public static ControlProfile Keyboard(string name, KeyboardBindings keys)
    {
        ControlProfile profile = Hardware(name);
        profile.LegacyKeyboardReverse = true;
        profile.Bindings =
        [
            Key(ControlActionKind.SteerLeft, keys.SteerLeft),
            Key(ControlActionKind.SteerRight, keys.SteerRight),
            Key(ControlActionKind.Throttle, keys.Throttle),
            Key(ControlActionKind.Brake, keys.Brake),
            Key(ControlActionKind.Handbrake, keys.Handbrake),
            Key(ControlActionKind.Reset, keys.Reset),
            Key(ControlActionKind.Camera, keys.Camera),
            Key(ControlActionKind.Telemetry, keys.Telemetry),
            Key(ControlActionKind.FfbSettings, keys.FfbSettings)
        ];
        if (keys.StartEngine != 0) profile.Bindings.Add(Key(ControlActionKind.StartEngine, keys.StartEngine));
        if (keys.ActiveAero != 0) profile.Bindings.Add(Key(ControlActionKind.ActiveAero, keys.ActiveAero));
        if (keys.FovIncrease != 0) profile.Bindings.Add(Key(ControlActionKind.FovIncrease, keys.FovIncrease));
        if (keys.FovDecrease != 0) profile.Bindings.Add(Key(ControlActionKind.FovDecrease, keys.FovDecrease));
        if (keys.FreeCamera != 0) profile.Bindings.Add(Key(ControlActionKind.FreeCamera, keys.FreeCamera));
        if (keys.SuspensionHub != 0) profile.Bindings.Add(Key(ControlActionKind.SuspensionHub, keys.SuspensionHub));
        return profile;

        static ActionBindings Key(ControlAction action, int key) =>
            new(action, Primary: new DigitalBinding(KeyboardDevice, key));
    }
}

public sealed class ProfileLibrary
{
    public const int CurrentVersion = 1;
    public int Version { get; set; } = CurrentVersion;
    public Guid ActiveProfileId { get; set; }
    public List<ControlProfile> Profiles { get; set; } = [];
    /// <summary>Profil actif, sans allocation (lu à chaque image par l'hôte).</summary>
    public ControlProfile ActiveProfile
    {
        get
        {
            List<ControlProfile> profiles = Profiles;
            for (int i = 0; i < profiles.Count; i++)
                if (profiles[i].Id == ActiveProfileId) return profiles[i];
            throw new InvalidOperationException("Sequence contains no matching element");
        }
    }

    public ProfileLibrary Clone() => new()
    {
        Version = Version,
        ActiveProfileId = ActiveProfileId,
        Profiles = Profiles.ConvertAll(profile => profile.Clone())
    };
}
