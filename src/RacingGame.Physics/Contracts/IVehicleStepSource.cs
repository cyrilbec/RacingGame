using System.Numerics;

namespace RacingGame.Physics.Contracts;

/// <summary>Optional light step, like <see cref="IPhysicsTelemetrySource"/>: an external solver need not implement it.</summary>
public interface IVehicleStepSource
{
    /// <summary>Advances exactly like <see cref="IVehicleSimulation.Step"/>, without building a <see cref="VehicleFrame"/>.</summary>
    VehicleStepResult Advance(float fixedDeltaSeconds, in DriverInputs command);

    /// <summary>Pure: bit-identical to the <see cref="VehicleFrame"/> that Step would have returned at the same step.</summary>
    VehicleFrame ReadFrame();
}

/// <summary>The few fields the session reads at every step.</summary>
public readonly record struct VehicleStepResult(
    VehicleState State, Vector4? WheelSpeedsRadPerSec, Vector4? WheelSteeringAnglesRad,
    Vector4? CompressionMeters, bool? BackfireActive,
    ForceFeedbackOutput? ForceFeedback, GearChangeTelemetry? GearChange)
{
    /// <summary>Fallback for a solver without <see cref="IVehicleStepSource"/>: field-by-field copy of the frame.</summary>
    public static VehicleStepResult From(in VehicleFrame frame) => new(
        frame.State, frame.Presentation.WheelSpeedsRadPerSec, frame.Presentation.WheelSteeringAnglesRad,
        frame.Presentation.CompressionMeters, frame.Presentation.BackfireActive,
        frame.ForceFeedback, frame.GearChange);
}
