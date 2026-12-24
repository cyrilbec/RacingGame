using System.Numerics;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Race.Server;

/// <summary>
/// Capacité de conduite d'un véhicule sur asphalte sec, mesurée sur le solveur (accélération et freinage par vitesse, adhérence latérale, vitesse maximale). Même mesure que
/// <c>CalibrationEnvelope.MeasureEnvelope</c> du harnais de test, sans eau, que le serveur ne peut pas référencer ; l'IA n'en tire que
/// <see cref="DriverCapability"/>. Quelques secondes de calcul, une fois par véhicule.
/// </summary>
public static class DriverCapabilityProbe
{
    private const int Hz = 400;
    private const float Dt = 1f / Hz;
    private const float G = 9.80665f;
    private const int SettleTicks = Hz; // la mise en vitesse finit parfois au rupteur : une seconde pour se poser sur le cercle
    private const float BinMps = DriverCapability.BinMps;

    public static DriverCapability Measure(in VehicleSpecs source)
    {
        VehicleSpecs specs = source;
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        const int bins = 50;
        float[] accel = new float[bins], decel = new float[bins];
        int[] accelCount = new int[bins], decelCount = new int[bins];

        VehicleSimulator sim = NewSimulator(specs);
        StraightDriver driver = new(sim, specs);
        float previous = 0, t = 0, stable = 0;
        while (t < 120f && stable < 2f)
        {
            driver.Step(1f, 0f);
            t += Dt;
            float v = sim.ReadSnapshot().LinearVelocityMps.Length();
            int bin = Math.Min(bins - 1, (int)(v / BinMps));
            accel[bin] += (v - previous) / Dt;
            accelCount[bin]++;
            stable = (v - previous) / Dt < .05f && v > 20f ? stable + Dt : 0;
            previous = v;
        }
        float maxSpeed = previous;
        for (int i = 0; i < 2 * Hz; i++) driver.Step(0f, 1f, neutral: true);
        // Reprise à pleine vitesse, pédale à fond : l'ABS tient les roues au pic de glissement.
        VehicleSimulator brakeSim = NewSimulator(specs);
        StraightDriver braking = new(brakeSim, specs);
        braking.ReachSpeed(maxSpeed - 1f, 120f);
        previous = brakeSim.ReadSnapshot().LinearVelocityMps.Length();
        for (int i = 0; i < 20 * Hz && previous > 2f; i++)
        {
            braking.Step(0f, 1f, neutral: true);
            float v = brakeSim.ReadSnapshot().LinearVelocityMps.Length();
            int bin = Math.Min(bins - 1, (int)(v / BinMps));
            decel[bin] += (previous - v) / Dt;
            decelCount[bin]++;
            previous = v;
        }
        Fill(accel, accelCount);
        Fill(decel, decelCount);
        (float g40, float v40) = Circle(specs, 40f, 17f);
        (float g160, float v160) = Circle(specs, 160f, 38f);
        float perSpeedSq = (g160 - g40) / (v160 * v160 - v40 * v40);
        return new DriverCapability(accel, decel, g40 - perSpeedSq * v40 * v40, perSpeedSq, maxSpeed);
    }

    private static void Fill(float[] values, int[] counts)
    {
        int last = -1;
        for (int i = 0; i < values.Length; i++)
        {
            if (counts[i] > 0) { values[i] /= counts[i]; last = i; }
            else values[i] = last >= 0 ? values[last] : float.NaN;
        }
        int first = Array.FindIndex(counts, c => c > 0);
        for (int i = 0; i < first; i++) values[i] = values[first];
        for (int i = 0; i < values.Length; i++) values[i] = MathF.Max(values[i], .05f);
    }

    private static VehicleSimulator NewSimulator(VehicleSpecs specs)
    {
        FlatRoad road = new();
        VehicleSimulator sim = new();
        sim.SetVehicleSpecs(in specs);
        sim.SetTrackQuery(road);
        sim.ResetVehicle(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - 0.03f), Quaternion.Identity);
        sim.SetDriverInputs(new DriverInputs { RequestedGear = 0 });
        for (int i = 0; i < 2 * Hz; i++) sim.Step(Dt);
        return sim;
    }

    // Rampe lente de vitesse sur un cercle : l'accélération latérale la plus haute tenue sur le rayon. Chaque rampe se fait à rapport
    // fixe : un passage à la limite d'adhérence ferait partir l'arrière et la mesure dépendrait de son instant. Au rupteur, la rampe
    // recommence du début au rapport suivant ; la meilleure valeur est gardée.
    private static (float G, float Speed) Circle(VehicleSpecs specs, float radius, float startSpeed)
    {
        (float G, float Speed) best = default;
        for (int gear = 0; ;)
        {
            (float g, float speed, gear) = CircleInGear(specs, radius, startSpeed, gear);
            if (g > best.G) best = (g, speed);
            if (gear == 0) return best;
        }
    }

    // Rampe à rapport fixe (0 : celui de la mise en vitesse) ; rend aussi le rapport à essayer ensuite, 0 si la limite d'adhérence est atteinte.
    private static (float G, float Speed, int NextGear) CircleInGear(VehicleSpecs specs, float radius, float startSpeed, int gear)
    {
        VehicleSimulator sim = NewSimulator(specs);
        StraightDriver straight = new(sim, specs);
        straight.ReachSpeed(startSpeed);
        VehicleRenderSnapshot state = sim.ReadSnapshot();
        Vector2 centre = new(state.PositionMeters.X, state.PositionMeters.Y + radius);
        float peakG = 0, peakSpeed = 0, integral = 0;
        if (gear == 0) gear = straight.Gear;
        for (int tick = 0; tick < 120 * Hz; tick++)
        {
            Vector2 radial = new(state.PositionMeters.X - centre.X, state.PositionMeters.Y - centre.Y);
            float error = radial.Length() - radius;
            if (MathF.Abs(error) > Math.Max(3f, radius * .06f)) break;
            float speed = state.LinearVelocityMps.Length();
            float target = startSpeed + tick * Dt * .25f;
            Vector3 heading = Vector3.Transform(Vector3.UnitX, state.Orientation);
            float yaw = MathF.Atan2(heading.Y, heading.X);
            float tangent = MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f;
            float desired = tangent + MathF.Atan(error / (6f + radius * .08f));
            float headingError = MathF.IEEERemainder(desired - yaw, MathF.Tau);
            integral = Math.Clamp(integral + error * Dt, -20f, 20f);
            float steer = MathF.Atan(specs.WheelbaseMeters / radius) + headingError * .8f + .004f * integral;
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = gear, SteeringWheelAngleRad = steer * specs.SteeringRatio,
                Throttle = Math.Clamp(.3f + .35f * (target - speed), 0f, 1f),
                Brake = Math.Clamp((speed - target - 1f) * .15f, 0f, .4f),
            });
            sim.Step(Dt);
            state = sim.ReadSnapshot();
            if (tick > SettleTicks && gear < specs.ForwardGearRatios!.Length && state.EngineRpm > specs.EngineRedlineRpm * .95f) return (peakG, peakSpeed, gear + 1);
            if (MathF.Abs(error) < radius * .03f && tick % 40 == 0)
            {
                float g = speed * speed / radial.Length() / G;
                if (g > peakG) (peakG, peakSpeed) = (g, speed);
            }
        }
        return (peakG, peakSpeed, 0);
    }

    private sealed class FlatRoad : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample
            {
                HeightMeters = 0f, Normal = Vector3.UnitZ, MaterialId = SurfaceMaterialId.Dirt,
                GripScale = 1f, Surface = SurfaceType.TarmacDry, WaterDepthMeters = 0f
            };
            return true;
        }
    }

    // Pilote en ligne droite : tient le cap, change de rapport à la limite du régime.
    private sealed class StraightDriver(VehicleSimulator sim, VehicleSpecs specs)
    {
        public int Gear = 1;
        private float _cooldown;

        public void Step(float throttle, float brake, bool neutral = false)
        {
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            Vector3 heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
            float yawError = -MathF.Atan2(heading.Y, heading.X);
            float lateral = -s.PositionMeters.Y;
            float steer = .8f * yawError + .02f * lateral;
            _cooldown = MathF.Max(0, _cooldown - Dt);
            int maxGear = specs.ForwardGearRatios!.Length;
            if (_cooldown <= 0 && !neutral)
            {
                if (Gear < maxGear && s.EngineRpm > specs.EngineRedlineRpm * .97f) { Gear++; _cooldown = .3f; }
                else if (Gear > 1 && s.EngineRpm < specs.EngineRedlineRpm * .56f) { Gear--; _cooldown = .3f; }
            }
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = neutral ? 0 : Gear, Throttle = throttle, Brake = brake,
                SteeringWheelAngleRad = steer * specs.SteeringRatio,
            });
            sim.Step(Dt);
        }

        public void ReachSpeed(float speed, float maxSeconds = 60f)
        {
            for (int i = 0; i < maxSeconds * Hz; i++)
            {
                if (sim.ReadSnapshot().LinearVelocityMps.Length() >= speed) return;
                Step(1f, 0f);
            }
        }
    }
}
