using System.Numerics;

namespace RacingGame.Physics.Contracts;

internal readonly record struct SprungChassis(float MassKg, Vector3 CenterOffset, ChassisInertia Inertia, ChassisInertia InverseInertia)
{
    public static bool TryCreate(in VehicleSpecs specs, out SprungChassis chassis)
    {
        chassis = default;
        float mass = specs.MassKg;
        Vector3 diagonal = specs.InertiaTensorKgM2;
        Vector3 offDiagonal = specs.InertiaOffDiagonalKgM2;
        Vector3 firstMoment = Vector3.Zero;
        if (specs.FrontUnsprungWheel is { } front && specs.RearUnsprungWheel is { } rear)
        {
            if (2f * front.MassKg >= mass * specs.FrontWeightDistribution ||
                2f * rear.MassKg >= mass * (1f - specs.FrontWeightDistribution)) return false;

            for (int wheel = 0; wheel < 4; wheel++)
            {
                float wheelMass = wheel < 2 ? front.MassKg : rear.MassKg;
                Vector3 offset = specs.GetWheelOffset(wheel);
                mass -= wheelMass;
                firstMoment -= wheelMass * offset;
                SubtractPointInertia(ref diagonal, ref offDiagonal, offset, wheelMass);
            }
        }

        if (!(mass > 0f)) return false;
        Vector3 centerOffset = firstMoment / mass;
        SubtractPointInertia(ref diagonal, ref offDiagonal, centerOffset, mass);
        ChassisInertia inertia = new(diagonal, offDiagonal);
        if (!inertia.TryInvert(out ChassisInertia inverse)) return false;
        chassis = new SprungChassis(mass, centerOffset, inertia, inverse);
        return true;
    }

    private static void SubtractPointInertia(ref Vector3 diagonal, ref Vector3 offDiagonal, Vector3 offset, float mass)
    {
        Vector3 square = offset * offset;
        diagonal -= mass * new Vector3(square.Y + square.Z, square.X + square.Z, square.X + square.Y);
        offDiagonal += mass * new Vector3(offset.X * offset.Y, offset.X * offset.Z, offset.Y * offset.Z);
    }
}
