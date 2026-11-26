using RacingGame.Physics.Contracts;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Vehicle;

/// <summary>Derives, from the presented states, the velocity and the specific force of the body (acceleration minus gravity), in the body frame (ISO: X forward, Y left, Z up).</summary>
internal sealed class VehicleBodyMotion
{
    private const float GravityMps2 = 9.80665f;
    private NVector3? _previousVelocity;

    public NVector3 SpecificForce { get; private set; } = new(0f, 0f, GravityMps2);
    public NVector3 Velocity { get; private set; }
    /// <summary>The specific force in the model axes (X right, Y up, Z back), the input of the visual dynamics.</summary>
    public NVector3 SpecificForceInModel => new(-SpecificForce.Y, SpecificForce.Z, -SpecificForce.X);
    /// <summary>True once two states have been seen: the acceleration is then meaningful.</summary>
    public bool IsValid { get; private set; }

    public void Reset()
    {
        _previousVelocity = null;
        IsValid = false;
        SpecificForce = new(0f, 0f, GravityMps2);
        Velocity = default;
    }

    public void Update(in VehicleState state, float deltaSeconds)
    {
        NQuaternion toBody = NQuaternion.Inverse(state.Orientation);
        Velocity = NVector3.Transform(state.LinearVelocityMps, toBody);
        NVector3? previous = _previousVelocity;
        if (deltaSeconds <= 0f)
        {
            // A paused or repeated frame brings no information: keep the previous state.
            return;
        }
        _previousVelocity = state.LinearVelocityMps;
        if (previous is not { } before) { IsValid = false; return; }
        NVector3 world = (state.LinearVelocityMps - before) / deltaSeconds + new NVector3(0f, 0f, GravityMps2);
        SpecificForce = NVector3.Transform(world, toBody);
        IsValid = true;
    }

    /// <summary>Body frame (X forward, Y left, Z up) to the model axes (X right, Y up, Z backwards).</summary>
    public static Godot.Vector3 ToModel(NVector3 body) => new(-body.Y, body.Z, -body.X);
}
