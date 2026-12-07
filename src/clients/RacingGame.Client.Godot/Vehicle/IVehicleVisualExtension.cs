using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>What a visual extension reads at each presentation step. A ref struct: nothing is copied, nothing is allocated.</summary>
internal readonly ref struct VehiclePresentContext
{
    /// <summary>The frame of the host being presented.</summary>
    public readonly ref readonly FrameView View;
    /// <summary>Presentation step in seconds, clamped to [0, 0.1].</summary>
    public readonly float DeltaSeconds;
    /// <summary>User intensity of the driver's motion (0 off, 1 nominal).</summary>
    public readonly float ViewMotionScale;
    /// <summary>Particles the host publishes for this frame (<c>IHostBuffers.ParticleSpawns</c>), empty between two emissions.</summary>
    public readonly ReadOnlySpan<ParticleSpawnView> ParticleSpawns;
    public VehiclePresentContext(in FrameView view, float deltaSeconds, float viewMotionScale, ReadOnlySpan<ParticleSpawnView> particleSpawns = default)
    {
        ParticleSpawns = particleSpawns;
        View = ref view;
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
