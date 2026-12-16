using System.Reflection;
using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Harness;

/// <summary>Champs de vitesse du simulateur posés par réflexion, partagés par l'outil <c>--chassis</c> et les contrôles de contact.</summary>
public static class ChassisContactFields
{
    public static readonly FieldInfo LinearVelocity = VelocityField("_velocity");
    public static readonly FieldInfo AngularVelocity = VelocityField("_angularVelocity");
    private static FieldInfo VelocityField(string name) =>
        typeof(VehicleSimulator).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    /// <summary>Donne au véhicule une vitesse de caisse et des roues libres le long de <paramref name="forward"/>.</summary>
    public static void Launch(VehicleSimulator solver, VehicleSpecs specs, Vector3 velocity, Vector3 forward)
    {
        LinearVelocity.SetValue(solver, velocity);
        float[] wheels = (float[])typeof(VehicleSimulator).GetField("_wheelAngularSpeed", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(solver)!;
        Array.Fill(wheels, Vector3.Dot(velocity, forward) / specs.WheelRadiusMeters);
    }
}
