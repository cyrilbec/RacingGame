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
