using System.Numerics;

namespace RacingGame.Physics.Contracts;

/// <summary>Optional light step, like <see cref="IPhysicsTelemetrySource"/>: an external solver need not implement it.</summary>
public interface IVehicleStepSource
{
    /// <summary>Advances exactly like <see cref="IVehicleSimulation.Step"/>, without building a <see cref="VehicleFrame"/>.</summary>
    VehicleStepResult Advance(float fixedDeltaSeconds, in DriverInputs command);

    /// <summary>Advances like <see cref="Advance(float, in DriverInputs)"/> in the wake of other cars; a source that ignores the wake keeps the default.</summary>
    VehicleStepResult Advance(float fixedDeltaSeconds, in DriverInputs command, in AeroWake wake) => Advance(fixedDeltaSeconds, in command);

    /// <summary>Constants of the wake field of this car: body area (m2) and the abscissas of the front and rear axles from the centre of mass (m). False without aerodynamics body.</summary>
    bool TryReadWakeGeometry(out float bodyAreaM2, out float frontAxleMeters, out float rearAxleMeters)
    {
        bodyAreaM2 = frontAxleMeters = rearAxleMeters = 0f;
        return false;
    }

    /// <summary>Pure: bit-identical to the <see cref="VehicleFrame"/> that Step would have returned at the same step.</summary>
    VehicleFrame ReadFrame();

    /// <summary>Contact points of the four wheels after the last step, for the opponent clustering. Allocation-free.</summary>
    void ReadFootprint(out WheelFootprint footprint);
}

/// <summary>World (x, y) contact points of the wheels; <see cref="OffGrid"/> when a wheel is beyond the reach of the track grids.</summary>
public struct WheelFootprint
{
    public Vector2 FrontLeft, FrontRight, RearLeft, RearRight;
    public bool OffGrid;
}

/// <summary>The few fields the session reads at every step.</summary>
public readonly record struct VehicleStepResult(
    VehicleState State, Vector4? WheelSpeedsRadPerSec, Vector4? WheelSteeringAnglesRad,
    Vector4? CompressionMeters, bool? BackfireActive,
    ForceFeedbackOutput? ForceFeedback, GearChangeTelemetry? GearChange)
{
    /// <summary>Water spray rate of each wheel (front left, front right, rear left, rear right), kg/s; zero without contact or without a solver that publishes it.</summary>
    public Vector4 WaterSprayKgPerS { get; init; }
    /// <summary>Water depth under each wheel (same order), m; zero without contact.</summary>
    public Vector4 WaterDepthMeters { get; init; }
    /// <summary>Share of the wheels in contact that run on grass, gravel, sand or dirt, in [0, 1]; zero without contact.</summary>
    public float OffRoadShare01 { get; init; }
    /// <summary>True when a wheel in contact runs on wet tarmac.</summary>
    public bool WetTarmac { get; init; }
    /// <summary>Drag area of the step, F_drag / q (m2); 0 under 5 m/s or without aerodynamics.</summary>
    public float DragAreaM2 { get; init; }
    /// <summary>True when the brake light is lit (brake command above 0.06).</summary>
    public bool BrakeLightOn { get; init; }
    /// <summary>Damage state; null without a damage model (mode Off, or no <c>physics.damage</c> section).</summary>
    public DamageState? Damage { get; init; }

    /// <summary>Same value in every field. The built-in equality is invalid on the inline arrays of the damage state, so the
    /// generated equality delegates here.</summary>
    public readonly bool SameAs(in VehicleStepResult other) =>
        State == other.State && WheelSpeedsRadPerSec == other.WheelSpeedsRadPerSec &&
        WheelSteeringAnglesRad == other.WheelSteeringAnglesRad && CompressionMeters == other.CompressionMeters &&
        BackfireActive == other.BackfireActive && ForceFeedback == other.ForceFeedback && GearChange == other.GearChange &&
        WaterSprayKgPerS == other.WaterSprayKgPerS && WaterDepthMeters == other.WaterDepthMeters &&
        OffRoadShare01 == other.OffRoadShare01 && WetTarmac == other.WetTarmac && BrakeLightOn == other.BrakeLightOn && DragAreaM2 == other.DragAreaM2 &&
        (Damage is { } damage ? other.Damage is { } otherDamage && damage.SameAs(in otherDamage) : other.Damage is null);

    public readonly bool Equals(VehicleStepResult other) => SameAs(in other);
    public override readonly int GetHashCode() => HashCode.Combine(State, WheelSpeedsRadPerSec, CompressionMeters, WetTarmac);

    /// <summary>Fallback for a solver without <see cref="IVehicleStepSource"/>: field-by-field copy of the frame.</summary>
    public static VehicleStepResult From(in VehicleFrame frame) => new(
        frame.State, frame.Presentation.WheelSpeedsRadPerSec, frame.Presentation.WheelSteeringAnglesRad,
        frame.Presentation.CompressionMeters, frame.Presentation.BackfireActive,
        frame.ForceFeedback, frame.GearChange) { BrakeLightOn = frame.Presentation.BrakeLightOn is true, Damage = frame.Presentation.Damage };
}
