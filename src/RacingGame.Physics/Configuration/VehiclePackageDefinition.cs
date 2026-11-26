using RacingGame.Physics.Presentation;
namespace RacingGame.Physics.Configuration;

/// <summary>Portable metadata for a vehicle's physics and visual resources.</summary>
public sealed class VehiclePackageDefinition
{
    /// <summary>Path of <c>vehicle.schema.json</c>, for editors only; ignored.</summary>
    [System.Text.Json.Serialization.JsonPropertyName("$schema")]
    public string? Schema { get; init; }
    public int SchemaVersion { get; init; }
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required VehicleConfiguration Physics { get; init; }
    public required VehicleVisualConfiguration Visual { get; init; }
    public VehicleAudioConfiguration? Audio { get; init; }
    /// <summary>Optional data-driven dashboard LEDs; a vehicle without it keeps its model untouched.</summary>
    public RacingGame.Physics.Dashboard.DashboardLightsConfiguration? DashboardLights { get; init; }
    /// <summary>Optional dashboard screen drawn on a model mesh; a vehicle without it keeps its model's texture.</summary>
    public RacingGame.Physics.Dashboard.DashboardDisplayConfiguration? DashboardDisplay { get; init; }
    /// <summary>Optional second screen (the stand-alone stage timer unit), drawn like <see cref="DashboardDisplay"/> with the <c>lapTimer</c> layout.</summary>
    public RacingGame.Physics.Dashboard.DashboardDisplayConfiguration? LapTimerDisplay { get; init; }
}

/// <summary>Optional FMOD profile override. Null values inherit the generic audio profile.</summary>
public sealed class VehicleAudioConfiguration
{
    /// <summary>FMOD Studio bank, relative to the vehicle package folder (no '..'). Absent = no engine sound (vibrations only).</summary>
    public string? Bank { get; init; }
    /// <summary>Master and strings banks (strings first) loaded before <c>bank</c>, relative to the package folder (no '..'). Without a Master bank Studio events cannot reach the mixer and stay silent.</summary>
    public List<string>? StudioMasterBanks { get; init; }
    /// <summary>Studio event per role (engineExt, engineInt, limiter, gearExt, gearInt, backfireExt, backfireInt, transmission, skidExt, skidInt, wind): "{guid}" or "event:/path".</summary>
    public Dictionary<string, string>? StudioEvents { get; init; }
    /// <summary>Studio parameter names and bounds of the bank; absent fields keep the Porsche 992 GT3 R bank values.</summary>
    public VehicleStudioParametersConfiguration? StudioParameters { get; init; }
    /// <summary>Linear boost [1, 8] of the interior wheel-vibration layer while the Studio bank is active (default 1 = none).</summary>
    public float? StudioCabinVibrationGain { get; init; }
    /// <summary>
    /// Wheel vibration of the vibrators, kept as raw JSON: the audio module parses and validates it (<c>CabinVibrationSpec.Parse</c>:
    /// gainPerNewton, highPassHz, resonances, stereoWidth, latencyMs, fadeSeconds, lowPassHz, exteriorGain, limiterCeiling).
    /// Absent or <c>enabled: false</c> = no vibration layer.
    /// </summary>
    public System.Text.Json.JsonElement? CabinVibration { get; init; }
    /// <summary>
    /// Sound of the wipers (motor and friction of each blade), kept as raw JSON: the audio module parses and validates it
    /// (<c>WiperAudioSpec.Parse</c>: friction, motor, exteriorGain, limiterCeiling, latencyMs, fadeSeconds). The physical values live
    /// in <c>visual.wipers</c>. Absent or <c>enabled: false</c> = silent wipers.
    /// </summary>
    public System.Text.Json.JsonElement? Wipers { get; init; }
    public string? EngineEvent { get; init; }
    public string? TurboEvent { get; init; }
    public string? TireEvent { get; init; }
    public string? ShiftEvent { get; init; }
    public string? BackfireEvent { get; init; }
    public float? SlipStart01 { get; init; }
    public float? GripStart01 { get; init; }
    public float? MinTireSpeedMps { get; init; }
    public float? MinTireLoadNewtons { get; init; }
    public float? SmoothingSeconds { get; init; }
    public float? MinDistanceMeters { get; init; }
    public float? MaxDistanceMeters { get; init; }

    internal void Validate()
    {
        if (Bank is { } bank && (string.IsNullOrWhiteSpace(bank) || bank.Contains(':') || bank.Contains('\\') ||
            bank.Split('/').Any(segment => string.IsNullOrWhiteSpace(segment) || segment is "." or "..")))
            throw new InvalidDataException("audio.bank must be a relative resource path without '..'.");
        if (StudioCabinVibrationGain is { } cabinBoost && (!float.IsFinite(cabinBoost) || cabinBoost is < 1f or > 8f))
            throw new InvalidDataException("audio.studioCabinVibrationGain must be within [1, 8].");
        if (StudioMasterBanks is { } masters && masters.Any(m => string.IsNullOrWhiteSpace(m) || m.Contains(':') || m.Contains('\\') ||
                m.Split('/').Any(segment => string.IsNullOrWhiteSpace(segment) || segment is "." or "..")))
            throw new InvalidDataException("audio.studioMasterBanks must be relative resource paths without '..'.");
        if (StudioEvents is { } studio)
        {
            string[] roles = ["engineExt", "engineInt", "limiter", "gearExt", "gearInt", "backfireExt", "backfireInt", "transmission", "skidExt", "skidInt", "wind"];
            foreach ((string role, string id) in studio)
                if (!roles.Contains(role) || string.IsNullOrWhiteSpace(id))
                    throw new InvalidDataException($"audio.studioEvents has an unknown role or empty id: '{role}'.");
        }
        StudioParameters?.Validate();
        foreach (string? id in new[] { EngineEvent, TurboEvent, TireEvent, ShiftEvent, BackfireEvent })
            if (id is not null && (!id.StartsWith("event:/", StringComparison.Ordinal) || id.Contains("..", StringComparison.Ordinal)))
                throw new InvalidDataException("Audio event identifiers must be FMOD event:/ paths without '..'.");
        float effectiveMinDistance = MinDistanceMeters ?? 2f;
        float effectiveMaxDistance = MaxDistanceMeters ?? 80f;
        if (!ValidRange(SlipStart01, 0f, .8f) || !ValidRange(GripStart01, .1f, 1f) ||
            !ValidRange(MinTireSpeedMps, 0f, 20f) || !ValidRange(MinTireLoadNewtons, 0f, 2000f) ||
            !ValidRange(SmoothingSeconds, .005f, 1f) ||
            MinDistanceMeters is { } min && (!float.IsFinite(min) || min <= 0f) ||
            MaxDistanceMeters is { } max && (!float.IsFinite(max) || max <= 0f) ||
            effectiveMaxDistance <= effectiveMinDistance)
            throw new InvalidDataException("Audio profile values are outside their valid ranges.");
    }

    private static bool ValidRange(float? value, float min, float max) => value is null || float.IsFinite(value.Value) && value.Value >= min && value.Value <= max;
}

/// <summary>FMOD Studio parameter names and bounds (<c>audio.studioParameters</c>); null fields keep the Porsche 992 GT3 R defaults.</summary>
public sealed class VehicleStudioParametersConfiguration
{
    /// <summary>Engine rpm parameter (engine events), default "rpms".</summary>
    public string? Rpm { get; init; }
    /// <summary>Engine load parameter (engine, transmission and backfire events), default "throttle".</summary>
    public string? Throttle { get; init; }
    /// <summary>One-shot state parameter (gear events), default "state".</summary>
    public string? State { get; init; }
    /// <summary>Wind event speed parameter, default "speed".</summary>
    public string? WindSpeed { get; init; }
    /// <summary>Transmission event speed parameter, default "drivetrain_speed".</summary>
    public string? DrivetrainSpeed { get; init; }
    /// <summary>Wind event air-pressure parameter (set to 1, sea level), default "air_pressure".</summary>
    public string? AirPressure { get; init; }
    /// <summary>Limiter event parameter, default "decay".</summary>
    public string? Decay { get; init; }
    /// <summary>Upper bound of the exterior engine rpm parameter in rpm, default 20000.</summary>
    public float? EngineExtMaxRpm { get; init; }
    /// <summary>Upper bound of the interior engine rpm parameter in rpm, default 15000.</summary>
    public float? EngineIntMaxRpm { get; init; }
    /// <summary>Upper bound of the transmission speed parameter in km/h, default 350.</summary>
    public float? TransmissionMaxKmh { get; init; }
    /// <summary>Upper bound of the wind speed parameter in km/h, default 500.</summary>
    public float? WindMaxKmh { get; init; }

    internal void Validate()
    {
        foreach (string? name in new[] { Rpm, Throttle, State, WindSpeed, DrivetrainSpeed, AirPressure, Decay })
            if (name is not null && string.IsNullOrWhiteSpace(name))
                throw new InvalidDataException("audio.studioParameters names must not be empty.");
        foreach (float? max in new[] { EngineExtMaxRpm, EngineIntMaxRpm, TransmissionMaxKmh, WindMaxKmh })
            if (max is { } v && (!float.IsFinite(v) || v <= 0f))
                throw new InvalidDataException("audio.studioParameters bounds must be positive and finite.");
    }
}

public sealed class VehicleVisualConfiguration
{
    public required string Scene { get; init; }
    public float ImportedWheelRadiusMeters { get; init; }
    /// <summary>Optional plush hung from the interior mirror; absent = no plush.</summary>
    public VehicleKeychainConfiguration? Keychain { get; init; }

    /// <summary>Visual deformation of the tires (squash, bulge, contact shift); absent = tires are never deformed.</summary>
    public VehicleTireDeformationConfiguration? TireDeformation { get; init; }

    /// <summary>Which node of the model plays which role (harness, net, mirrors); absent = those functions are off.</summary>
    public VehicleVisualNodes? Nodes { get; init; }

    /// <summary>Windscreen wipers: motor, linkage and 1 to 4 blades; absent = the blades stay fixed and silent. Replaces the former <c>visual.nodes.wiper</c>.</summary>
    public VehicleWipersConfiguration? Wipers { get; init; }

    /// <summary>Dark ambient light and reflections inside the cabin (a reflection probe); absent or <c>enabled: false</c> = no probe, the cabin is lit like the outside.</summary>
    public VehicleCabinLightingConfiguration? CabinLighting { get; init; }

    /// <summary>Kind of interior mirror <c>visual.nodes.centerMirror</c> is: <c>"mirror"</c> (default) is a real planar reflection computed from the
    /// driver's eye, <c>"camera"</c> is a screen showing a rear camera. Any other value is rejected on load.</summary>
    public string CenterMirrorMode { get; init; } = CenterMirrorModeMirror;

    /// <summary>Turn of the interior mirror's glass from its default aim (straight back from the resting eye), in degrees: positive yaw = sees more to the right, positive pitch = sees higher. Default 0, bounded by ±15.</summary>
    public float CenterMirrorYawDegrees { get; init; }
    /// <inheritdoc cref="CenterMirrorYawDegrees"/>
    public float CenterMirrorPitchDegrees { get; init; }

    /// <summary>Value of <see cref="CenterMirrorMode"/> for a real reflection (the default).</summary>
    public const string CenterMirrorModeMirror = "mirror";
    /// <summary>Value of <see cref="CenterMirrorMode"/> for a rear-camera screen.</summary>
    public const string CenterMirrorModeCamera = "camera";

    /// <summary>True when the central mirror is a rear-camera screen rather than a reflection.</summary>
    public bool CenterMirrorIsCamera => CenterMirrorMode == CenterMirrorModeCamera;

    /// <summary>True when <c>visual.keychain</c> is present, not disabled, and names a plush model.</summary>
    public bool KeychainEnabled => Keychain is { Enabled: true, Model: not null };

    internal void Validate()
    {
        Keychain?.Validate();
        TireDeformation?.Validate();
        Nodes?.Validate();
        Wipers?.Validate();
        CabinLighting?.Validate();
        if (CenterMirrorMode is not (CenterMirrorModeMirror or CenterMirrorModeCamera))
            throw new InvalidDataException($"visual.centerMirrorMode must be \"{CenterMirrorModeMirror}\" or \"{CenterMirrorModeCamera}\", not \"{CenterMirrorMode}\".");
        if (!(MathF.Abs(CenterMirrorYawDegrees) <= 15f) || !(MathF.Abs(CenterMirrorPitchDegrees) <= 15f))
            throw new InvalidDataException("visual.centerMirrorYawDegrees and visual.centerMirrorPitchDegrees must be within ±15°.");
        if (!IsRelativePath(Scene))
            throw new InvalidDataException("visual.scene must be a relative path inside the vehicle directory.");
        if (!(ImportedWheelRadiusMeters > 0f) || !float.IsFinite(ImportedWheelRadiusMeters))
            throw new InvalidDataException("visual.importedWheelRadiusMeters must be positive and finite.");
    }

    internal static bool IsRelativePath(string? path) =>
        !string.IsNullOrWhiteSpace(path) && path.IndexOfAny(['\\', ':', '?', '#']) < 0 &&
        !path.Split('/').Any(segment => string.IsNullOrWhiteSpace(segment) || segment is "." or "..");
}

/// <summary>
/// <c>visual.nodes</c>: which node of the GLB plays which role. Paths are relative to the root of the model (the
/// <c>model.tscn</c> root, e.g. <c>Asset/COCKPIT_HR_185/MIRROR_C_327</c>); every field is optional and a missing one turns its function off.
/// </summary>
public sealed class VehicleVisualNodes
{
    /// <summary>Node holding the harness belt meshes (the window net must not be under it).</summary>
    public string? Harness { get; init; }
    /// <summary>Node holding the window net meshes.</summary>
    public string? WindowNet { get; init; }
    /// <summary>Interior mirror (reflection or rear-camera screen, see <c>visual.centerMirrorMode</c>); also a contact volume of the keychain.</summary>
    public string? CenterMirror { get; init; }
    /// <summary>Windscreen glass: a contact plane of the keychain.</summary>
    public string? Windshield { get; init; }
    /// <summary>Door mirrors: the one at negative model X is the left one.</summary>
    public IReadOnlyList<string>? SideMirrors { get; init; }

    internal void Validate()
    {
        foreach ((string field, string? path) in new[]
                 { ("harness", Harness), ("windowNet", WindowNet), ("centerMirror", CenterMirror), ("windshield", Windshield) })
            if (path is not null && !VehicleVisualConfiguration.IsRelativePath(path))
                throw new InvalidDataException($"visual.nodes.{field} must be a node path relative to the model root.");
        foreach (string path in SideMirrors ?? [])
            if (!VehicleVisualConfiguration.IsRelativePath(path))
                throw new InvalidDataException("visual.nodes.sideMirrors must be node paths relative to the model root.");
    }
}

/// <summary>
/// <c>visual.keychain</c>: the plush hung from the interior mirror. Only <see cref="Enabled"/> is required; the other
/// fields override the defaults of <see cref="KeychainPendulumSettings"/>.
/// </summary>
public sealed class VehicleKeychainConfiguration
{
    /// <summary>False: no node, no model loaded, no dynamics. Default true.</summary>
    public bool Enabled { get; init; } = true;
    /// <summary>Plush GLB, relative to the package folder, origin at its loop (e.g. <c>props/capybara_plush.glb</c>). Without it there is no plush.</summary>
    public string? Model { get; init; }
    /// <summary>String length (m, &gt; 0). Default 0.09.</summary>
    public float? LengthMeters { get; init; }
    /// <summary>Mass of the plush (kg, &gt; 0). Default 0.02.</summary>
    public float? MassKg { get; init; }
    /// <summary>Damping of the swing (N·s/m, ≥ 0). Default 0.018.</summary>
    public float? DampingNsPerM { get; init; }
    /// <summary>Restitution when the string tightens (0 to 1). Default 0.1.</summary>
    public float? StringRestitution { get; init; }
    /// <summary>Period of the twist (s, &gt; 0). Default 4.5.</summary>
    public float? TwistPeriodSeconds { get; init; }
    /// <summary>Damping ratio of the twist (≥ 0). Default 0.04.</summary>
    public float? TwistDampingRatio { get; init; }
    /// <summary>Stiffness of the soft contacts (N/m, ≥ 0). Default 50.</summary>
    public float? ContactStiffnessNPerM { get; init; }
    /// <summary>Damping of the soft contacts (N·s/m, ≥ 0). Default 2.</summary>
    public float? ContactDampingNsPerM { get; init; }

    /// <summary>The defaults of <see cref="KeychainPendulumSettings"/> with the overrides applied.</summary>
    public KeychainPendulumSettings ToSettings()
    {
        KeychainPendulumSettings defaults = new();
        return defaults with
        {
            LengthMeters = LengthMeters ?? defaults.LengthMeters,
            MassKg = MassKg ?? defaults.MassKg,
            DampingNsPerM = DampingNsPerM ?? defaults.DampingNsPerM,
            StringRestitution = StringRestitution ?? defaults.StringRestitution,
            TwistPeriodSeconds = TwistPeriodSeconds ?? defaults.TwistPeriodSeconds,
            TwistDampingRatio = TwistDampingRatio ?? defaults.TwistDampingRatio,
            ContactStiffnessNPerM = ContactStiffnessNPerM ?? defaults.ContactStiffnessNPerM,
            ContactDampingNsPerM = ContactDampingNsPerM ?? defaults.ContactDampingNsPerM
        };
    }

    internal void Validate()
    {
        if (Model is not null && !VehicleVisualConfiguration.IsRelativePath(Model))
            throw new InvalidDataException("visual.keychain.model must be a relative path inside the vehicle directory.");
        try { ToSettings().Validate(); }
        catch (InvalidDataException exception)
        {
            throw new InvalidDataException($"visual.keychain: {exception.Message}");
        }
    }
}


/// <summary>
/// <c>visual.cabinLighting</c>: a box-shaped interior reflection probe fixed to the vehicle that replaces the sky ambient light and the sky
/// reflections inside the cabin by a dark ambient colour and a dim reflection. The box is placed relative to the driver's eye (the
/// <c>DriverEye</c> marker), in the vehicle frame (X right, Y up, Z back, metres); a vehicle without that marker gets no probe.
/// </summary>
public sealed class VehicleCabinLightingConfiguration
{
    /// <summary>False: no probe. Default true (the section being present).</summary>
    public bool Enabled { get; init; } = true;
    /// <summary>Centre of the box relative to the driver's eye (m; X right, Y up, Z back). Default [0, 0, -0.2].</summary>
    public float[]? CenterFromEyeMeters { get; init; }
    /// <summary>Full size of the box (m; X width, Y height, Z length), each 0.3 to 4. Default [1.4, 1.1, 1.8]. It must hold the cabin only, not the outer body.</summary>
    public float[]? SizeMeters { get; init; }
    /// <summary>Ambient colour inside the box, <c>#RRGGBB</c>. Default <c>#303236</c>.</summary>
    public string AmbientColor { get; init; } = "#303236";
    /// <summary>Energy of the ambient colour (0 to 4). Default 0.45.</summary>
    public float AmbientEnergy { get; init; } = .45f;
    /// <summary>Intensity of the reflections of the probe (0 to 2). Default 0.35.</summary>
    public float ReflectionIntensity { get; init; } = .35f;

    public static readonly float[] DefaultCenterFromEyeMeters = [0f, 0f, -.2f];
    public static readonly float[] DefaultSizeMeters = [1.4f, 1.1f, 1.8f];

    /// <summary>Centre with its default applied.</summary>
    public float[] Center => CenterFromEyeMeters ?? DefaultCenterFromEyeMeters;
    /// <summary>Size with its default applied.</summary>
    public float[] Size => SizeMeters ?? DefaultSizeMeters;

    /// <summary>The ambient colour as 0 to 1 red, green and blue components.</summary>
    public (float R, float G, float B) AmbientRgb()
    {
        int v = Convert.ToInt32(AmbientColor[1..], 16);
        return (((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f);
    }

    internal void Validate()
    {
        const string p = "visual.cabinLighting.";
        if (CenterFromEyeMeters is { } center)
        {
            if (center.Length != 3 || center.Any(v => !float.IsFinite(v) || Math.Abs(v) > 3f))
                throw new InvalidDataException(p + "centerFromEyeMeters must hold 3 finite values within 3 m.");
        }
        if (SizeMeters is { } size)
        {
            if (size.Length != 3 || size.Any(v => !float.IsFinite(v) || v < .3f || v > 4f))
                throw new InvalidDataException(p + "sizeMeters must hold 3 values between 0.3 and 4 m.");
        }
        if (AmbientColor is null || AmbientColor.Length != 7 || AmbientColor[0] != '#' || !AmbientColor[1..].All(Uri.IsHexDigit))
            throw new InvalidDataException(p + "ambientColor must be a #RRGGBB colour.");
        VehicleWipersConfiguration.Bound(p + "ambientEnergy", AmbientEnergy, 0f, 4f);
        VehicleWipersConfiguration.Bound(p + "reflectionIntensity", ReflectionIntensity, 0f, 2f);
    }
}


/// <summary>
/// <c>visual.tireDeformation</c>: visual deformation of the tires drawn from the model-independent
/// <see cref="Contracts.TireDeformation"/>. Only <see cref="TireMeshes"/> is required (when enabled); gains and bounds have defaults.
/// </summary>
public sealed class VehicleTireDeformationConfiguration
{
    /// <summary>False: tires are not deformed. Default true.</summary>
    public bool Enabled { get; init; } = true;
    /// <summary>Tire node of each wheel, relative to the imported wheel group. Required when <see cref="Enabled"/>.</summary>
    public VehicleTireMeshes? TireMeshes { get; init; }
    /// <summary>Multiplies the published radial compression (0 to 5). Default 1.</summary>
    public float RadialGain { get; init; } = 1f;
    /// <summary>Multiplies the published lateral offset (0 to 5). Default 1.</summary>
    public float LateralGain { get; init; } = 1f;
    /// <summary>Multiplies the published longitudinal offset (0 to 5). Default 1.</summary>
    public float LongitudinalGain { get; init; } = 1f;
    /// <summary>Axial bulge of the sidewall per metre of compression (0 to 3). Default 0.6.</summary>
    public float BulgeFactor { get; init; } = .6f;
    /// <summary>Half-angle around the contact where the carcass deforms (degrees, 10 to 120). Default 70.</summary>
    public float InfluenceAngleDegrees { get; init; } = 70f;
    /// <summary>Bound of each displacement as a fraction of the sidewall height (0 to 0.9). Default 0.45.</summary>
    public float MaxDeflectionFraction { get; init; } = .45f;
    /// <summary>Time constant of the exponential display smoothing (s, 0 to 0.2; 0 = none). Default 0.015.</summary>
    public float SmoothingSeconds { get; init; } = .015f;

    /// <summary>The settings of <see cref="TireDeformationVisualizer"/> (angle converted to radians).</summary>
    public TireDeformationVisualSettings ToSettings() => new(RadialGain, LateralGain, LongitudinalGain, BulgeFactor,
        InfluenceAngleDegrees * MathF.PI / 180f, MaxDeflectionFraction, SmoothingSeconds);

    internal void Validate()
    {
        if (Enabled && TireMeshes is null)
            throw new InvalidDataException("visual.tireDeformation.tireMeshes is required when the deformation is enabled.");
        TireMeshes?.Validate();
        Bound(nameof(RadialGain), RadialGain, 0f, 5f);
        Bound(nameof(LateralGain), LateralGain, 0f, 5f);
        Bound(nameof(LongitudinalGain), LongitudinalGain, 0f, 5f);
        Bound(nameof(BulgeFactor), BulgeFactor, 0f, 3f);
        Bound(nameof(InfluenceAngleDegrees), InfluenceAngleDegrees, 10f, 120f);
        Bound(nameof(MaxDeflectionFraction), MaxDeflectionFraction, 0f, .9f);
        Bound(nameof(SmoothingSeconds), SmoothingSeconds, 0f, .2f);
    }

    private static void Bound(string name, float value, float min, float max)
    {
        if (!float.IsFinite(value) || value < min || value > max)
            throw new InvalidDataException($"visual.tireDeformation.{char.ToLowerInvariant(name[0])}{name[1..]} must be between {min:0.##} and {max:0.##}.");
    }
}

/// <summary>Tire node of each wheel for <c>visual.tireDeformation.tireMeshes</c>, relative to the imported wheel group.</summary>
public sealed class VehicleTireMeshes
{
    public string? FrontLeft { get; init; }
    public string? FrontRight { get; init; }
    public string? RearLeft { get; init; }
    public string? RearRight { get; init; }

    /// <summary>The four paths ordered front-left, front-right, rear-left, rear-right.</summary>
    public string? this[int wheel] => wheel switch
    {
        0 => FrontLeft, 1 => FrontRight, 2 => RearLeft, 3 => RearRight, _ => throw new ArgumentOutOfRangeException(nameof(wheel))
    };

    internal void Validate()
    {
        foreach ((string field, string? path) in new[]
                 { ("frontLeft", FrontLeft), ("frontRight", FrontRight), ("rearLeft", RearLeft), ("rearRight", RearRight) })
            if (!VehicleVisualConfiguration.IsRelativePath(path))
                throw new InvalidDataException($"visual.tireDeformation.tireMeshes.{field} must be a node path relative to the wheel group.");
    }
}


/// <summary>
/// <c>visual.wipers</c>: a motor driving 1 to 4 blades through a sinusoidal linkage. Physical values (preload, radius,
/// friction, torque) are declared here and nowhere else; <c>audio.wipers</c> only shapes the sound.
/// </summary>
public sealed class VehicleWipersConfiguration
{
    public const int MaxBlades = RacingGame.Physics.Presentation.WiperSpecs.MaxBlades;

    public required VehicleWiperMotorConfiguration Motor { get; init; }
    /// <summary>1 to 4 blades.</summary>
    public required List<VehicleWiperBladeConfiguration> Blades { get; init; }
    /// <summary>Rubber on dry glass.</summary>
    public VehicleWiperFrictionConfiguration Friction { get; init; } = new();
    /// <summary>Fraction of the passive yaw that remains while the motor drives the blades, 0 to 1. Default 0.2.</summary>
    public float DrivenYawFactor { get; init; } = .2f;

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
            StickSlipSpeedMps = Friction.StickSlipSpeedMps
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
    /// <summary>Cycles per minute at the low speed (5 to 120). Required.</summary>
    public required float CyclesPerMinuteLow { get; init; }
    /// <summary>Cycles per minute at the high speed (5 to 150, at least the low one). Required.</summary>
    public required float CyclesPerMinuteHigh { get; init; }
    /// <summary>Pause between two intermittent cycles (s, 0 to 30). Default 4.</summary>
    public float IntermittentPauseSeconds { get; init; } = 4f;
    /// <summary>Rotor speed without load at the high speed (rpm, 500 to 12000); sets the gear ratio. Default 3000.</summary>
    public float NoLoadRotorRpmHigh { get; init; } = 3000f;
    /// <summary>Stall torque over the largest nominal load torque (1.2 to 10). Default 2.5.</summary>
    public float StallTorqueRatio { get; init; } = 2.5f;
    /// <summary>Current at the stall torque (A, 1 to 100). Default 18.</summary>
    public float StallCurrentAmps { get; init; } = 18f;
    /// <summary>Current without load (A, 0 to 10, below the stall current). Default 1.</summary>
    public float NoLoadCurrentAmps { get; init; } = 1f;
    /// <summary>Braking time on the parking contact (s, 0.01 to 0.3). Default 0.05.</summary>
    public float BrakeSeconds { get; init; } = .05f;
    /// <summary>Spin-up time to the no-load speed (s, 0.01 to 0.5). Default 0.08.</summary>
    public float SpinUpSeconds { get; init; } = .08f;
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
    /// <summary>Static coefficient (0.1 to 3, above the dynamic one). Default 1.0.</summary>
    public float StaticCoefficient { get; init; } = 1f;
    /// <summary>Dynamic coefficient (0.1 to 3). Default 0.7.</summary>
    public float DynamicCoefficient { get; init; } = .7f;
    /// <summary>Sliding speed under which the blade sticks and slips (m/s, 0.01 to 1). Default 0.12.</summary>
    public float StickSlipSpeedMps { get; init; } = .12f;

    internal void Validate()
    {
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
