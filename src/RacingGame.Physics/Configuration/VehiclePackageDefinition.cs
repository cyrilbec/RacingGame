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
    /// <summary>Rain intensity parameter (0 to 1), default "rain_intensity".</summary>
    public string? RainIntensity { get; init; }
    /// <summary>Tyre spray parameter (0 to 1), default "tire_spray".</summary>
    public string? TireSpray { get; init; }
    /// <summary>Upper bound of the exterior engine rpm parameter in rpm, default 20000.</summary>
    public float? EngineExtMaxRpm { get; init; }
    /// <summary>Upper bound of the interior engine rpm parameter in rpm, default 15000.</summary>
    public float? EngineIntMaxRpm { get; init; }
    /// <summary>Upper bound of the transmission speed parameter in km/h, default 350.</summary>
    public float? TransmissionMaxKmh { get; init; }
    /// <summary>Upper bound of the wind speed parameter in km/h, default 500.</summary>
    public float? WindMaxKmh { get; init; }
    /// <summary>Factor applied to the simulated rpm before the engine bounds, in (0, 2], default 1: maps the vehicle's rpm range onto the range the bank was recorded over.</summary>
    public float? EngineRpmScale { get; init; }

    internal void Validate()
    {
        foreach (string? name in new[] { Rpm, Throttle, State, WindSpeed, DrivetrainSpeed, AirPressure, Decay, RainIntensity, TireSpray })
            if (name is not null && string.IsNullOrWhiteSpace(name))
                throw new InvalidDataException("audio.studioParameters names must not be empty.");
        foreach (float? max in new[] { EngineExtMaxRpm, EngineIntMaxRpm, TransmissionMaxKmh, WindMaxKmh })
            if (max is { } v && (!float.IsFinite(v) || v <= 0f))
                throw new InvalidDataException("audio.studioParameters bounds must be positive and finite.");
        if (EngineRpmScale is { } scale && !(scale > 0f && scale <= 2f))
            throw new InvalidDataException("audio.studioParameters.engineRpmScale must lie in (0, 2].");
    }
}

public sealed class VehicleVisualConfiguration
{
    public required string Scene { get; init; }
    public float ImportedWheelRadiusMeters { get; init; }
    /// <summary>Optional radius of the front wheels in the GLB (m, > 0); absent = <see cref="ImportedWheelRadiusMeters"/>.</summary>
    [System.Text.Json.Serialization.JsonInclude] internal float? ImportedFrontWheelRadiusMeters { get; init; }
    /// <summary>Front radius of the imported model: the optional key, else <see cref="ImportedWheelRadiusMeters"/> (a method, so the JSON fingerprint of existing packages is unchanged).</summary>
    public float ResolveImportedFrontWheelRadiusMeters() => ImportedFrontWheelRadiusMeters ?? ImportedWheelRadiusMeters;
    /// <summary>Optional plush hung from the interior mirror; absent = no plush.</summary>
    public VehicleKeychainConfiguration? Keychain { get; init; }

    /// <summary>Visual deformation of the tires (squash, bulge, contact shift); absent = tires are never deformed.</summary>
    public VehicleTireDeformationConfiguration? TireDeformation { get; init; }

    /// <summary>Which node of the model plays which role (harness, net, mirrors); absent = those functions are off.</summary>
    public VehicleVisualNodes? Nodes { get; init; }

    /// <summary>Windscreen wipers: motor, linkage and 1 to 4 blades; absent = the blades stay fixed and silent. Replaces the former <c>visual.nodes.wiper</c>.</summary>
    public VehicleWipersConfiguration? Wipers { get; init; }

    /// <summary>Rear rain light (a node whose meshes glow when the driver switches it on); absent = no rain light.</summary>
    public VehicleRainLightConfiguration? RainLight { get; init; }

    /// <summary>Dark ambient light and reflections inside the cabin (a reflection probe); absent or <c>enabled: false</c> = no probe, the cabin is lit like the outside.</summary>
    public VehicleCabinLightingConfiguration? CabinLighting { get; init; }

    /// <summary>Hood camera (<c>visual.hoodCamera</c>): framing and optional mount vibration; absent = the current camera pose, no vibration. Presentation only, never the solver.
    /// Internal, read through <see cref="ResolveHoodCamera"/>: the reflection fingerprint of the manifests (JsonContextScenarios) lists public members only and must not move.</summary>
    [System.Text.Json.Serialization.JsonInclude] internal VehicleHoodCameraConfiguration? HoodCamera { get; init; }

    /// <summary>The hood camera block, or null when absent (a method, so the JSON fingerprint of existing packages is unchanged).</summary>
    public VehicleHoodCameraConfiguration? ResolveHoodCamera() => HoodCamera;

    /// <summary>Role of the model materials (<c>paint</c>, <c>carbon</c>, <c>metal</c>, <c>rim</c>, <c>brakeDisc</c>, <c>glass</c>, <c>lampLens</c>, <c>trim</c>) to exact material names (glTF names); purely visual, absent = no material converted.</summary>
    public Dictionary<string, string[]>? Materials { get; init; }

    /// <summary>Paint settings of the <c>paint</c> role (<c>visual.paint</c>); absent = defaults.</summary>
    public VehiclePaintConfiguration? Paint { get; init; }

    /// <summary>Roles accepted by <see cref="Materials"/>.</summary>
    public static readonly string[] MaterialRoles = ["paint", "carbon", "metal", "rim", "brakeDisc", "glass", "lampLens", "trim"];

    /// <summary>Kind of interior mirror <c>visual.nodes.centerMirror</c> is: <c>"mirror"</c> (default) is a real planar reflection computed from the
    /// driver's eye, <c>"camera"</c> is a screen showing a rear camera. Any other value is rejected on load.</summary>
    public string CenterMirrorMode { get; set; } = CenterMirrorModeMirror;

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
        RainLight?.Validate();
        CabinLighting?.Validate();
        HoodCamera?.Validate();
        Paint?.Validate();
        if (Materials is not null)
            foreach ((string role, string[] names) in Materials)
            {
                if (Array.IndexOf(MaterialRoles, role) < 0)
                    throw new InvalidDataException($"visual.materials: unknown role \"{role}\".");
                if (names is null || names.Any(string.IsNullOrWhiteSpace))
                    throw new InvalidDataException($"visual.materials.{role} must list non-empty material names.");
            }
        if (CenterMirrorMode is not (CenterMirrorModeMirror or CenterMirrorModeCamera))
            throw new InvalidDataException($"visual.centerMirrorMode must be \"{CenterMirrorModeMirror}\" or \"{CenterMirrorModeCamera}\", not \"{CenterMirrorMode}\".");
        if (!(MathF.Abs(CenterMirrorYawDegrees) <= 15f) || !(MathF.Abs(CenterMirrorPitchDegrees) <= 15f))
            throw new InvalidDataException("visual.centerMirrorYawDegrees and visual.centerMirrorPitchDegrees must be within ±15°.");
        if (!IsRelativePath(Scene))
            throw new InvalidDataException("visual.scene must be a relative path inside the vehicle directory.");
        if (!(ImportedWheelRadiusMeters > 0f) || !float.IsFinite(ImportedWheelRadiusMeters))
            throw new InvalidDataException("visual.importedWheelRadiusMeters must be positive and finite.");
        if (ImportedFrontWheelRadiusMeters is { } importedFront && (!(importedFront > 0f) || !float.IsFinite(importedFront)))
            throw new InvalidDataException("visual.importedFrontWheelRadiusMeters must be positive and finite.");
    }

    internal static bool IsRelativePath(string? path) =>
        !string.IsNullOrWhiteSpace(path) && path.IndexOfAny(['\\', ':', '?', '#']) < 0 &&
        !path.Split('/').Any(segment => string.IsNullOrWhiteSpace(segment) || segment is "." or "..");
}

/// <summary>Paint settings (<c>visual.paint</c>): flake amount, flip colour and amount at grazing angle, clearcoat.</summary>
public sealed class VehiclePaintConfiguration
{
    public float FlakeAmount { get; init; } = 0.6f;
    public float[] FlipColor { get; init; } = [1f, 1f, 1f];
    public float FlipAmount { get; init; }
    public float Clearcoat { get; init; } = 1f;

    internal void Validate()
    {
        if (!(FlakeAmount >= 0f && FlakeAmount <= 1f) || !(FlipAmount >= 0f && FlipAmount <= 1f) || !(Clearcoat >= 0f && Clearcoat <= 1f))
            throw new InvalidDataException("visual.paint flakeAmount, flipAmount and clearcoat must lie in [0, 1].");
        if (FlipColor is not { Length: 3 } || FlipColor.Any(c => !(c >= 0f && c <= 1f)))
            throw new InvalidDataException("visual.paint.flipColor must be three values in [0, 1].");
    }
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
    /// <summary>Dashboard screen showing a camera at the rear of the body, looking backwards; independent of the interior mirror.</summary>
    public string? RearCameraScreen { get; init; }

    internal void Validate()
    {
        foreach ((string field, string? path) in new[]
                 { ("harness", Harness), ("windowNet", WindowNet), ("centerMirror", CenterMirror), ("windshield", Windshield), ("rearCameraScreen", RearCameraScreen) })
            if (path is not null && !VehicleVisualConfiguration.IsRelativePath(path))
                throw new InvalidDataException($"visual.nodes.{field} must be a node path relative to the model root.");
        foreach (string path in SideMirrors ?? [])
            if (!VehicleVisualConfiguration.IsRelativePath(path))
                throw new InvalidDataException("visual.nodes.sideMirrors must be node paths relative to the model root.");
    }
}

/// <summary>
/// <c>visual.hoodCamera</c>: hood view framing and the optional mount of the camera (vibration of the support). Presentation only:
/// it never feeds the solver. Absent = current pose; <see cref="Mount"/> absent = no vibration.
/// Bounds are checked on load; out-of-range or non-finite values throw <see cref="InvalidDataException"/>.
/// </summary>
public sealed class VehicleHoodCameraConfiguration
{
    /// <summary>Downward tilt of the hood view (degrees, [-10, 20]). Default 6.</summary>
    public float PitchDownDegrees { get; set; } = 6f;
    /// <summary>Default vertical field of view of the hood view (degrees, [10, 100]). Default 72.</summary>
    public float FovDegrees { get; set; } = 72f;
    /// <summary>Mount of the camera (<c>visual.hoodCamera.mount</c>); absent = no vibration.</summary>
    public HoodMountSettings? Mount { get; set; }

    internal void Validate()
    {
        Bound("pitchDownDegrees", PitchDownDegrees, -10f, 20f);
        Bound("fovDegrees", FovDegrees, 10f, 100f);
        if (Mount is not { } mount) return;
        Bound("mount.pitchHz", mount.PitchHz, 5f, 100f);
        Bound("mount.rollHz", mount.RollHz, 5f, 100f);
        Bound("mount.heaveHz", mount.HeaveHz, 5f, 100f);
        Bound("mount.damping", mount.Damping, .01f, 1f);
        Bound("mount.armMeters", mount.ArmMeters, .02f, .5f);
        Bound("mount.maxAngleDegrees", mount.MaxAngleDegrees, .1f, 10f);
        Bound("mount.maxHeaveMeters", mount.MaxHeaveMeters, .001f, .1f);
    }

    private static void Bound(string field, float value, float min, float max)
    {
        if (!float.IsFinite(value) || value < min || value > max)
            throw new InvalidDataException(
                $"visual.hoodCamera.{field} must be within [{min.ToString(System.Globalization.CultureInfo.InvariantCulture)}, {max.ToString(System.Globalization.CultureInfo.InvariantCulture)}].");
    }
}

/// <summary>
/// <c>visual.keychain</c>: the plush hung from the interior mirror. Only <see cref="Enabled"/> is required; the other
/// fields override the defaults of <see cref="KeychainPendulumSettings"/>.
/// </summary>
public sealed class VehicleKeychainConfiguration
{
    /// <summary>False: no node, no model loaded, no dynamics. Default true.</summary>
    public bool Enabled { get; set; } = true;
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
/// <c>visual.rainLight</c>: the rear rain light. <see cref="Node"/> is a node path relative to the model root whose meshes glow when the
/// light is on, steady or blinking at <see cref="FrequencyHz"/>. An absent or unresolved node does nothing, without error.
/// </summary>
public sealed class VehicleRainLightConfiguration
{
    public const string ModeSteady = "steady";
    public const string ModeBlink = "blink";

    public string? Node { get; init; }
    /// <summary><c>steady</c> (default) or <c>blink</c>.</summary>
    public string Mode { get; set; } = ModeSteady;
    /// <summary>Blink frequency in hertz (0.5 to 10), default 2. Ignored when steady.</summary>
    public float FrequencyHz { get; set; } = 2f;

    internal void Validate()
    {
        if (Node is not null && !VehicleVisualConfiguration.IsRelativePath(Node))
            throw new InvalidDataException("visual.rainLight.node must be a node path relative to the model root.");
        if (Mode != ModeSteady && Mode != ModeBlink)
            throw new InvalidDataException("visual.rainLight.mode must be \"steady\" or \"blink\".");
        if (!float.IsFinite(FrequencyHz) || FrequencyHz < .5f || FrequencyHz > 10f)
            throw new InvalidDataException("visual.rainLight.frequencyHz must be between 0.5 and 10.");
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
    public bool Enabled { get; set; } = true;
    /// <summary>Centre of the box relative to the driver's eye (m; X right, Y up, Z back). Default [0, 0, -0.2].</summary>
    public float[]? CenterFromEyeMeters { get; init; }
    /// <summary>Full size of the box (m; X width, Y height, Z length), each 0.3 to 4. Default [1.4, 1.1, 1.8]. It must hold the cabin only, not the outer body.</summary>
    public float[]? SizeMeters { get; init; }
    /// <summary>Ambient colour inside the box, <c>#RRGGBB</c>. Default <c>#303236</c>.</summary>
    public string AmbientColor { get; set; } = "#303236";
    /// <summary>Energy of the ambient colour (0 to 4). Default 0.45.</summary>
    public float AmbientEnergy { get; set; } = .45f;
    /// <summary>Intensity of the reflections of the probe (0 to 2). Default 0.35.</summary>
    public float ReflectionIntensity { get; set; } = .35f;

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
    public bool Enabled { get; set; } = true;
    /// <summary>Tire node of each wheel, relative to the imported wheel group. Required when <see cref="Enabled"/>.</summary>
    public VehicleTireMeshes? TireMeshes { get; init; }
    /// <summary>Multiplies the published radial compression (0 to 5). Default 1.</summary>
    public float RadialGain { get; set; } = 1f;
    /// <summary>Multiplies the published lateral offset (0 to 5). Default 1.</summary>
    public float LateralGain { get; set; } = 1f;
    /// <summary>Multiplies the published longitudinal offset (0 to 5). Default 1.</summary>
    public float LongitudinalGain { get; set; } = 1f;
    /// <summary>Axial bulge of the sidewall per metre of compression (0 to 3). Default 0.6.</summary>
    public float BulgeFactor { get; set; } = .6f;
    /// <summary>Half-angle around the contact where the carcass deforms (degrees, 10 to 120). Default 70.</summary>
    public float InfluenceAngleDegrees { get; set; } = 70f;
    /// <summary>Bound of each displacement as a fraction of the sidewall height (0 to 0.9). Default 0.45.</summary>
    public float MaxDeflectionFraction { get; set; } = .45f;
    /// <summary>Time constant of the exponential display smoothing (s, 0 to 0.2; 0 = none). Default 0.015.</summary>
    public float SmoothingSeconds { get; set; } = .015f;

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
