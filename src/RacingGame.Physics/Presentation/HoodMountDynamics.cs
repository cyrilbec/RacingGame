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
/// Spring-damper support of the hood camera (presentation only, never read by the solver). Three independent second-order axes
/// (pitch, roll, heave) driven by the specific force at the mount point, integrated semi-implicitly (velocity then position).
/// No allocation in <see cref="Step"/>.
/// </summary>
public sealed class HoodMountDynamics(HoodMountSettings settings)
{
    private readonly HoodMountSettings _settings = settings;
    private double _pitch, _pitchRate, _roll, _rollRate, _heave, _heaveRate;
    private double _pitchSum, _rollSum, _heaveSum;
    private long _steps;
    private bool _hasPrevious;
    private Vector3 _previousVelocityWorld, _previousOmegaBody;

    /// <summary>State, sums and step count back to 0.</summary>
    public void Reset()
    {
        _pitch = _pitchRate = _roll = _rollRate = _heave = _heaveRate = 0d;
        _pitchSum = _rollSum = _heaveSum = 0d;
        _steps = 0;
        _hasPrevious = false;
        _previousVelocityWorld = _previousOmegaBody = Vector3.Zero;
    }

    /// <summary>
    /// Advances the support by one physics step. <paramref name="velocityWorld"/> and <paramref name="angularVelocity"/> are the
    /// solver's <c>VehicleState.LinearVelocityMps</c> and <c>AngularVelocityRadPerSec</c>, both in the WORLD frame
    /// (the Headless scenarios rotate the angular velocity by <c>Conjugate(Orientation)</c> to read it in the body frame);
    /// both are brought into the body frame here. A non-finite input calls <see cref="Reset"/>.
    /// </summary>
    public void Step(float dt, Vector3 mountFromReference, Quaternion orientation, Vector3 velocityWorld, Vector3 angularVelocity)
    {
        if (!(dt > 0f) || !float.IsFinite(dt) || !IsFinite(mountFromReference) || !IsFinite(velocityWorld) || !IsFinite(angularVelocity)
            || !float.IsFinite(orientation.X) || !float.IsFinite(orientation.Y) || !float.IsFinite(orientation.Z) || !float.IsFinite(orientation.W))
        {
            Reset();
            return;
        }

        Quaternion toBody = Quaternion.Inverse(orientation);
        Vector3 omega = Vector3.Transform(angularVelocity, toBody);
        Vector3 alpha = Vector3.Zero, aCg = Vector3.Zero;
        if (_hasPrevious)
        {
            alpha = (omega - _previousOmegaBody) / dt;
            aCg = Vector3.Transform((velocityWorld - _previousVelocityWorld) / dt, toBody);
        }
        _previousVelocityWorld = velocityWorld;
        _previousOmegaBody = omega;
        _hasPrevious = true;

        Vector3 r = mountFromReference;
        Vector3 f = aCg + Vector3.Cross(alpha, r) + Vector3.Cross(omega, Vector3.Cross(omega, r));

        double h = dt;
        double wp = 2d * Math.PI * _settings.PitchHz, wr = 2d * Math.PI * _settings.RollHz, wh = 2d * Math.PI * _settings.HeaveHz;
        double zeta = _settings.Damping, arm = _settings.ArmMeters;
        double pitchAcc = -f.X / arm - alpha.Y - 2d * zeta * wp * _pitchRate - wp * wp * _pitch;
        double rollAcc = f.Y / arm - alpha.X - 2d * zeta * wr * _rollRate - wr * wr * _roll;
        double heaveAcc = -f.Z - 2d * zeta * wh * _heaveRate - wh * wh * _heave;

        double angleStop = _settings.MaxAngleDegrees * Math.PI / 180d, heaveStop = _settings.MaxHeaveMeters;
        Integrate(ref _pitch, ref _pitchRate, pitchAcc, h, angleStop);
        Integrate(ref _roll, ref _rollRate, rollAcc, h, angleStop);
        Integrate(ref _heave, ref _heaveRate, heaveAcc, h, heaveStop);

        if (!double.IsFinite(_pitch + _roll + _heave))
        {
            Reset();
            return;
        }
        _pitchSum += _pitch;
        _rollSum += _roll;
        _heaveSum += _heave;
        _steps++;
    }

    private static void Integrate(ref double position, ref double rate, double acceleration, double h, double stop)
    {
        rate += acceleration * h;
        position += rate * h;
        if (position > stop) { position = stop; rate = 0d; }
        else if (position < -stop) { position = -stop; rate = 0d; }
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    /// <summary>Current state and sums.</summary>
    public HoodMountPresentation Presentation() =>
        new((float)_pitch, (float)_roll, (float)_heave, _pitchSum, _rollSum, _heaveSum, _steps);
}
