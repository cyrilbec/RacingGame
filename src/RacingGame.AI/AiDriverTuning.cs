namespace RacingGame.AI;

/// <summary>
/// Optional refinements of <see cref="AiDriver"/> (chantier IA, rythme réel). A driver without tuning (the default) is the historical one, to the bit.
/// Every refinement reads only what a driver feels (pose, velocity, yaw rate, engine speed) and commands only the wheel and the pedals.
/// </summary>
public sealed record AiDriverTuning
{
    /// <summary>Gain on the heading error of the steering (historical: 0.8).</summary>
    public float HeadingGain { get; init; } = .8f;
    /// <summary>Gain on the filtered yaw-rate error of the steering damping (historical: 0.2).</summary>
    public float YawGain { get; init; } = .2f;
    /// <summary>Look-ahead of the path curvature that feeds the steering, in seconds (historical: 0.12).</summary>
    public float CurvaturePreviewSeconds { get; init; } = .12f;
    /// <summary>Look-ahead of the target speed, in seconds (historical: 0.1).</summary>
    public float SpeedPreviewSeconds { get; init; } = .1f;
    /// <summary>Extra road-wheel angle per lateral acceleration asked by the path, in rad per m/s² (the understeer gradient of the car); zero is off.</summary>
    public float UndersteerRadPerMps2 { get; init; }
    /// <summary>Time constant, in seconds, of the on-line estimate of the understeer gradient (steering beyond the kinematic angle, per lateral acceleration, in the corners driven so far); zero keeps <see cref="UndersteerRadPerMps2"/>. The estimate starts from that value.</summary>
    public float UndersteerLearnSeconds { get; init; }
    /// <summary>Gain of the leaky integral of the lateral error on the steering, in rad per (m·s); zero is off.</summary>
    public float LateralIntegralGain { get; init; }
    /// <summary>Time constant of the leak of that integral, in seconds.</summary>
    public float LateralIntegralLeakSeconds { get; init; } = 2f;
    /// <summary>Margin above the peak slip angle of the front tyres at which the steering stops, in degrees; negative is off. The slip angle is estimated from the pose, velocity and yaw rate.</summary>
    public float SlipGuardMarginDegrees { get; init; } = -1f;
    /// <summary>Drop rate of the speed factor, per second, while the front axle is asked beyond its peak slip angle (understeer: the driver lifts); zero is off.</summary>
    public float UndersteerLiftPerSecond { get; init; }
    /// <summary>Recovery rate of that factor, per second.</summary>
    public float UndersteerRecoverPerSecond { get; init; } = .25f;
    /// <summary>Lowest value of the speed factor of the understeer lift.</summary>
    public float UndersteerLiftFloor { get; init; } = .6f;
    /// <summary>Engine speed above the one the wheels would give (the rear wheels spin), as a ratio, from which the throttle closes; zero is off.</summary>
    public float WheelspinTolerance { get; init; }
    /// <summary>Throttle removed per unit of wheelspin above the tolerance.</summary>
    public float WheelspinGain { get; init; } = 4f;
    /// <summary>Rear slip angle (estimated from the pose, velocity and yaw rate) above which the throttle closes, in degrees; zero is off (the driver feels the tail step out).</summary>
    public float RearSlipLimitDegrees { get; init; }
    /// <summary>Throttle removed per radian of rear slip above the limit.</summary>
    public float RearSlipGain { get; init; } = 12f;
    /// <summary>Throttle held to the grip left by the measured lateral acceleration (friction ellipse); the historical driver does. False leaves the throttle to the speed error, the wheelspin guard and the yaw cut.</summary>
    public bool ThrottleEllipse { get; init; } = true;
    /// <summary>Throttle scale once the yaw-rate error passes <see cref="YawThrottleThreshold"/> (historical: 0.5 above 0.12 rad/s).</summary>
    public float YawThrottleCut { get; init; } = .5f;
    public float YawThrottleThreshold { get; init; } = .12f;
    /// <summary>Brake scale once the yaw-rate error passes <see cref="YawBrakeThreshold"/> (historical: 0.6 above 0.15 rad/s).</summary>
    public float YawBrakeCut { get; init; } = .6f;
    public float YawBrakeThreshold { get; init; } = .15f;
    /// <summary>Brake pedal scaled by sqrt(1 - use²) from the lateral acceleration already used (trail braking: the brake is released as the car turns in); false is off.</summary>
    public bool TrailBraking { get; init; }
    /// <summary>Exponent of the trail-braking release (1: the friction ellipse).</summary>
    public float TrailBrakingExponent { get; init; } = 1f;
}
