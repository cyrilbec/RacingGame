using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Résistance au roulement et rayon de roulement effectif du pneu à brosses. Véhicule de test sans aérodynamique (comme
/// <c>AeroWakeScenarios.TestCar</c>), point mort, bitume sec plat : la roue libre ne subit que la résistance au roulement.
/// </summary>
internal static class RollingScenarios
{
    private const float Dt = .001f;

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_wheelAngularSpeed")]
    private static extern ref float[] Wheels(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_wheelTelemetry")]
    private static extern ref WheelTelemetry[] Telemetry(VehicleSimulator simulator);

    private static (VehicleSimulator Car, VehicleSpecs Specs) Seeded(VehicleSpecs source, float speed)
    {
        VehicleSpecs specs = AeroWakeScenarios.TestCar(source, 0f);
        VehicleSimulator car = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        AeroScenarios.Seed(car, specs, AeroScenarios.Spawn(specs), new Vector3(speed, 0, 0));
        return (car, specs);
    }

    /// <summary>Roue libre au point mort à 20 m/s : la décélération vaut Crr·g (le couple de résistance au roulement s'applique à la roue, la brosse le transmet au sol).</summary>
    public static void FreeRollDeceleration(VehicleSpecs source)
    {
        const float speed = 20f;
        (VehicleSimulator car, VehicleSpecs specs) = Seeded(source, speed);
        for (int i = 0; i < 1000; i++) car.Step(Dt, default); // 1 s : la roue atteint son régime de roulement libre
        float start = AeroScenarios.Velocity(car).X;
        for (int i = 0; i < 2000; i++) car.Step(Dt, default);
        float decel = (start - AeroScenarios.Velocity(car).X) / 2f, expected = specs.TarmacDryProfile.RollingResistance * 9.80665f;
        Console.WriteLine($"  roue libre : décélération {decel:F4} m/s² pour Crr·g = {expected:F4} m/s²");
        if (!(MathF.Abs(decel - expected) <= .05f * expected))
            throw new InvalidOperationException($"décélération en roue libre {decel:F4} m/s², attendu Crr·g = {expected:F4} m/s² à 5 %");
    }

    /// <summary>Roulement libre à 30 m/s : la vitesse de bande vaut V, donc ω = V / r_e avec r_e = R − δ/3 (rayon effectif), et non V / (R − δ).</summary>
    public static void EffectiveRollingRadius(VehicleSpecs source)
    {
        const float speed = 30f;
        (VehicleSimulator car, VehicleSpecs specs) = Seeded(source, speed);
        for (int i = 0; i < 1500; i++) car.Step(Dt, default);
        float v = AeroScenarios.Velocity(car).X;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            float radius = specs.WheelRadius(wheel < 2), deflection = Telemetry(car)[wheel].TireDeflectionMeters;
            float expected = v / (radius - deflection / 3f), actual = Wheels(car)[wheel];
            if (!(MathF.Abs(actual - expected) <= .004f * expected))
                throw new InvalidOperationException($"roue {wheel} : ω = {actual:F3} rad/s, attendu V / r_e = {expected:F3} rad/s à 0,4 % (V = {v:F2} m/s, δ = {deflection * 1000f:F1} mm)");
        }
    }
}
