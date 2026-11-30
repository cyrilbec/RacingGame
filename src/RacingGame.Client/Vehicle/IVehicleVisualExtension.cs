using Godot;
using RacingGame.Physics.Contracts;
using RacingGame.Host;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Vehicle;

/// <summary>Velocity and specific force of the body, in the body frame (ISO: X forward, Y left, Z up), as published by the host.</summary>
internal readonly struct VehicleMotion(NVector3 specificForce, NVector3 velocity, bool isValid)
{
    public NVector3 SpecificForce { get; } = specificForce;
    public NVector3 Velocity { get; } = velocity;
    /// <summary>True once two states have been seen: the acceleration is then meaningful.</summary>
    public bool IsValid { get; } = isValid;
    /// <summary>The specific force in the model axes (X right, Y up, Z back), the input of the visual dynamics.</summary>
    public NVector3 SpecificForceInModel
    {
        get
        {
            Vector3 model = CoordinateConverter.ToGodotPosition(SpecificForce);
            return new NVector3(model.X, model.Y, model.Z);
        }
    }
}

/// <summary>What a visual extension reads at each presentation step. A ref struct: nothing is copied, nothing is allocated.</summary>
internal readonly ref struct VehiclePresentContext
{
    /// <summary>The frame of the host being presented.</summary>
    public readonly ref readonly FrameView View;
    /// <summary>Velocity and specific force of the body for this frame.</summary>
    public readonly VehicleMotion Motion;
    /// <summary>Presentation step in seconds, clamped to [0, 0.1].</summary>
    public readonly float DeltaSeconds;
    /// <summary>User intensity of the driver's motion (0 off, 1 nominal).</summary>
    public readonly float ViewMotionScale;
    /// <summary>Transitional (plan 22, prompts 07 and 09): what the view does not carry yet (tire shapes and emissions, wipers, damage).</summary>
    public readonly ref readonly VehicleFrame Frame;

    public VehiclePresentContext(in FrameView view, in VehicleFrame frame, float deltaSeconds, float viewMotionScale)
    {
        View = ref view;
        Frame = ref frame;
        ref readonly BodyMotionView motion = ref view.Dynamics.Motion;
        Motion = new VehicleMotion(motion.SpecificForce, motion.Velocity, motion.IsValid != 0);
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
