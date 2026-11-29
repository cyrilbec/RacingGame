using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Configuration;

public sealed class MassComponentConfiguration
{
    public string Name { get; init; } = "";
    public float MassKg { get; init; }
    public float[] PositionMeters { get; init; } = [];
    public float[] InertiaKgM2 { get; init; } = [0f, 0f, 0f];

    /// <summary>Copy with another mass, the inertia scaled in proportion and the position unchanged.</summary>
    internal MassComponentConfiguration WithMass(float massKg) => new()
    {
        Name = Name,
        MassKg = massKg,
        PositionMeters = PositionMeters,
        InertiaKgM2 = MassKg > 0f && InertiaKgM2 is { Length: 3 }
            ? InertiaKgM2.Select(value => value * massKg / MassKg).ToArray()
            : InertiaKgM2
    };

    public static (float Mass, Vector3 Center, Vector3 Inertia, Vector3 OffDiagonal) Combine(
        IReadOnlyList<MassComponentConfiguration> components)
    {
        if (components.Count == 0) throw new InvalidDataException("massComponents requires at least one component.");
        double totalMass = 0, x = 0, y = 0, z = 0;
        foreach (MassComponentConfiguration component in components)
        {
            if (component is null || string.IsNullOrWhiteSpace(component.Name) ||
                !float.IsFinite(component.MassKg) || component.MassKg <= 0f ||
                !IsFiniteVector(component.PositionMeters) || !IsFiniteVector(component.InertiaKgM2) ||
                component.InertiaKgM2.Any(value => value < 0f))
                throw new InvalidDataException("Each massComponents entry needs a name, positive mass, finite [x,y,z] and nonnegative inertia [Ix,Iy,Iz].");
            double mass = component.MassKg;
            totalMass += mass;
            x += mass * component.PositionMeters[0];
            y += mass * component.PositionMeters[1];
            z += mass * component.PositionMeters[2];
        }

        x /= totalMass;
        y /= totalMass;
        z /= totalMass;
        double xx = 0, yy = 0, zz = 0, xy = 0, xz = 0, yz = 0;
        foreach (MassComponentConfiguration component in components)
        {
            double dx = component.PositionMeters[0] - x, dy = component.PositionMeters[1] - y, dz = component.PositionMeters[2] - z;
            double mass = component.MassKg;
            xx += component.InertiaKgM2[0] + mass * (dy * dy + dz * dz);
            yy += component.InertiaKgM2[1] + mass * (dx * dx + dz * dz);
            zz += component.InertiaKgM2[2] + mass * (dx * dx + dy * dy);
            xy -= mass * dx * dy;
            xz -= mass * dx * dz;
            yz -= mass * dy * dz;
        }

        return ((float)totalMass, new((float)x, (float)y, (float)z),
            new((float)xx, (float)yy, (float)zz), new((float)xy, (float)xz, (float)yz));
    }

    internal static bool IsFiniteVector(float[]? values) => values is { Length: 3 } && values.All(float.IsFinite);
}

public sealed class ChassisCollisionSphereConfiguration
{
    public float[] CenterMeters { get; init; } = [];
    public float RadiusMeters { get; init; }
    public float Friction { get; init; } = 0.45f;
    public float Restitution { get; init; } = 0.04f;
    /// <summary>Body zone for the damage model; absent = chosen from the centre (<see cref="DamageZoneRules"/>).</summary>
    public DamageZone? DamageZone { get; init; }

    internal static ChassisCollisionSphere ToSpec(ChassisCollisionSphereConfiguration? sphere)
    {
        if (sphere is null || !MassComponentConfiguration.IsFiniteVector(sphere.CenterMeters))
            throw new InvalidDataException("Each chassisCollisionSpheres entry needs a finite centerMeters [x,y,z].");
        Vector3 center = new(sphere.CenterMeters[0], sphere.CenterMeters[1], sphere.CenterMeters[2]);
        ChassisCollisionSphere spec = new(center, sphere.RadiusMeters, sphere.Friction, sphere.Restitution,
            sphere.DamageZone ?? DamageZoneRules.FromCenter(center));
        if (!spec.IsValid) throw new InvalidDataException("Invalid chassisCollisionSpheres radius, friction or restitution.");
        return spec;
    }
}

public sealed class ChassisGroundProbesConfiguration
{
    public float[][] PointsMeters { get; init; } = [];
    public float Friction { get; init; } = 0.45f;
    public float Restitution { get; init; } = 0.04f;

    internal ChassisGroundProbes ToSpec()
    {
        if (PointsMeters is null || PointsMeters.Any(point => !MassComponentConfiguration.IsFiniteVector(point)))
            throw new InvalidDataException("Each chassisGroundProbes.pointsMeters entry needs a finite [x,y,z].");
        ChassisGroundProbes spec = new(PointsMeters.Select(point => new Vector3(point[0], point[1], point[2])).ToArray(),
            Friction, Restitution);
        if (!spec.IsValid)
            throw new InvalidDataException($"chassisGroundProbes needs 1 to {ChassisGroundProbes.MaxPoints} points, " +
                "a nonnegative friction and a restitution in [0,1].");
        return spec;
    }
}
