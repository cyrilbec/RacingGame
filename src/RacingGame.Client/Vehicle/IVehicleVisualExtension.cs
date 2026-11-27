using Godot;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;

namespace RacingGame.Client.Vehicle;

/// <summary>What a visual extension reads at each presentation step. A ref struct: the frame is not copied, nothing is allocated.</summary>
internal readonly ref struct VehiclePresentContext
{
    /// <summary>The interpolated frame being presented.</summary>
    public readonly ref readonly VehicleFrame Frame;
    /// <summary>Velocity and specific force of the body, already updated for this frame.</summary>
    public readonly VehicleBodyMotion Motion;
    /// <summary>Presentation step in seconds, clamped to [0, 0.1].</summary>
    public readonly float DeltaSeconds;
    /// <summary>User intensity of the driver's motion (0 off, 1 nominal).</summary>
    public readonly float ViewMotionScale;

    public VehiclePresentContext(in VehicleFrame frame, VehicleBodyMotion motion, float deltaSeconds, float viewMotionScale)
    {
        Frame = ref frame;
        Motion = motion;
        DeltaSeconds = deltaSeconds;
        ViewMotionScale = viewMotionScale;
    }
}

/// <summary>
/// A purely visual effect of a vehicle model (wiper, window net, plush, driver body, tire deformation...). <see cref="VehicleView"/>
/// keeps a list of them: it calls <see cref="Present"/> once per frame, <see cref="Reset"/> on every new attempt and
/// <see cref="AttachWheel"/> while it builds each wheel, and knows nothing else about them. To add an effect, implement this
/// interface and register the instance in <see cref="VehicleView"/>; no other method of the view changes.
/// An effect is created by its own static factory, which returns null when the model lacks what it needs.
/// </summary>
internal interface IVehicleVisualExtension
{
    /// <summary>Updates the effect for one presented frame. Must not allocate.</summary>
    void Present(in VehiclePresentContext context);

    /// <summary>Returns to the rest state (new attempt).</summary>
    void Reset();

    /// <summary>Called for each wheel once its nodes are in place (rest pose, no spin, no steering); most effects ignore it.</summary>
    /// <param name="group">Imported wheel group.</param>
    /// <param name="steering">Wheel frame: origin at the hub, X right, Y up, -Z forward; follows steering and camber, not the spin.</param>
    void AttachWheel(int index, Node3D group, Node3D steering, string wheelName) { }
}
