using System.Numerics;

namespace RacingGame.Physics.Contracts;

/// <summary>
/// Dry (fuel-free, driver included) mass properties and fuel tank, in the frame of <c>massComponents</c>
/// (X forward from the axle midpoint, Y left, Z height above the ground).
/// </summary>
public readonly record struct FuelTankSpecs(
    float DryMassKg, Vector3 DryCenterMeters, Vector3 DryInertiaKgM2, Vector3 DryInertiaOffDiagonalKgM2,
    Vector3 TankCenterMeters, Vector3 TankInertiaPerKgKgM2)
{
    /// <summary>Mass properties with <paramref name="fuelKg"/> in the tank (parallel-axis theorem, same sign convention as the manifest loader).</summary>
    public MassProperties At(float fuelKg)
    {
        if (!(fuelKg > 1e-4f))
            return new(DryMassKg, DryCenterMeters, DryInertiaKgM2, DryInertiaOffDiagonalKgM2);

        double dry = DryMassKg, fuel = fuelKg, total = dry + fuel;
        double cx = (dry * DryCenterMeters.X + fuel * TankCenterMeters.X) / total;
        double cy = (dry * DryCenterMeters.Y + fuel * TankCenterMeters.Y) / total;
        double cz = (dry * DryCenterMeters.Z + fuel * TankCenterMeters.Z) / total;

        double xx = DryInertiaKgM2.X + fuel * TankInertiaPerKgKgM2.X;
        double yy = DryInertiaKgM2.Y + fuel * TankInertiaPerKgKgM2.Y;
        double zz = DryInertiaKgM2.Z + fuel * TankInertiaPerKgKgM2.Z;
        double xy = DryInertiaOffDiagonalKgM2.X, xz = DryInertiaOffDiagonalKgM2.Y, yz = DryInertiaOffDiagonalKgM2.Z;
        Accumulate(dry, DryCenterMeters);
        Accumulate(fuel, TankCenterMeters);
        return new((float)total, new((float)cx, (float)cy, (float)cz),
            new((float)xx, (float)yy, (float)zz), new((float)xy, (float)xz, (float)yz));

        void Accumulate(double mass, Vector3 position)
        {
            double dx = position.X - cx, dy = position.Y - cy, dz = position.Z - cz;
            xx += mass * (dy * dy + dz * dz);
            yy += mass * (dx * dx + dz * dz);
            zz += mass * (dx * dx + dy * dy);
            xy -= mass * dx * dy;
            xz -= mass * dx * dz;
            yz -= mass * dy * dz;
        }
    }
}

public readonly record struct MassProperties(float MassKg, Vector3 CenterMeters, Vector3 InertiaKgM2, Vector3 InertiaOffDiagonalKgM2);
