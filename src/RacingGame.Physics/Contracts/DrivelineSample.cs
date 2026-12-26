using System.Runtime.CompilerServices;

namespace RacingGame.Physics.Contracts;

/// <summary>Strength of the last firing of each cylinder, in firing order: 1 = the mean torque asked for, 0 = cut.</summary>
[InlineArray(MaximumCylinders)]
public struct CylinderStrengths
{
    public const int MaximumCylinders = 16;
    private float _first;
}

/// <summary>Engine and driveline at the end of one physics step, for what must follow them step by step (the engine sound).</summary>
public struct DrivelineSample
{
    /// <summary>Attempt of the session, filled by the session.</summary>
    public long Attempt;
    public float EngineRpm;
    /// <summary>Crank angle in the cycle (degrees, 0 to 720), 0 at the firing of the first cylinder; 0 without cylinders.</summary>
    public float CrankDeg;
    /// <summary>Indicated torque asked for, as a fraction of the full-load one: idle control included, cuts excluded.</summary>
    public float Combustion01;
    /// <summary>Throttle that reaches the engine, driver aids and blips included.</summary>
    public float Throttle01;
    public float BoostAbsoluteBar;
    /// <summary>Torque of the hybrid motor, driving or recovering, as a fraction of its largest one; 0 without a hybrid.</summary>
    public float HybridTorque01;
    /// <summary>Speed of the gearbox input shaft.</summary>
    public float InputRpm;
    /// <summary>Torque carried by the shafts, seen at the gearbox input (N·m).</summary>
    public float ShaftTorqueNm;
    /// <summary>Speed at which the lash closed during the step (rad/s at the wheels); 0 otherwise.</summary>
    public float LashImpactRadPerSec;
    public float SpeedMps;
    /// <summary>Engaged gear: -1 reverse, 0 neutral.</summary>
    public int Gear;
    public int CylinderCount;
    public bool Running, Cut;
    /// <summary>The cut only stops the ignition, as for a shift: the charges leave unburnt. The limiter stops the injection instead.</summary>
    public bool IgnitionCut;
    public CylinderStrengths Strengths;
    /// <summary>Lateness of the burning of the same firings (crank degrees); 0 without <see cref="EngineIrregularitySpecs"/>.</summary>
    public CylinderStrengths BurnLagsDeg;
}

/// <summary>Optional: a solver that publishes its engine and driveline at every step.</summary>
public interface IDrivelineSource
{
    void ReadDriveline(out DrivelineSample sample);
}
