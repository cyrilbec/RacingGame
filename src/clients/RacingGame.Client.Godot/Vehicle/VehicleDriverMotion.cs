using RacingGame.Client.Godot.Assembly;
using Godot;
using RacingGame.Host;
using RacingGame.Host.Presentation;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Motion of the driver's body (<see cref="IDriverBodyDynamics"/>) under the specific force of the car. It always exists: the
/// head of the interior view follows it even when the model has no harness. The optional <see cref="Harness"/> shows the
/// torso displacement on the belts. Both are scaled by the user's view-motion intensity.
/// </summary>
internal sealed class VehicleDriverMotion : IVehicleVisualExtension
{
    private NVector3 _head, _torso, _angles;

    /// <summary>Null when the model declares no harness or its meshes are not found.</summary>
    public VehicleHarness? Harness { get; set; }

    /// <summary>Head displacement in the vehicle frame (X right, Y up, Z back), already scaled by the user's intensity (m).</summary>
    public NVector3 HeadOffsetMeters => _head;

    /// <summary>Head pitch, yaw and roll, already scaled by the user's intensity (rad).</summary>
    public NVector3 HeadAnglesRad => _angles;

    /// <summary>The host computes the body (<c>FrameView.Driver</c>, scaled by <c>View.ViewMotionPercent</c>): the client only applies it.</summary>
    void IVehicleVisualExtension.Present(in VehiclePresentContext context)
    {
        ref readonly DriverMotionView driver = ref context.View.Driver;
        _head = driver.HeadOffsetMeters;
        _torso = driver.TorsoOffsetMeters;
        _angles = new NVector3(driver.HeadPitchRad, 0f, driver.HeadRollRad);
        PresentHarness();
    }

    public void Reset()
    {
        _head = _torso = _angles = NVector3.Zero;
        Harness?.Reset();
    }

    /// <summary>Diagnostics: settles a body under a constant specific force (model axes) and shows it on the harness; not used while playing.</summary>
    public void Force(NVector3 specificForce, double seconds, float viewMotionScale)
    {
        IDriverBodyDynamics dynamics = ClientHost.Presentation.CreateDriverBody();
        for (int i = 0; i < (int)(seconds * 120.0); i++) dynamics.Step(1f / 120f, specificForce);
        _head = dynamics.HeadOffsetMeters * viewMotionScale;
        _torso = dynamics.TorsoOffsetMeters * viewMotionScale;
        _angles = dynamics.HeadAnglesRad * viewMotionScale;
        PresentHarness();
    }

    private void PresentHarness() => Harness?.Present(new Vector3(_torso.X, _torso.Y, _torso.Z));
}
