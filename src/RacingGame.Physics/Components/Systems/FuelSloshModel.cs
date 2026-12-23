using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;

namespace RacingGame.Physics.Components.Systems;

/// <summary>
/// Sloshing of the fuel: a damped mobile mass in the tank, longitudinal and lateral (see <see cref="FuelSloshSpecs"/>). The chassis already
/// carries the whole fuel at the tank centre; this model adds what the mobile part changes. In the body axes, with m the mobile mass, s its
/// offset from the tank centre and f the specific force of the tank point (acceleration minus gravity):
/// <c>s'' = -f - ω² s - 2 ζ ω s'</c> (horizontal), the reaction on the chassis is <c>-m s''</c> at the point, and the offset moves the weight:
/// <c>-m s × f</c>. The impulse of the reaction is the exact change of momentum of the mobile mass (also at the wall, where the speed is
/// cancelled), so the momentum of chassis and fuel is conserved; a steady acceleration gives no reaction, only the offset of the weight.
/// </summary>
internal sealed class FuelSloshModel
{
    private Vector2 _offset, _speed;
    private Vector3 _specificForce;

    public Vector2 OffsetMeters => _offset;

    /// <summary>Mobile mass at a fuel level (kg): none when the tank is full or empty, largest at half level.</summary>
    public static float MobileMassKg(FuelSloshSpecs spec, float capacityKg, float fuelKg)
    {
        float filling = capacityKg > 0f ? Math.Clamp(fuelKg / capacityKg, 0f, 1f) : 0f;
        return 2f * filling * (1f - filling) * spec.MobileFractionAtHalf * capacityKg;
    }

    public void Reset()
    {
        _offset = _speed = default;
        _specificForce = default;
    }

    internal void Save(ref StateWriter w)
    {
        w.Write(_offset.X); w.Write(_offset.Y); w.Write(_speed.X); w.Write(_speed.Y);
        w.Write(_specificForce);
    }

    internal void Load(ref StateReader r)
    {
        _offset = new(r.ReadSingle(), r.ReadSingle());
        _speed = new(r.ReadSingle(), r.ReadSingle());
        _specificForce = r.ReadVector3();
    }

    /// <summary>Specific force of the tank point at the end of a step, from the acceleration of the body (all in body axes).</summary>
    public void Observe(Vector3 acceleration, Vector3 angularVelocity, Vector3 angularAcceleration, Vector3 up, Vector3 tankArm, float gravity)
    {
        Vector3 tank = acceleration + Vector3.Cross(angularAcceleration, tankArm) +
            Vector3.Cross(angularVelocity, Vector3.Cross(angularVelocity, tankArm));
        _specificForce = tank + up * gravity;
    }

    /// <summary>One step: force (N) and moment (N·m, about the centre of mass) added to the chassis, in body axes.</summary>
    public void Step(FuelSloshSpecs spec, float capacityKg, float appliedFuelKg, Vector3 tankArm, float dt, out Vector3 force, out Vector3 moment)
    {
        float mass = MobileMassKg(spec, capacityKg, appliedFuelKg);
        if (!(mass > 0f))
        {
            _offset = _speed = default;
            force = moment = Vector3.Zero;
            return;
        }
        float zeta = spec.DampingRatio;
        float height = Math.Clamp(appliedFuelKg / capacityKg, 0f, 1f) * spec.HeightMeters;
        float omegaX = Omega(spec.LengthMeters, height), omegaY = Omega(spec.WidthMeters, height);
        Vector2 previousSpeed = _speed;
        _speed = new(Advance(ref _offset.X, _speed.X, -_specificForce.X, omegaX, zeta, spec.LengthMeters * FuelSloshSpecs.TravelFraction, dt),
            Advance(ref _offset.Y, _speed.Y, -_specificForce.Y, omegaY, zeta, spec.WidthMeters * FuelSloshSpecs.TravelFraction, dt));
        Vector2 acceleration = (_speed - previousSpeed) / dt;
        force = new Vector3(-mass * acceleration.X, -mass * acceleration.Y, 0f);
        Vector3 offset = new(_offset.X, _offset.Y, 0f);
        moment = Vector3.Cross(tankArm + offset, force) - mass * Vector3.Cross(offset, _specificForce);
    }

    // Semi-implicit step with implicit damping (stable at any rate for these frequencies); the wall cancels the outward speed.
    private static float Advance(ref float offset, float speed, float drive, float omega, float zeta, float limit, float dt)
    {
        speed = (speed + dt * (drive - omega * omega * offset)) / (1f + 2f * zeta * omega * dt);
        offset += speed * dt;
        if (MathF.Abs(offset) > limit)
        {
            if (offset * speed > 0f) speed = 0f;
            offset = MathF.CopySign(limit, offset);
        }
        return speed;
    }

    private const float Gravity = 9.80665f;

    private static float Omega(float length, float height) =>
        MathF.Sqrt(MathF.PI * Gravity / length * MathF.Tanh(MathF.PI * height / length));
}
