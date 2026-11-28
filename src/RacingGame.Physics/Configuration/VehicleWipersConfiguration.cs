namespace RacingGame.Physics.Configuration;

// Wiper section of the vehicle package (visual.wipers).
/// <summary>
/// <c>visual.wipers</c>: a motor driving 1 to 4 blades through a sinusoidal linkage. Physical values (preload, radius,
/// friction, torque) are declared here and nowhere else; <c>audio.wipers</c> only shapes the sound.
/// </summary>
public sealed class VehicleWipersConfiguration
{
    private static readonly RacingGame.Physics.Presentation.WiperSpecs Defaults = new();

    public const int MaxBlades = RacingGame.Physics.Presentation.WiperSpecs.MaxBlades;

    public required VehicleWiperMotorConfiguration Motor { get; init; }
    /// <summary>1 to 4 blades.</summary>
    public required List<VehicleWiperBladeConfiguration> Blades { get; init; }
    /// <summary>Rubber on dry glass.</summary>
    public VehicleWiperFrictionConfiguration Friction { get; init; } = new();
    /// <summary>Fraction of the passive yaw that remains while the motor drives the blades, 0 to 1. Default 0.2.</summary>
    public float DrivenYawFactor { get; init; } = Defaults.DrivenYawFactor;

    /// <summary>The specs of <see cref="RacingGame.Physics.Presentation.WiperSystem"/>; the glass frames and positions are filled in from the model afterwards.</summary>
    public RacingGame.Physics.Presentation.WiperSpecs ToSpecs() => new()
    {
        Motor = new()
        {
            CyclesPerMinuteLow = Motor.CyclesPerMinuteLow, CyclesPerMinuteHigh = Motor.CyclesPerMinuteHigh,
            IntermittentPauseSeconds = Motor.IntermittentPauseSeconds, NoLoadRotorRpmHigh = Motor.NoLoadRotorRpmHigh,
            StallTorqueRatio = Motor.StallTorqueRatio, StallCurrentAmps = Motor.StallCurrentAmps,
            NoLoadCurrentAmps = Motor.NoLoadCurrentAmps, BrakeSeconds = Motor.BrakeSeconds, SpinUpSeconds = Motor.SpinUpSeconds
        },
        Friction = new()
        {
            StaticCoefficient = Friction.StaticCoefficient, DynamicCoefficient = Friction.DynamicCoefficient,
            StickSlipSpeedMps = Friction.StickSlipSpeedMps,
            WetStaticFriction = Friction.WetStaticCoefficient, WetDynamicFriction = Friction.WetDynamicCoefficient
        },
        Blades = [.. Blades.Select(blade => new RacingGame.Physics.Presentation.WiperBladeSpecs
        {
            SweepAngleRad = blade.SweepAngleDeg * MathF.PI / 180f, PhaseRad = blade.PhaseDeg * MathF.PI / 180f,
            RadiusMeters = blade.RadiusMeters, PreloadNewtons = blade.PreloadNewtons
        })],
        DrivenYawFactor = DrivenYawFactor
    };

    internal void Validate()
    {
        if (Blades is null || Blades.Count is < 1 or > MaxBlades)
            throw new InvalidDataException($"visual.wipers.blades must hold 1 to {MaxBlades} blades.");
        Motor.Validate();
        Friction.Validate();
        Bound("visual.wipers.drivenYawFactor", DrivenYawFactor, 0f, 1f);
        foreach (VehicleWiperBladeConfiguration blade in Blades) blade.Validate();
    }

    internal static void Bound(string name, float value, float min, float max)
    {
        if (!float.IsFinite(value) || value < min || value > max)
            throw new InvalidDataException($"{name} must be between {min:0.##} and {max:0.##}.");
    }
}

/// <summary><c>visual.wipers.motor</c>: DC motor with gearbox. Rates are nominal ones (dry glass, vehicle at rest).</summary>
public sealed class VehicleWiperMotorConfiguration
{
    private static readonly RacingGame.Physics.Presentation.WiperMotorSpecs Defaults = new();

    /// <summary>Cycles per minute at the low speed (5 to 120). Required.</summary>
    public required float CyclesPerMinuteLow { get; init; }
    /// <summary>Cycles per minute at the high speed (5 to 150, at least the low one). Required.</summary>
    public required float CyclesPerMinuteHigh { get; init; }
    /// <summary>Pause between two intermittent cycles (s, 0 to 30). Default 4.</summary>
    public float IntermittentPauseSeconds { get; init; } = Defaults.IntermittentPauseSeconds;
    /// <summary>Rotor speed without load at the high speed (rpm, 500 to 12000); sets the gear ratio. Default 3000.</summary>
    public float NoLoadRotorRpmHigh { get; init; } = Defaults.NoLoadRotorRpmHigh;
    /// <summary>Stall torque over the largest nominal load torque (1.2 to 10). Default 2.5.</summary>
    public float StallTorqueRatio { get; init; } = Defaults.StallTorqueRatio;
    /// <summary>Current at the stall torque (A, 1 to 100). Default 18.</summary>
    public float StallCurrentAmps { get; init; } = Defaults.StallCurrentAmps;
    /// <summary>Current without load (A, 0 to 10, below the stall current). Default 1.</summary>
    public float NoLoadCurrentAmps { get; init; } = Defaults.NoLoadCurrentAmps;
    /// <summary>Braking time on the parking contact (s, 0.01 to 0.3). Default 0.05.</summary>
    public float BrakeSeconds { get; init; } = Defaults.BrakeSeconds;
    /// <summary>Spin-up time to the no-load speed (s, 0.01 to 0.5). Default 0.08.</summary>
    public float SpinUpSeconds { get; init; } = Defaults.SpinUpSeconds;
    /// <summary>Marker of the model that places the motor for the sound (a node of the model root); absent = the pivot of the first blade.</summary>
    public string? Marker { get; init; }

    internal void Validate()
    {
        const string p = "visual.wipers.motor.";
        VehicleWipersConfiguration.Bound(p + "cyclesPerMinuteLow", CyclesPerMinuteLow, 5f, 120f);
        VehicleWipersConfiguration.Bound(p + "cyclesPerMinuteHigh", CyclesPerMinuteHigh, 5f, 150f);
        if (CyclesPerMinuteHigh < CyclesPerMinuteLow)
            throw new InvalidDataException(p + "cyclesPerMinuteHigh must not be below cyclesPerMinuteLow.");
        VehicleWipersConfiguration.Bound(p + "intermittentPauseSeconds", IntermittentPauseSeconds, 0f, 30f);
        VehicleWipersConfiguration.Bound(p + "noLoadRotorRpmHigh", NoLoadRotorRpmHigh, 500f, 12000f);
        VehicleWipersConfiguration.Bound(p + "stallTorqueRatio", StallTorqueRatio, 1.2f, 10f);
        VehicleWipersConfiguration.Bound(p + "stallCurrentAmps", StallCurrentAmps, 1f, 100f);
        VehicleWipersConfiguration.Bound(p + "noLoadCurrentAmps", NoLoadCurrentAmps, 0f, 10f);
        if (NoLoadCurrentAmps >= StallCurrentAmps)
            throw new InvalidDataException(p + "noLoadCurrentAmps must be below stallCurrentAmps.");
        VehicleWipersConfiguration.Bound(p + "brakeSeconds", BrakeSeconds, .01f, .3f);
        VehicleWipersConfiguration.Bound(p + "spinUpSeconds", SpinUpSeconds, .01f, .5f);
        if (Marker is not null && string.IsNullOrWhiteSpace(Marker))
            throw new InvalidDataException(p + "marker must not be empty.");
    }
}

/// <summary><c>visual.wipers.friction</c>: rubber on dry glass.</summary>
public sealed class VehicleWiperFrictionConfiguration
{
    private static readonly RacingGame.Physics.Presentation.WiperFrictionSpecs Defaults = new();

    /// <summary>Static coefficient (0.1 to 3, above the dynamic one). Default 1.0.</summary>
    public float StaticCoefficient { get; init; } = Defaults.StaticCoefficient;
    /// <summary>Dynamic coefficient (0.1 to 3). Default 0.7.</summary>
    public float DynamicCoefficient { get; init; } = Defaults.DynamicCoefficient;
    /// <summary>Sliding speed under which the blade sticks and slips (m/s, 0.01 to 1). Default 0.12.</summary>
    public float StickSlipSpeedMps { get; init; } = Defaults.StickSlipSpeedMps;
    /// <summary>Static coefficient on wet glass (0.05 to 3, above the wet dynamic one). Optional, default 0.25.</summary>
    public float WetStaticCoefficient { get; init; } = Defaults.WetStaticFriction;
    /// <summary>Dynamic coefficient on wet glass (0.05 to 3). Optional, default 0.15.</summary>
    public float WetDynamicCoefficient { get; init; } = Defaults.WetDynamicFriction;

    internal void Validate()
    {
        VehicleWipersConfiguration.Bound("visual.wipers.friction.wetDynamicCoefficient", WetDynamicCoefficient, .05f, 3f);
        VehicleWipersConfiguration.Bound("visual.wipers.friction.wetStaticCoefficient", WetStaticCoefficient, .05f, 3f);
        if (WetStaticCoefficient < WetDynamicCoefficient)
            throw new InvalidDataException("visual.wipers.friction.wetStaticCoefficient must not be below wetDynamicCoefficient.");
        VehicleWipersConfiguration.Bound("visual.wipers.friction.dynamicCoefficient", DynamicCoefficient, .1f, 3f);
        VehicleWipersConfiguration.Bound("visual.wipers.friction.staticCoefficient", StaticCoefficient, .1f, 3f);
        if (StaticCoefficient < DynamicCoefficient)
            throw new InvalidDataException("visual.wipers.friction.staticCoefficient must not be below dynamicCoefficient.");
        VehicleWipersConfiguration.Bound("visual.wipers.friction.stickSlipSpeedMps", StickSlipSpeedMps, .01f, 1f);
    }
}

/// <summary><c>visual.wipers.blades[]</c>: one blade.</summary>
public sealed class VehicleWiperBladeConfiguration
{
    /// <summary>Node of the blade (arm and blade), path from the model root; shares its parent with the pivot marker. Required.</summary>
    public required string Node { get; init; }
    /// <summary>Name of the marker of the model that gives the glass frame and the pivot (+Y normal to the glass, +Z along the parked arm). Default <c>WiperPivot</c>.</summary>
    public string PivotMarker { get; init; } = "WiperPivot";
    /// <summary>Signed sweep (degrees, 10 to 170 in magnitude): positive turns toward +X of the glass frame. Required.</summary>
    public required float SweepAngleDeg { get; init; }
    /// <summary>Angle of the parked blade relative to the modelled pose (degrees, -170 to 170; same sign as the sweep). The blade then spans
    /// <c>RestAngleDeg</c> to <c>RestAngleDeg + SweepAngleDeg</c>: a single blade sweeping -80° to +80° has rest 80 and sweep -160. Default 0.</summary>
    public float RestAngleDeg { get; init; }
    /// <summary>Phase on the crank (degrees, -180 to 180): 0 tandem, 180 opposition. Default 0.</summary>
    public float PhaseDeg { get; init; }
    /// <summary>Effective radius of the contact (m, 0.1 to 1.5). Required.</summary>
    public required float RadiusMeters { get; init; }
    /// <summary>Spring preload on the glass (N, 1 to 40). Required.</summary>
    public required float PreloadNewtons { get; init; }

    internal void Validate()
    {
        if (!VehicleVisualConfiguration.IsRelativePath(Node))
            throw new InvalidDataException("visual.wipers.blades[].node must be a node path relative to the model root.");
        if (string.IsNullOrWhiteSpace(PivotMarker) || PivotMarker.Contains('/'))
            throw new InvalidDataException("visual.wipers.blades[].pivotMarker must be a marker name.");
        if (!float.IsFinite(SweepAngleDeg) || MathF.Abs(SweepAngleDeg) is < 10f or > 170f)
            throw new InvalidDataException("visual.wipers.blades[].sweepAngleDeg must be 10 to 170 degrees in magnitude.");
        VehicleWipersConfiguration.Bound("visual.wipers.blades[].restAngleDeg", RestAngleDeg, -170f, 170f);
        if (MathF.Abs(RestAngleDeg + SweepAngleDeg) > 170f)
            throw new InvalidDataException("visual.wipers.blades[]: restAngleDeg + sweepAngleDeg must stay within 170 degrees in magnitude.");
        VehicleWipersConfiguration.Bound("visual.wipers.blades[].phaseDeg", PhaseDeg, -180f, 180f);
        VehicleWipersConfiguration.Bound("visual.wipers.blades[].radiusMeters", RadiusMeters, .1f, 1.5f);
        VehicleWipersConfiguration.Bound("visual.wipers.blades[].preloadNewtons", PreloadNewtons, 1f, 40f);
    }
}
