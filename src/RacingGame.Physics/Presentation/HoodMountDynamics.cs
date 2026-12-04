using System.Numerics;

namespace RacingGame.Physics.Presentation;

/// <summary>
/// <c>visual.hoodCamera.mount</c>: natural frequencies, damping, lever arm and stops of the hood camera's support (tremor of the
/// view). Presentation only: never read by the solver. Properties are <c>set</c> (not <c>init</c>) so that the JSON source generator
/// keeps the defaults of the absent keys (see <c>PhysicsJsonContext</c>).
/// </summary>
public sealed record HoodMountSettings
{
    /// <summary>Natural frequency in pitch (Hz, [5, 100]). Default 18.</summary>
    public float PitchHz { get; set; } = 18f;
    /// <summary>Natural frequency in roll (Hz, [5, 100]). Default 22.</summary>
    public float RollHz { get; set; } = 22f;
    /// <summary>Natural frequency vertically (Hz, [5, 100]). Default 30.</summary>
    public float HeaveHz { get; set; } = 30f;
    /// <summary>Damping ratio of the three axes ([0.01, 1]). Default 0.08.</summary>
    public float Damping { get; set; } = .08f;
    /// <summary>Equivalent lever arm, inertia / (mass × height) (m, [0.02, 0.5]). Default 0.12.</summary>
    public float ArmMeters { get; set; } = .12f;
    /// <summary>Stop of pitch and roll (degrees, [0.1, 10]). Default 2.</summary>
    public float MaxAngleDegrees { get; set; } = 2f;
    /// <summary>Vertical stop (m, [0.001, 0.1]). Default 0.02.</summary>
    public float MaxHeaveMeters { get; set; } = .02f;
}

/// <summary>Pitch, roll and heave of the hood camera's support with the running sums used for the per-frame average (see the support contract).</summary>
public readonly record struct HoodMountPresentation(float PitchRad, float RollRad, float HeaveMeters,
    double PitchSum, double RollSum, double HeaveSum, long Steps);

/// <summary>
/// Spring-damper support of the hood camera (presentation only, never read by the solver). Skeleton: <see cref="Step"/> does nothing yet.
/// </summary>
public sealed class HoodMountDynamics(HoodMountSettings settings)
{
    private readonly HoodMountSettings _settings = settings;

    /// <summary>State, sums and step count back to 0.</summary>
    public void Reset() { }

    /// <summary>Advances the support by one physics step.</summary>
    public void Step(float dt, Vector3 mountFromReference, Quaternion orientation, Vector3 velocityWorld, Vector3 angularVelocity) { }

    /// <summary>Current state and sums.</summary>
    public HoodMountPresentation Presentation() => default;
}
