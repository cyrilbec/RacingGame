using RacingGame.Physics.Presentation;
namespace RacingGame.Physics.Configuration;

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
