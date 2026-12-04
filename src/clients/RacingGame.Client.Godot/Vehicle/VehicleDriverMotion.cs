using Godot;
using RacingGame.Host.Presentation;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Motion of the driver's body (<see cref="DriverBodyDynamics"/>) under the specific force of the car. It always exists: the
/// head of the interior view follows it even when the model has no harness. The optional <see cref="Harness"/> shows the
/// torso displacement on the belts. Both are scaled by the user's view-motion intensity.
/// </summary>
internal sealed class VehicleDriverMotion : IVehicleVisualExtension
{
    private readonly DriverBodyDynamics _dynamics = new();

    /// <summary>Null when the model declares no harness or its meshes are not found.</summary>
    public VehicleHarness? Harness { get; set; }

    /// <summary>Head displacement in the vehicle frame (X right, Y up, Z back), before the intensity scale (m).</summary>
    public NVector3 HeadOffsetMeters => _dynamics.HeadOffsetMeters;

    /// <summary>Head pitch, yaw and roll, before the intensity scale (rad).</summary>
    public NVector3 HeadAnglesRad => _dynamics.HeadAnglesRad;

    void IVehicleVisualExtension.Present(in VehiclePresentContext context)
    {
        if (context.Motion.IsValid) _dynamics.Step(context.DeltaSeconds, context.Motion.SpecificForceInModel);
        PresentHarness(context.ViewMotionScale);
    }

    public void Reset()
    {
        _dynamics.Reset();
        Harness?.Reset();
    }

    /// <summary>Diagnostics: settles the body under a constant specific force (model axes) and shows it on the harness.</summary>
    public void Force(NVector3 specificForce, double seconds, float viewMotionScale)
    {
        _dynamics.Reset();
        for (int i = 0; i < (int)(seconds * 120.0); i++) _dynamics.Step(1f / 120f, specificForce);
        PresentHarness(viewMotionScale);
    }

    private void PresentHarness(float viewMotionScale)
    {
        NVector3 torso = _dynamics.TorsoOffsetMeters * viewMotionScale;
        Harness?.Present(new Vector3(torso.X, torso.Y, torso.Z));
    }
}
