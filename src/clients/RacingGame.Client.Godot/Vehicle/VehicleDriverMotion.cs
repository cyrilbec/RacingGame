using Godot;
using RacingGame.Host;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Motion of the driver's body under the specific force of the car, computed by the host. It always exists: the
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
    void IVehicleVisualExtension.Present(in VehiclePresentContext context) => Show(in context.View.Driver);

    /// <summary>Applies a body computed by the host: the frame being presented, or the one settled for the verification tools.</summary>
    public void Show(in DriverMotionView driver)
    {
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

    private void PresentHarness() => Harness?.Present(new Vector3(_torso.X, _torso.Y, _torso.Z));
}
