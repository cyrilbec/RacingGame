using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Physics.Components.Steering;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    /// <summary>Share of a side contact carried by the front wheel: its X lever arm between the rear and the front axle.</summary>
    private float FrontShare(float localX)
    {
        float front = (_localWheelOffsets[0].X + _localWheelOffsets[1].X) * .5f;
        float rear = (_localWheelOffsets[2].X + _localWheelOffsets[3].X) * .5f;
        float span = front - rear;
        return span > 1e-3f ? Math.Clamp((localX - rear) / span, 0f, 1f) : .5f;
    }

    /// <summary>End of step: the damage model sees the tyre loads, then (Full) the leak rates reach the tyres.</summary>
    private void EndDamageStep(float dt)
    {
        if (_damage is null) return;
        Span<float> loads = stackalloc float[4];
        for (int wheel = 0; wheel < 4; wheel++) loads[wheel] = _wheelTelemetry[wheel].NormalLoadNewtons;
        _damage.EndStep(dt, loads, _powertrain.EngineRpm, _systems.WaterC, _systems.OilC);
        if (!_damageFull) return;
        UpdateCrushedSpheres(false);
        for (int wheel = 0; wheel < 4; wheel++)
            _tireSpatial.SetLeak(wheel, Unsafe.Add(ref Unsafe.AsRef(in _damage.State.TireLeakBarPerSecond).X, wheel));
    }

    /// <summary>Full mode: the toe and camber offsets (all four wheels) and the rack offset (front wheels, added to their angle
    /// and not to the steering wheel angle) of the previous step turn the axle of each wheel in the chassis frame.</summary>
    private void ApplyDamageGeometry(Span<WheelSteering> steering)
    {
        ref readonly DamageState damage = ref _damage!.State;
        Quaternion inverse = Quaternion.Conjugate(_orientation);
        for (int wheel = 0; wheel < 4; wheel++)
        {
            float toe = Unsafe.Add(ref Unsafe.AsRef(in damage.ToeOffsetRad).X, wheel);
            float camber = Unsafe.Add(ref Unsafe.AsRef(in damage.CamberOffsetRad).X, wheel);
            float rack = wheel < 2 ? damage.RackOffsetRad : 0f;
            if (toe == 0f && camber == 0f && rack == 0f) continue;
            float side = (wheel & 1) == 0 ? 1f : -1f;
            // Toe-in turns the left wheel to the right (negative yaw), the right wheel to the left; the rack turns both the same way.
            Vector3 axle = Vector3.Transform(steering[wheel].Axle, inverse);
            axle = Vector3.Transform(axle, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -side * camber));
            axle = Vector3.Transform(axle, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, rack - side * toe));
            Vector3 forward = Vector3.Normalize(Vector3.Cross(axle, Vector3.UnitZ));
            steering[wheel] = steering[wheel] with
            {
                Forward = Vector3.Transform(forward, _orientation), Axle = Vector3.Transform(axle, _orientation),
                Yaw = MathF.Atan2(-axle.X, axle.Y), Camber = MathF.Asin(Math.Clamp(-side * axle.Z, -1f, 1f))
            };
        }
    }

    /// <summary>Published angles of the four wheels once damaged (the rear wheels are otherwise straight).</summary>
    private void PublishDamagedAngles(Span<WheelSteering> steering)
    {
        ref readonly DamageState damage = ref _damage!.State;
        if (damage.ToeOffsetRad == Vector4.Zero && damage.CamberOffsetRad == Vector4.Zero && damage.RackOffsetRad == 0f) return;
        _wheelSteeringAngles = new(steering[0].Yaw, steering[1].Yaw, steering[2].Yaw, steering[3].Yaw);
        _wheelCamberAngles = new(steering[0].Camber, steering[1].Camber, steering[2].Camber, steering[3].Camber);
    }
}
