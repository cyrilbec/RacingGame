using RacingGame.Physics;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

/// <summary>Départ lancé sur sol plat (pilote de test à cap proportionnel), partagé par les contrôles des aides et les rapports hors piste.</summary>
public static class RollingStart
{
    public static VehicleSimulator Spawn(VehicleSpecs specs, SurfaceType surface, int hz)
    {
        VehicleSimulator sim = new();
        sim.SetVehicleSpecs(in specs);
        sim.SetTrackQuery(new FlatTrack(surface));
        sim.ResetVehicle(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - 0.03f), Quaternion.Identity);
        sim.SetDriverInputs(new DriverInputs { RequestedGear = 0 });
        for (int i = 0; i < 2 * hz; i++) sim.Step(1f / hz);
        return sim;
    }

    /// <param name="limitWheelspin">Pilote qui dose le gaz (0,35 au-delà de 15 % de glissement arrière, au-dessus de 5 m/s) et ne monte pas de rapport en
    /// patinage : sans lui, la réaction du vilebrequin au rupteur (−I_e·α_e) fait partir l'IndyCar en tête-à-queue pendant la montée en vitesse.</param>
    public static void Drive(VehicleSimulator sim, VehicleSpecs specs, float speed, int hz, bool limitWheelspin = false)
    {
        float dt = 1f / hz, cooldown = 0f;
        int gear = 1, maxGear = specs.ForwardGearRatios!.Length;
        for (int i = 0; i < 60 * hz; i++)
        {
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            if (s.LinearVelocityMps.Length() >= speed + .5f) return;
            Vector3 heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
            float steer = .8f * -MathF.Atan2(heading.Y, heading.X) + .02f * -s.PositionMeters.Y;
            cooldown = MathF.Max(0f, cooldown - dt);
            bool spinning = false;
            if (limitWheelspin)
            {
                PhysicsTelemetry telemetry = sim.ReadTelemetry();
                spinning = s.LinearVelocityMps.Length() > 5f &&
                    MathF.Max(telemetry.RearLeft.LongitudinalSlipRatio, telemetry.RearRight.LongitudinalSlipRatio) > .15f;
            }
            if (cooldown <= 0f)
            {
                if (gear < maxGear && s.EngineRpm > specs.EngineRedlineRpm * .97f && !spinning) { gear++; cooldown = .3f; }
                else if (gear > 1 && s.EngineRpm < specs.EngineRedlineRpm * .56f) { gear--; cooldown = .3f; }
            }
            sim.SetDriverInputs(new DriverInputs { RequestedGear = gear, Throttle = spinning ? .35f : 1f, SteeringWheelAngleRad = steer * specs.SteeringRatio });
            sim.Step(dt);
        }
        throw new InvalidOperationException("vitesse de départ non atteinte");
    }
}
