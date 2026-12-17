using System.Text.Json;
using System.Text.Json.Serialization;
using RacingGame.Physics.Contracts;

namespace RacingGame.Controls;

/// <summary>
/// Turn of one door mirror from its default aim, which sends the driver's eye straight back. Positive yaw shows more of
/// the right-hand side, positive pitch shows higher; the image moves twice as far as the glass.
/// </summary>
public readonly record struct MirrorAdjustment(float YawDegrees, float PitchDegrees)
{
    public const float MaxDegrees = 15f;

    public bool IsZero => this == default;

    public MirrorAdjustment Clamped() => new(Clamp(YawDegrees), Clamp(PitchDegrees));

    private static float Clamp(float value) => float.IsFinite(value) ? Math.Clamp(value, -MaxDegrees, MaxDegrees) : 0f;
}

/// <summary>Mirror the user can aim: the two door mirrors and the central one (reflection only).</summary>
public enum MirrorId { Left, Right, Center }

/// <summary>
/// Per-vehicle user settings, independent of the control profile. To add a setting: one property with its
/// default, its rule in <see cref="Normalized"/>, its term in <see cref="IsDefault"/>, and a test.
/// </summary>
public sealed record VehicleUserSettings
{
    public const float MinInteriorFovDegrees = 10f;
    public const float MaxInteriorFovDegrees = 100f;
    public const float DefaultInteriorFovDegrees = 49f;
    /// <summary>Bornes du FOV capot ; le défaut n'est pas stocké (null) : c'est celui du manifeste du véhicule.</summary>
    public const float MinHoodFovDegrees = 10f;
    public const float MaxHoodFovDegrees = 100f;
    /// <summary>Défaut du FOV capot quand le manifeste ne donne pas de bloc <c>visual.hoodCamera</c>.</summary>
    public const float DefaultHoodFovDegrees = 72f;
    public const float MaxViewMotionPercent = 200f;
    public const float DefaultViewMotionPercent = 100f;
    /// <summary>Generous bounds of the stored cockpit values; the vehicle's own limits apply when they are used.</summary>
    public const int MaxCockpitLevel = 32;
    public const float MaxBrakeBiasOffsetPercent = 30f;
    /// <summary>Longest stored livery id; a longer one is dropped on load.</summary>
    public const int MaxLiveryIdLength = 64;

    /// <summary>Vertical field of view of the interior view, in degrees (same scale as Le Mans Ultimate).</summary>
    public float InteriorFovDegrees { get; set; } = DefaultInteriorFovDegrees;
    /// <summary>Vertical field of view of the hood view, in degrees; null keeps the vehicle manifest's value (no stored entry).</summary>
    public float? HoodFovDegrees { get; init; }
    /// <summary>Intensity of the cockpit view and harness motion, in percent of the nominal motion (0 off, 200 doubled).</summary>
    public float ViewMotionPercent { get; set; } = DefaultViewMotionPercent;
    /// <summary>Driver seat offset from the eye marker.</summary>
    public SeatAdjustment Seat { get; init; }
    /// <summary>ABS level chosen in the cockpit; null keeps the vehicle's default. 0 is off.</summary>
    public int? AbsLevel { get; init; }
    /// <summary>Traction control level chosen in the cockpit; null keeps the vehicle's default. 0 is off.</summary>
    public int? TcLevel { get; init; }
    /// <summary>Front brake share offset from the vehicle's balance, in percentage points; null or 0 keeps the default.</summary>
    public float? BrakeBiasOffsetPercent { get; init; }
    /// <summary>Throttle shape level chosen in the cockpit; null keeps the vehicle's default. 0 is a linear pedal.</summary>
    public int? ThrottleLevel { get; init; }
    /// <summary>Zero-based engine map; null keeps the vehicle's default.</summary>
    public int? EngineMap { get; init; }
    /// <summary>Steering weight (force feedback, 0 to 1) chosen for this vehicle; null keeps the manifest default, then the profile's value.</summary>
    public float? SteeringWeight { get; init; }
    /// <summary>Livery (<c>visual.liveries</c> id of the manifest) chosen for this vehicle; null keeps the manifest default.</summary>
    public string? LiveryId { get; init; }
    /// <summary>Left door mirror turn from its default aim (degrees of glass).</summary>
    public MirrorAdjustment MirrorLeft { get; init; }
    /// <summary>Right door mirror turn from its default aim (degrees of glass).</summary>
    public MirrorAdjustment MirrorRight { get; init; }
    /// <summary>Central mirror (reflection) turn from its default aim, in degrees of glass; the vehicle's fixed offset is kept.</summary>
    public MirrorAdjustment MirrorCenter { get; init; }
    /// <summary>
    /// Mode of each mirror: false = default aim (its turn is ignored but kept), true = the user's turn applies. Null only in a file
    /// written before the modes existed: <see cref="Normalized"/> then reads a non-zero turn as set, so that the turn is not lost.
    /// </summary>
    public bool? MirrorLeftCustom { get; init; }
    public bool? MirrorRightCustom { get; init; }
    public bool? MirrorCenterCustom { get; init; }

    /// <summary>Damage computation level at launch; a replay imposes the mode of its header.</summary>
    public DamageMode DamageMode { get; set; } = DamageMode.Full;

    /// <summary>Fields written by a newer game version, kept so that rewriting the file does not erase them.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; set; }

    /// <summary>Every field back to its default and nothing to preserve: the entry need not be stored.</summary>
    [JsonIgnore]
    public bool IsDefault => InteriorFovDegrees == DefaultInteriorFovDegrees && HoodFovDegrees is null && Seat.IsZero && ViewMotionPercent == DefaultViewMotionPercent && Unknown is not { Count: > 0 } &&
        DamageMode == DamageMode.Full && AbsLevel is null && TcLevel is null && ThrottleLevel is null && EngineMap is null && SteeringWeight is null && LiveryId is null && BrakeBiasOffsetPercent is null or 0f &&
        MirrorLeft.IsZero && MirrorRight.IsZero && MirrorCenter.IsZero &&
        MirrorLeftCustom is null or false && MirrorRightCustom is null or false && MirrorCenterCustom is null or false;

    /// <summary>Bounds each field; non-finite values fall back to the default.</summary>
    public VehicleUserSettings Normalized() => this with
    {
        InteriorFovDegrees = float.IsFinite(InteriorFovDegrees)
            ? Math.Clamp(InteriorFovDegrees, MinInteriorFovDegrees, MaxInteriorFovDegrees)
            : DefaultInteriorFovDegrees,
        HoodFovDegrees = HoodFovDegrees is { } hood && float.IsFinite(hood)
            ? Math.Clamp(hood, MinHoodFovDegrees, MaxHoodFovDegrees) : null,
        ViewMotionPercent = float.IsFinite(ViewMotionPercent)
            ? Math.Clamp(ViewMotionPercent, 0f, MaxViewMotionPercent) : DefaultViewMotionPercent,
        Seat = Seat.Clamped(),
        DamageMode = Enum.IsDefined(DamageMode) ? DamageMode : DamageMode.Full,
        AbsLevel = AbsLevel is { } abs ? Math.Clamp(abs, 0, MaxCockpitLevel) : null,
        TcLevel = TcLevel is { } tc ? Math.Clamp(tc, 0, MaxCockpitLevel) : null,
        BrakeBiasOffsetPercent = BrakeBiasOffsetPercent is { } bias && float.IsFinite(bias)
            ? Math.Clamp(bias, -MaxBrakeBiasOffsetPercent, MaxBrakeBiasOffsetPercent) : null,
        ThrottleLevel = ThrottleLevel is { } throttle ? Math.Clamp(throttle, 0, MaxCockpitLevel) : null,
        EngineMap = EngineMap is { } map ? Math.Clamp(map, 0, MaxCockpitLevel) : null,
        SteeringWeight = SteeringWeight is { } weight && float.IsFinite(weight) ? Math.Clamp(weight, 0f, 1f) : null,
        LiveryId = string.IsNullOrWhiteSpace(LiveryId) || LiveryId.Length > MaxLiveryIdLength ? null : LiveryId.Trim(),
        MirrorLeft = MirrorLeft.Clamped(),
        MirrorRight = MirrorRight.Clamped(),
        MirrorCenter = MirrorCenter.Clamped(),
        MirrorLeftCustom = MirrorLeftCustom ?? !MirrorLeft.Clamped().IsZero,
        MirrorRightCustom = MirrorRightCustom ?? !MirrorRight.Clamped().IsZero,
        MirrorCenterCustom = MirrorCenterCustom ?? false
    };
}

/// <summary>User settings of every vehicle, indexed by vehicle package id.</summary>
public sealed class VehicleSettingsLibrary
{
    public const int CurrentVersion = 1;
    public int Version { get; set; } = CurrentVersion;
    public Dictionary<string, VehicleUserSettings> Vehicles { get; set; } = [];
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Unknown { get; set; }

    /// <summary>Settings of a vehicle, or the defaults when it is unknown or the id is empty.</summary>
    public VehicleUserSettings Get(string vehicleId) =>
        !string.IsNullOrWhiteSpace(vehicleId) && Vehicles.TryGetValue(vehicleId, out var settings)
            ? settings.Normalized() : new();

    /// <summary>L'entrée stockée telle quelle (sans copie ni normalisation), ou null : sert à reconnaître un changement sans allouer.</summary>
    internal VehicleUserSettings? Stored(string vehicleId) =>
        !string.IsNullOrWhiteSpace(vehicleId) && Vehicles.TryGetValue(vehicleId, out var settings) ? settings : null;

    /// <summary>Stores normalized settings; an entry back to its defaults is removed.</summary>
    public void Set(string vehicleId, VehicleUserSettings settings)
    {
        if (string.IsNullOrWhiteSpace(vehicleId)) return;
        settings = settings.Normalized();
        if (settings.IsDefault) Vehicles.Remove(vehicleId);
        else Vehicles[vehicleId] = settings;
    }

    public VehicleSettingsLibrary Clone() => new()
    {
        Version = Version,
        Vehicles = new(Vehicles),
        Unknown = Unknown is null ? null : new(Unknown)
    };

}
