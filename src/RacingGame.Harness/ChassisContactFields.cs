using System.Reflection;
using RacingGame.Physics;

namespace RacingGame.Harness;

/// <summary>Champs de vitesse du simulateur posés par réflexion, partagés par l'outil <c>--chassis</c> et les contrôles de contact.</summary>
public static class ChassisContactFields
{
    public static readonly FieldInfo LinearVelocity = VelocityField("_velocity");
    public static readonly FieldInfo AngularVelocity = VelocityField("_angularVelocity");
    private static FieldInfo VelocityField(string name) =>
        typeof(VehicleSimulator).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
}
