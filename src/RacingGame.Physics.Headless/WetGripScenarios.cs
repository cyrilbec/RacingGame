using System.Globalization;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Systems;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;

namespace RacingGame.Physics.Headless;

/// <summary>Continuous wet grip, aquaplaning wheel by wheel and the wheel pass into the water, on a flat synthetic road.</summary>
internal static class WetGripScenarios
{
    private const float Dt = 1f / 400f, RoadLength = 4000f, RoadStart = -500f, Kph = 1f / 3.6f;
    private const int Hz = 400;
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    public static void Verify(VehicleSpecs specs)
    {
        Formula();
        DryEquivalence(specs);
        Braking(specs);
        Cornering(specs);
        Lift(specs);
        FrontAligning(specs);
        WheelPass(specs);
        OffRoad(specs);
        Allocation(specs);
    }

    private static RoadAlignment Road() => new(
        [new RoadFrame(0, new Vector3(RoadStart, 0, 0), Vector2.UnitX, 0, 0), new RoadFrame(RoadLength, new Vector3(RoadStart + RoadLength, 0, 0), Vector2.UnitX, 0, 0)], []);

    /// <summary>Settings of the tests with an imposed depth: nothing dries it and no tyre wipes it.</summary>
    private static TrackWaterSettings Frozen => new() { WheelClearFraction = 0f, EvaporationMmPerHourAt20C = 0f, PublishIntervalSeconds = 10f };

    private static TrackWaterState Water(WeatherTimeline weather, TrackWaterSettings settings, float crossSlope = 0f)
        => new(Road(), TrackDrainageMap.Uniform(TrackDrainageMap.CreateLayout(RoadLength, 12f), crossSlope), settings, weather);

    private static VehicleSimulator Sim(VehicleSpecs specs, SurfaceType surface, TrackWaterState? water, float y = 0f)
    {
        VehicleSimulator sim = new(new SimulationSetup(specs, new AsphaltTrack(surface), Water: water));
        sim.Reset(new VehicleSpawn(new Vector3(0, y, specs.CenterOfMassHeightMeters - .05f), Quaternion.Identity));
        for (int i = 0; i < Hz; i++) sim.Step(Dt);
        return sim;
    }

    private static void Formula()
    {
        // Slick at 1.95 bar.
        float deep95 = Aquaplaning.Lift(.003f, 195f, 95 * Kph, 0f, 1f), deep65 = Aquaplaning.Lift(.003f, 195f, 65 * Kph, 0f, 1f);
        float thin110 = Aquaplaning.Lift(.0005f, 195f, 110 * Kph, 0f, 1f), thin150 = Aquaplaning.Lift(.0005f, 195f, 150 * Kph, 0f, 1f);
        float grooved = Aquaplaning.Lift(.003f, 195f, 95 * Kph, .0012f, 1f);
        Console.WriteLine(string.Create(C, $"  aquaplanage (slick, 1,95 bar) : 3 mm {deep65:F2} à 65 km/h, {deep95:F2} à 95 km/h ; 0,5 mm {thin110:F2} à 110 km/h, {thin150:F2} à 150 km/h ; sculptures 1,2 mm à 3 mm : {grooved:F2}"));
        Require(deep95 >= .5f && deep65 <= .1f, $"3 mm : λ {deep95:F2} à 95 km/h (>= 0,5) et {deep65:F2} à 65 km/h (<= 0,1)");
        Require(thin110 < .1f, $"0,5 mm : λ {thin110:F2} à 110 km/h (< 0,1)");
        Require(grooved < deep95 && Aquaplaning.Lift(0f, 195f, 80f, 0f, 1f) == 0f, "les sculptures retardent l'aquaplanage ; sans eau, aucun");
        float previous = -1f;
        for (float kph = 40f; kph <= 200f; kph += 5f)
        {
            float lift = Aquaplaning.Lift(.002f, 195f, kph * Kph, 0f, 1f);
            Require(lift >= previous && lift is >= 0f and <= 1f, "λ croissant avec la vitesse et borné");
            previous = lift;
        }
    }

    /// <summary>No depth: the solver with a water state keeps the state of the solver without one, step for step.</summary>
    private static void DryEquivalence(VehicleSpecs specs)
    {
        VehicleSimulator plain = Sim(specs, SurfaceType.TarmacDry, null), wet = Sim(specs, SurfaceType.TarmacDry, Water(WeatherTimeline.Dry, Frozen));
        DriverInputs inputs = new() { RequestedGear = 2, Throttle = .6f, SteeringWheelAngleRad = .1f };
        for (int i = 0; i < 2000; i++)
            Require(plain.Step(Dt, inputs).State == wet.Step(Dt, inputs).State, $"sans eau, état différent au pas {i}");
        Console.WriteLine("  eau nulle : état du solveur identique à celui sans état d'eau sur 5 s");
    }

    private static void Braking(VehicleSpecs specs)
    {
        float[] depths = [0f, .00005f, .0003f, .001f], distances = new float[depths.Length];
        for (int k = 0; k < depths.Length; k++)
        {
            TrackWaterState water = Water(WeatherTimeline.Dry, Frozen);
            VehicleSimulator sim = Sim(specs, SurfaceType.TarmacDry, water);
            AbsModulatorScenarios.Drive(sim, specs, 200 * Kph, Hz);
            water.Fill(depths[k]);
            float x0 = sim.ReadSnapshot().PositionMeters.X;
            bool stopped = false;
            for (int i = 0; i < 60 * Hz && !stopped; i++)
            {
                sim.SetDriverInputs(new DriverInputs { RequestedGear = 0, Brake = 1f });
                sim.Step(Dt);
                VehicleRenderSnapshot s = sim.ReadSnapshot();
                if (s.LinearVelocityMps.Length() <= 50 * Kph) { distances[k] = s.PositionMeters.X - x0; stopped = true; }
            }
            Require(stopped, $"freinage à {depths[k] * 1000f:F2} mm : vitesse de fin non atteinte");
        }
        Console.WriteLine(string.Create(C, $"  freinage 200-50 km/h avec ABS : 0 mm {distances[0]:F1} m, 0,05 mm {distances[1]:F1} m, 0,3 mm {distances[2]:F1} m, 1 mm {distances[3]:F1} m"));
        Require(distances[0] < distances[1] && distances[1] < distances[2] && distances[2] < distances[3], "la distance de freinage croît strictement avec la hauteur d'eau");
    }

    private static void Cornering(VehicleSpecs specs)
    {
        TrackWaterState water = Water(WeatherTimeline.Dry, Frozen);
        water.Fill(.002f);
        float reference = LateralPeak(specs, SurfaceType.TarmacWet, null), measured = LateralPeak(specs, SurfaceType.TarmacDry, water);
        Console.WriteLine(string.Create(C, $"  virage R 30 m : TarmacWet {reference:F3} g, 2 mm d'eau {measured:F3} g ({measured / reference - 1f:+0.0%;-0.0%;0.0%})"));
        Require(MathF.Abs(measured / reference - 1f) <= .03f, $"2 mm : accélération latérale {measured:F3} g contre {reference:F3} g sur TarmacWet (± 3 %)");
    }

    private static float LateralPeak(VehicleSpecs specs, SurfaceType surface, TrackWaterState? water)
    {
        const float radius = 30f;
        VehicleSimulator sim = Sim(specs, surface, water);
        sim.SetDriverInputs(new DriverInputs { RequestedGear = 2, Throttle = 1 });
        for (int i = 0; i < 5600 && sim.ReadSnapshot().LinearVelocityMps.X < 9f; i++) sim.Step(Dt);
        VehicleRenderSnapshot snapshot = sim.ReadSnapshot();
        Vector2 center = new(snapshot.PositionMeters.X, snapshot.PositionMeters.Y + radius);
        float peak = 0f;
        for (int tick = 0; tick < 16000; tick++)
        {
            Vector2 radial = new(snapshot.PositionMeters.X - center.X, snapshot.PositionMeters.Y - center.Y);
            if (MathF.Abs(radial.Length() - radius) > 12f) break;
            float speed = snapshot.LinearVelocityMps.Length(), target = 9f + tick * Dt * .5f;
            Vector3 heading = Vector3.Transform(Vector3.UnitX, snapshot.Orientation);
            float error = MathF.IEEERemainder(MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f + MathF.Atan((radial.Length() - radius) / 15f) - MathF.Atan2(heading.Y, heading.X), MathF.Tau);
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = speed < 17f ? 2 : 3, SteeringWheelAngleRad = (MathF.Atan(specs.WheelbaseMeters / radius) + error * .8f) * specs.SteeringRatio,
                Throttle = Math.Clamp(.25f + .3f * (target - speed), 0, 1), Brake = Math.Clamp((speed - target - 1) * .2f, 0, .5f)
            });
            sim.Step(Dt);
            snapshot = sim.ReadSnapshot();
            Vector3 lateral = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, snapshot.LinearVelocityMps));
            peak = MathF.Max(peak, MathF.Abs(Vector3.Dot(sim.ReadTelemetry().TotalForceNewtons, lateral)) / (specs.MassKg * 9.80665f));
        }
        return peak;
    }

    /// <summary>Holds a speed on the lane at <paramref name="lane"/> metres from the axis for <paramref name="seconds"/>; calls <paramref name="sample"/> each step after <paramref name="settle"/>.</summary>
    private static void Cruise(VehicleSimulator sim, VehicleSpecs specs, float speed, float seconds, float settle, Action<PhysicsTelemetry>? sample, float lane = 0f, float steerBias = 0f)
    {
        int steps = (int)(seconds * Hz), settleSteps = (int)(settle * Hz);
        for (int i = 0; i < steps; i++)
        {
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            Vector3 heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
            float steer = steerBias != 0f ? steerBias : .8f * -MathF.Atan2(heading.Y, heading.X) + .02f * -(s.PositionMeters.Y - lane);
            float v = s.LinearVelocityMps.Length();
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = v < 30f ? 3 : v < 40f ? 4 : 5, SteeringWheelAngleRad = steer * specs.SteeringRatio,
                Throttle = Math.Clamp(.35f + .15f * (speed - v), 0f, 1f), Brake = Math.Clamp(.1f * (v - speed - 1f), 0f, 1f)
            });
            sim.Step(Dt);
            if (i >= settleSteps) sample?.Invoke(sim.ReadTelemetry());
        }
    }

    /// <summary>Mean lift of the front wheels at a speed, over a thin or deep film imposed after a dry start.</summary>
    private static (float Lift, float Pressure) MeasureLift(VehicleSpecs specs, float depth, float speed)
    {
        TrackWaterState water = Water(WeatherTimeline.Dry, Frozen);
        VehicleSimulator sim = Sim(specs, SurfaceType.TarmacDry, water);
        AbsModulatorScenarios.Drive(sim, specs, speed, Hz);
        water.Fill(depth);
        float sum = 0f; int count = 0;
        Cruise(sim, specs, speed, .5f, .2f, t => { sum += .5f * (t.FrontLeft.AquaplaningLift01 + t.FrontRight.AquaplaningLift01); count++; });
        return (sum / count, sim.ReadSnapshot().TirePressureBar.X);
    }

    private static void Lift(VehicleSpecs specs)
    {
        (float deep65, float p65) = MeasureLift(specs, .003f, 65 * Kph);
        (float deep95, float p95) = MeasureLift(specs, .003f, 95 * Kph);
        (float thin105, _) = MeasureLift(specs, .0005f, 105 * Kph);
        Console.WriteLine(string.Create(C, $"  solveur, slick : 3 mm λ {deep65:F2} à 65 km/h ({p65:F2} bar), {deep95:F2} à 95 km/h ({p95:F2} bar) ; 0,5 mm λ {thin105:F2} à 105 km/h"));
        // Depuis le bloc thermique (plan 98) le pneu mesuré est à 1,45 bar (froid, pas 1,95) : l'aquaplanage démarre plus tôt, λ vaut 0,31 à 65 km/h.
        Require(deep95 >= .5f && deep65 <= .4f && deep65 < deep95 && thin105 < .1f, "λ du solveur : 3 mm >= 0,5 à 95 km/h, <= 0,4 à 65 km/h (et sous λ(95)) ; 0,5 mm < 0,1 sous 110 km/h");
    }

    private static void FrontAligning(VehicleSpecs specs)
    {
        // Speed at which a 3 mm film lifts the front tyres to about 0.6 (smoothstep(x) = 0.5 at x = 0.5, the film then adds the tyre heating).
        (_, float pressure) = MeasureLift(specs, .003f, 60 * Kph);
        float speed = Aquaplaning.HorneCoefficient * MathF.Sqrt(pressure * 100f) * (Aquaplaning.OnsetLow + (Aquaplaning.OnsetHigh - Aquaplaning.OnsetLow) * .5f);
        (float lift, float moment, float trail) deep = MeasureFront(specs, .003f, speed), thin = MeasureFront(specs, .00005f, speed);
        float ratio = deep.moment / thin.moment, trailRatio = deep.trail / thin.trail;
        Console.WriteLine(string.Create(C, $"  roues avant à {speed / Kph:F0} km/h : λ {deep.lift:F2} ; couple d'auto-alignement {deep.moment:F1} N·m contre {thin.moment:F1} N·m ({ratio - 1f:+0%;-0%}), chasse pneumatique {deep.trail * 1000f:F1} contre {thin.trail * 1000f:F1} mm ({trailRatio - 1f:+0%;-0%})"));
        Require(thin.lift < .05f && deep.lift is >= .4f and <= .8f, $"λ des roues avant {deep.lift:F2} (visé 0,5 à 0,7) contre {thin.lift:F2}");
        Require(ratio <= .6f && trailRatio <= .6f, $"couple d'auto-alignement en baisse de {1f - ratio:P0} et chasse de {1f - trailRatio:P0} (>= 40 %)");
    }

    private static (float Lift, float Moment, float Trail) MeasureFront(VehicleSpecs specs, float depth, float speed)
    {
        TrackWaterState water = Water(WeatherTimeline.Dry, Frozen);
        VehicleSimulator sim = Sim(specs, SurfaceType.TarmacDry, water);
        AbsModulatorScenarios.Drive(sim, specs, speed, Hz);
        water.Fill(depth);
        float lift = 0f, moment = 0f, trail = 0f; int count = 0;
        Cruise(sim, specs, speed, .8f, .3f, t =>
        {
            lift += .5f * (t.FrontLeft.AquaplaningLift01 + t.FrontRight.AquaplaningLift01);
            moment += .5f * (MathF.Abs(t.FrontLeft.AligningMomentNm) + MathF.Abs(t.FrontRight.AligningMomentNm));
            trail += .5f * (MathF.Abs(t.FrontLeft.PneumaticTrailMeters) + MathF.Abs(t.FrontRight.PneumaticTrailMeters));
            count++;
        }, steerBias: .02f);
        return (lift / count, moment / count, trail / count);
    }

    private static void WheelPass(VehicleSpecs specs)
    {
        const float lane = 4f;
        TrackWaterState water = Water(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), new TrackWaterSettings { PublishIntervalSeconds = 10f }, .02f);
        water.Reset(InitialTrackWater.Dry);
        VehicleSimulator sim = Sim(specs, SurfaceType.TarmacDry, water, lane);
        AbsModulatorScenarios.Drive(sim, specs, 150 * Kph, Hz);
        water.Reset(InitialTrackWater.Wet);
        float[] depth = new float[4]; int count = 0;
        Cruise(sim, specs, 150 * Kph, .8f, .3f, t =>
        {
            depth[0] += t.FrontLeft.WaterDepthMeters; depth[1] += t.FrontRight.WaterDepthMeters;
            depth[2] += t.RearLeft.WaterDepthMeters; depth[3] += t.RearRight.WaterDepthMeters; count++;
        }, lane);
        for (int i = 0; i < 4; i++) depth[i] = depth[i] / count * 1000f;
        float speed = sim.ReadSnapshot().LinearVelocityMps.X / Kph;
        Console.WriteLine(string.Create(C, $"  I 50 à {speed:F0} km/h : eau sous l'avant gauche {depth[0]:F3} mm, arrière gauche {depth[2]:F3} mm ; avant droit {depth[1]:F3} mm, arrière droit {depth[3]:F3} mm"));
        Require(depth[0] > .01f && depth[2] < depth[0] && depth[3] < depth[1], "la roue arrière voit moins d'eau que l'avant du même côté");
    }

    /// <summary>Grass: the wet factor of the catalogue grows with the water, not with its mere presence.</summary>
    private static void OffRoad(VehicleSpecs specs)
    {
        float[] depths = [0f, .00005f, .0003f, .002f], distances = new float[depths.Length];
        for (int k = 0; k < depths.Length; k++)
        {
            TrackWaterState water = Water(WeatherTimeline.Dry, Frozen);
            VehicleSimulator sim = new(new SimulationSetup(specs, new AsphaltTrack(SurfaceType.Grass, SurfaceMaterialId.Grass), Water: water));
            sim.Reset(new VehicleSpawn(new Vector3(0, 0, specs.CenterOfMassHeightMeters - .05f), Quaternion.Identity));
            for (int i = 0; i < Hz; i++) sim.Step(Dt);
            AbsModulatorScenarios.Drive(sim, specs, 60 * Kph, Hz);
            water.Fill(depths[k]);
            float x0 = sim.ReadSnapshot().PositionMeters.X;
            for (int i = 0; i < 30 * Hz && distances[k] == 0f; i++)
            {
                sim.SetDriverInputs(new DriverInputs { RequestedGear = 0, Brake = 1f });
                sim.Step(Dt);
                VehicleRenderSnapshot s = sim.ReadSnapshot();
                if (s.LinearVelocityMps.Length() <= 15 * Kph) distances[k] = s.PositionMeters.X - x0;
            }
            Require(distances[k] > 0f, "herbe : vitesse de fin non atteinte");
        }
        Console.WriteLine(string.Create(C, $"  herbe, freinage 60-15 km/h : 0 mm {distances[0]:F2} m, 0,05 mm {distances[1]:F2} m, 0,3 mm {distances[2]:F2} m, 2 mm {distances[3]:F2} m"));
        Require(distances[0] < distances[1] && distances[1] < distances[2] && distances[2] <= distances[3] && distances[1] < .5f * (distances[0] + distances[3]),
            "herbe : la distance croît avec l'eau, sans saut dès le premier film");
    }

    private static void Allocation(VehicleSpecs specs)
    {
        TrackWaterState water = Water(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), new TrackWaterSettings { PublishIntervalSeconds = 10f }, .02f);
        water.Reset(InitialTrackWater.Wet);
        VehicleSimulator sim = Sim(specs, SurfaceType.TarmacDry, water, 3f);
        DriverInputs inputs = new() { RequestedGear = 2, Throttle = .6f };
        long before = 0;
        for (int i = 0; i < 2400; i++)
        {
            if (i == 400) before = GC.GetAllocatedBytesForCurrentThread();
            sim.Step(Dt, inputs);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine($"  allocation avec eau : {allocated} octets sur 2 000 pas");
        Require(allocated == 0, $"le solveur a alloué {allocated} octets avec l'état d'eau");
    }

    /// <summary>Flat asphalt: the road is only reached through the water state.</summary>
    private sealed class AsphaltTrack(SurfaceType surface, SurfaceMaterialId material = SurfaceMaterialId.Asphalt) : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, MaterialId = material, Surface = surface, GripScale = 1 };
            return true;
        }
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
