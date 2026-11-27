using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

internal static class DynamicsScenarios
{
    private const int Frequency = 400;
    private const float Dt = 1f / Frequency;

    public static void SpatialTireState()
    {
        var tire = new TireSpatialState();
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        for (int tick = 0; tick < 4000; tick++)
            for (int wheel = 0; wheel < 4; wheel++)
                tire.Step(wheel, Dt, 20f, 18f, 55f, .24f, .08f, 900f, 4200f, 1f, 0f, TireModelSettings.Generic);
        stopwatch.Stop();
        long stepAllocations = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Require(stepAllocations == 0, "les mises à jour du pneu spatial ne doivent pas allouer par pas");
        Require(tire.Temperature(0, 0, 0) > tire.Temperature(0, 1, 0),
            "les épaules et le centre doivent suivre des températures distinctes sous glissement");
        Require(tire.MeanWear(0) > 0f && tire.Wear(0, 0, 0) != tire.Wear(0, 1, 0),
            "l’usure doit progresser localement avec une distribution spatiale");
        float cellWearMean = 0f;
        TireSpatialCells cells = tire.GetSnapshot();
        for (int cell = 0; cell < TireSpatialState.CellsPerWheel; cell++)
            cellWearMean += cells[cell].Y / TireSpatialState.CellsPerWheel;
        Require(MathF.Abs(tire.MeanWear(0) - cellWearMean) < 1e-6f,
            "l’usure globale publiée doit rester la moyenne des 24 cellules bornées");
        TireSpatialCells bandTemperatures = default;
        TireSpatialCells rotatedBand = default;
        int bandStart = TireSpatialState.CellsPerWheel + 2 * TireSpatialState.Sectors;
        for (int sector = 0; sector < TireSpatialState.Sectors; sector++)
        {
            bandTemperatures[bandStart + sector] = new(30f + sector, 0f);
            rotatedBand[bandStart + (sector + 1) % TireSpatialState.Sectors] = bandTemperatures[bandStart + sector];
        }
        Require(TireSpatialState.MaximumBandTemperatureC(bandTemperatures, 1, 2) == 37f &&
            TireSpatialState.MaximumBandTemperatureC(rotatedBand, 1, 2) == 37f,
            "la température max d’une bande doit rester identique quand ses secteurs tournent");
        Require(tire.PressureBar(0) > 2.1f && tire.CarcassTemperature(0) > 20f,
            "la température carcasse doit faire évoluer la pression");
        Console.WriteLine($"  4 pneus × 24 cellules: {stopwatch.Elapsed.TotalMilliseconds / 4000d:F4} ms/pas, {stepAllocations} octet alloué sur 4000 pas");
        tire.Reset(20f, 2.1f);
        Require(MathF.Abs(tire.MeanTemperature(0) - 20f) < .001f && tire.MeanWear(0) == 0f &&
            MathF.Abs(tire.PressureBar(0) - 2.1f) < .001f,
            "le reset doit remettre à zéro les états thermiques, d’usure et de pression");
        TireSpatialState at400 = RunRate(400), at800 = RunRate(800), at4000 = RunRate(4000);
        Require(MathF.Abs(at400.MeanTemperature(0) - at800.MeanTemperature(0)) < .5f &&
            MathF.Abs(at400.MeanWear(0) - at800.MeanWear(0)) < .0001f,
            "les résultats du modèle spatial doivent rester proches à 400 et 800 Hz");
        Require(MathF.Abs(at400.MeanTemperature(0) - at4000.MeanTemperature(0)) < .5f &&
            MathF.Abs(at400.MeanWear(0) - at4000.MeanWear(0)) < .0001f,
            "les résultats du modèle spatial doivent rester proches à 400 et 4 000 Hz");
        Console.WriteLine($"  écart 400/4 000 Hz : température {MathF.Abs(at400.MeanTemperature(0) - at4000.MeanTemperature(0)):F3} °C, usure {MathF.Abs(at400.MeanWear(0) - at4000.MeanWear(0)):G3} ; écart 400/800 Hz : température {MathF.Abs(at400.MeanTemperature(0) - at800.MeanTemperature(0)):F3} °C, usure {MathF.Abs(at400.MeanWear(0) - at800.MeanWear(0)):G3}");

        TireSpatialState sustainedSlip = new();
        for (int tick = 0; tick < 60 * Frequency; tick++)
            sustainedSlip.Step(2, Dt, 20f, 2f, 65f, .8f, .4f, 8000f, 4500f, 1f, 0f,
                TireModelSettings.Generic);
        float sustainedTemperature = sustainedSlip.MeanTemperature(2);
        Require(sustainedTemperature > 32f && sustainedTemperature < 180f,
            $"60 s à 8 kW de glissement doivent échauffer le pneu arrière de façon visible ({sustainedTemperature:F1} °C)");
        Console.WriteLine($"  glissement soutenu 60 s à 8 kW : pneu {sustainedTemperature:F1} °C");

        static TireSpatialState RunRate(int hz)
        {
            TireSpatialState state = new();
            float dt = 1f / hz;
            for (int tick = 0; tick < 5 * hz; tick++)
                state.Step(0, dt, 20f, 24f, 72f, .2f, .1f, 500f, 3800f, 1f, .001f,
                    TireModelSettings.Generic);
            return state;
        }
    }

    /// <summary>Measures grip limit and power-on stability of a downforce car on a 80 m radius circle.</summary>
    public static void DownforceCornering(string name, VehicleSpecs specs)
    {
        const float radius = 80f;
        specs = WithoutRoughness(specs);
        VehicleSimulator sim = Accelerate(specs, new FlatTrack(SurfaceType.TarmacDry), 24f);
        VehicleRenderSnapshot state = sim.ReadSnapshot();
        Vector2 center = new(state.PositionMeters.X, state.PositionMeters.Y + radius);
        float peakG = 0f, peakSpeed = 0f, peakRearAngle = 0f, peakFrontAngle = 0f, rearAngleAtPeak = 0f;
        float? frontSat = null, rearSat = null;
        bool lost = false;
        for (int tick = 0; tick < 40 * Frequency && !lost; tick++)
        {
            Vector2 radial = new(state.PositionMeters.X - center.X, state.PositionMeters.Y - center.Y);
            if (MathF.Abs(radial.Length() - radius) > 12f) { lost = true; break; }
            float speed = state.LinearVelocityMps.Length();
            float target = 24f + tick * Dt * 0.6f;
            Vector3 heading = Vector3.Transform(Vector3.UnitX, state.Orientation);
            float yaw = MathF.Atan2(heading.Y, heading.X);
            float tangent = MathF.Atan2(radial.Y, radial.X) + MathF.PI * 0.5f;
            float desired = tangent + MathF.Atan((radial.Length() - radius) / 15f);
            float error = MathF.IEEERemainder(desired - yaw, MathF.Tau);
            float steer = MathF.Atan(specs.WheelbaseMeters / radius) + error * 0.8f;
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = 3, SteeringWheelAngleRad = steer * specs.SteeringRatio,
                Throttle = Math.Clamp(0.25f + 0.3f * (target - speed), 0f, 1f),
                Brake = Math.Clamp((speed - target - 1f) * 0.2f, 0f, 0.5f)
            });
            sim.Step(Dt);
            state = sim.ReadSnapshot();
            PhysicsTelemetry t = sim.ReadTelemetry();
            Vector3 lat = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, state.LinearVelocityMps));
            float g = MathF.Abs(Vector3.Dot(t.TotalForceNewtons, lat)) / (specs.MassKg * 9.80665f);
            float rear = (MathF.Abs(t.RearLeft.SlipAngleRadians) + MathF.Abs(t.RearRight.SlipAngleRadians)) * 0.5f * 57.2958f;
            float front = (MathF.Abs(t.FrontLeft.SlipAngleRadians) + MathF.Abs(t.FrontRight.SlipAngleRadians)) * 0.5f * 57.2958f;
            peakFrontAngle = MathF.Max(peakFrontAngle, front);
            peakRearAngle = MathF.Max(peakRearAngle, rear);
            if (g > peakG) { peakG = g; peakSpeed = speed; rearAngleAtPeak = rear; }
            if (frontSat is null && MathF.Max(t.FrontLeft.GripUtilization, t.FrontRight.GripUtilization) >= 0.995f) frontSat = speed;
            if (rearSat is null && MathF.Max(t.RearLeft.GripUtilization, t.RearRight.GripUtilization) >= 0.995f) rearSat = speed;
        }
        Console.WriteLine($"  {name}: pic {peakG:F2} g à {peakSpeed * 3.6f:F0} km/h, dérive AR au pic {rearAngleAtPeak:F1}° " +
            $"(max AV {peakFrontAngle:F1}° / AR {peakRearAngle:F1}°), saturation AV {frontSat * 3.6f:F0} / AR {rearSat * 3.6f:F0} km/h, sortie de piste {lost}");
    }

    /// <summary>After settling on the springs at rest, no chassis ground probe may touch the road.</summary>
    public static void RestingChassisClearance(string name, VehicleSpecs specs)
    {
        VehicleSimulator sim = Create(WithoutRoughness(specs), new FlatTrack(SurfaceType.TarmacDry), 0.02f);
        int contacts = 0;
        for (int tick = 0; tick < 4 * Frequency; tick++)
        {
            sim.Step(Dt);
            if (tick >= 3 * Frequency) contacts += sim.ReadTelemetry().ChassisContactCount;
        }
        Require(specs.ChassisGroundProbes is { PointsMeters.Length: > 0 and <= 128 }, "chassisGroundProbes doit contenir de 1 à 128 points");
        Require(contacts == 0, $"{name} : une sonde de caisse touche le sol à l’arrêt après affaissement ({contacts} appuis)");
        Console.WriteLine($"  {name}: {specs.ChassisGroundProbes!.Value.PointsMeters.Length} sondes, aucun appui au sol à l’arrêt.");
    }

    private static VehicleSimulator Accelerate(VehicleSpecs specs, ITrackQuery track, float speed)
    {
        VehicleSimulator sim = Create(specs, track, -0.07f);
        for (int i = 0; i < Frequency; i++) sim.Step(Dt);
        sim.SetDriverInputs(new DriverInputs { RequestedGear = 2, Throttle = 1f });
        for (int i = 0; i < 14 * Frequency; i++)
        {
            sim.Step(Dt);
            if (sim.ReadSnapshot().LinearVelocityMps.X >= speed) return sim;
        }
        throw new InvalidOperationException($"l’essai n’atteint pas {speed:F1} m/s");
    }

    private static VehicleSimulator Create(VehicleSpecs specs, ITrackQuery track, float height, Quaternion? orientation = null)
    {
        VehicleSimulator sim = new();
        sim.SetVehicleSpecs(in specs);
        sim.SetTrackQuery(track);
        sim.ResetVehicle(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters + height), orientation ?? Quaternion.Identity);
        return sim;
    }

    private static VehicleSpecs WithoutRoughness(VehicleSpecs specs)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        specs.GravelProfile = specs.GravelProfile with { RoughnessLoadAmplitude = 0f };
        if (specs.DirtProfile is { } dirt) specs.DirtProfile = dirt with { RoughnessLoadAmplitude = 0f };
        specs.MudProfile = specs.MudProfile with { RoughnessLoadAmplitude = 0f };
        return specs;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class TestTrack(Func<Vector3, (bool HasGround, float Height, SurfaceType Surface)> ground,
        float? wallX = null) : ITrackQuery, ITrackCollisionQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            var (hasGround, height, surface) = ground(point);
            sample = new TrackSurfaceSample { HeightMeters = height, Normal = Vector3.UnitZ, GripScale = 1f, Surface = surface };
            return hasGround;
        }

        public bool TryQueryCollision(in Vector3 point, float radiusMeters, out TrackCollisionSample sample)
        {
            float penetration = point.X + radiusMeters - (wallX ?? float.PositiveInfinity);
            sample = new TrackCollisionSample { Normal = -Vector3.UnitX, PenetrationMeters = penetration, Friction = 0.5f };
            return point.Y > 0.2f && penetration > 0f;
        }
    }

    private sealed class InclineTrack(float slope, float bank, SurfaceType surface) : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample
            {
                HeightMeters = slope * point.X + bank * point.Y,
                Normal = Vector3.Normalize(new Vector3(-slope, -bank, 1f)),
                GripScale = 1f,
                Surface = surface
            };
            return true;
        }
    }

    private sealed class ObliqueEdgeTrack(ITrackQuery stage, float frontX, float frontY, float edge) : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            Vector3 stagePoint = new(60f, edge - 0.5f + (point.X - frontX) * 0.35f + point.Y - frontY, point.Z);
            if (!stage.TryQuery(in stagePoint, out sample)) return false;
            sample.HeightMeters = 0f;
            sample.Normal = Vector3.UnitZ;
            return true;
        }
    }
}
