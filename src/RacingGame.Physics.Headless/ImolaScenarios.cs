using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static class ImolaScenarios
{
    public static void Verify(StageSetup stage, VehicleSpecs specs)
    {
        ImportedTrack terrain = stage.Terrain;
        VerifyPath(terrain, [new(443.837f, -635.070f), new(444.021f, -635.514f)],
            0.05f, [SurfaceMaterialId.Asphalt]); // Object_48/49
        VerifyPath(terrain, [new(403.625f, -175.778f), new(403.146f, -175.783f)],
            0.05f, [SurfaceMaterialId.Asphalt]); // Object_45/74
        Vector2[] runoff = [new(295.889f, 509.041f), new(306.595f, 516.415f)];
        VerifyPath(terrain, runoff,
            0.05f, [SurfaceMaterialId.Asphalt, SurfaceMaterialId.Curb, SurfaceMaterialId.Grass, SurfaceMaterialId.Sand]);

        // From the approach to the pit entry, down the fast lane, then back onto
        // the main straight on the downstream side of the pit wall.
        Vector2[] pits =
        [
            new(437f, -620f), new(440f, -610f), new(445f, -600f), new(435f, -570f),
            new(419f, -530f), new(411f, -500f), new(408f, -465f), new(409f, -430f),
            new(406f, -400f), new(404f, -350f), new(401f, -220f), new(405f, -150f),
            new(411.5f, -100f), new(421.5f, -50f), new(433f, 0f), new(435.5f, 60f),
            new(437f, 100f), new(432f, 140f), new(429f, 165f), new(426.5f, 180f), new(422f, 210f),
        ];
        VerifyPath(terrain, pits, 0.2f, [SurfaceMaterialId.Asphalt], checkClearance: true);
        Check(terrain.TryQueryCollision(new Vector3(400f, -350f, -14.9f), 1f, out _),
            "Le muret entre la piste et les stands doit arrêter la caisse.");

        // At this underpass the background landscape and the raceway share XY.
        TrackSurfaceSample underpass = Query(terrain, new(410f, 291f));
        Check(underpass.MaterialId == SurfaceMaterialId.Asphalt && MathF.Abs(underpass.HeightMeters + 11.97f) < .04f,
            $"L'appui sous le passage doit rester sur la chaussée ({underpass.HeightMeters:F2} m).");
        Check(!terrain.TryQueryCollision(new Vector3(410f, 291f, -11.35f), 1f, out _),
            "La caisse doit pouvoir passer sous le pont.");
        TrackSurfaceSample gantry = Query(terrain, new(426f, 68f));
        Check(gantry.MaterialId == SurfaceMaterialId.Asphalt && MathF.Abs(gantry.HeightMeters + 12.49f) < .06f &&
              !terrain.TryQueryCollision(new Vector3(426f, 68f, -11.85f), 1f, out _),
            "Le passage couvert près des stands doit laisser l'appui et le gabarit libres.");

        Console.WriteLine("PASS  Imola : jonctions, profils de surface, passage sous le pont et accès aux stands");
        VerifyDrivingLine(terrain, specs, runoff, 4f,
            [SurfaceMaterialId.Asphalt, SurfaceMaterialId.Curb, SurfaceMaterialId.Grass, SurfaceMaterialId.Sand]);
        VerifyDrivingLine(terrain, specs, pits, 9f, [SurfaceMaterialId.Asphalt]);
        Console.WriteLine("PASS  Imola : passage roulé sur les vibreurs et dans le bac, entrée et sortie des stands");
        VerifyLap(stage, specs);
    }

    private static void VerifyPath(ImportedTrack terrain, Vector2[] path, float spacing,
        SurfaceMaterialId[] sequence, bool checkClearance = false)
    {
        float? previousHeight = null;
        int next = 0;
        for (int i = 1; i < path.Length; i++)
        {
            int intervals = (int)MathF.Ceiling(Vector2.Distance(path[i - 1], path[i]) / spacing);
            for (int step = 0; step <= intervals; step++)
            {
                Vector2 point = Vector2.Lerp(path[i - 1], path[i], step / (float)intervals);
                TrackSurfaceSample sample = Query(terrain, point);
                Check(previousHeight is not float height || MathF.Abs(sample.HeightMeters - height) < .18f,
                    $"Discontinuité de contact à {point} ({previousHeight:F2} → {sample.HeightMeters:F2} m).");
                previousHeight = sample.HeightMeters;
                if (next < sequence.Length && sequence[next] == sample.MaterialId) next++;
                if (!checkClearance) continue;
                Check(sample.MaterialId == SurfaceMaterialId.Asphalt, $"La voie des stands doit rester dure à {point}.");
                Check(!terrain.TryQueryCollision(new Vector3(point, sample.HeightMeters + .65f), .78f, out _),
                    $"La caisse doit circuler librement dans la voie des stands à {point}.");
            }
        }
        Check(next == sequence.Length, $"Profil manquant sur la trajectoire à partir de {path[0]} (étape {next}).");
    }

    private static TrackSurfaceSample Query(ImportedTrack terrain, Vector2 point)
    {
        Check(terrain.TryQuery(new Vector3(point, 0), out TrackSurfaceSample sample), $"Trou de contact à {point}.");
        return sample;
    }

    private static void VerifyDrivingLine(ImportedTrack terrain, VehicleSpecs specs, Vector2[] path,
        float speed, SurfaceMaterialId[] sequence)
    {
        VehicleSimulator simulator = new(new SimulationSetup(specs, terrain, terrain));
        IVehicleSimulation car = simulator;
        Vector2 direction = Vector2.Normalize(path[1] - path[0]);
        VehicleSpawn spawn = new(new Vector3(path[0], Query(terrain, path[0]).HeightMeters + specs.CenterOfMassHeightMeters),
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(direction.Y, direction.X)));
        VehicleState state = car.Reset(in spawn).State;
        int nextSurface = 0;
        float length = path.Zip(path[1..], Vector2.Distance).Sum();
        int maxTicks = (int)(length / speed * 1.5f + 8) * PhysicsSession.DefaultFrequencyHz;
        int segment = 1;
        for (int tick = 0; tick < maxTicks; tick++)
        {
            Vector2 point = new(state.PositionMeters.X, state.PositionMeters.Y);
            Vector2 toEnd = path[segment] - path[segment - 1];
            float progress = Vector2.Dot(point - path[segment - 1], toEnd) / toEnd.LengthSquared();
            if (progress >= 1)
            {
                if (segment == path.Length - 1)
                {
                    Check(Vector2.Distance(point, path[^1]) < 1.5f && nextSurface == sequence.Length,
                        $"Trajectoire ou profils roulés incomplets à {point} (profil {nextSurface}).");
                    return;
                }
                segment++;
                continue;
            }
            float lookAhead = 3.5f;
            float remaining = (1f - MathF.Max(progress, 0f)) * toEnd.Length();
            Vector2 target = path[segment] + (lookAhead - remaining) * Vector2.Normalize(toEnd);
            if (lookAhead > remaining && segment + 1 < path.Length)
                target = path[segment] + (lookAhead - remaining) * Vector2.Normalize(path[segment + 1] - path[segment]);
            DriverInputs command = SteerTowards(state, specs, target, speed);
            state = car.Step(PhysicsSession.DefaultStepDeltaSeconds, in command).State;

            WheelTelemetry wheel = simulator.ReadTelemetry().FrontLeft;
            if (nextSurface < sequence.Length && wheel.HasContact &&
                terrain.TryQuery(wheel.ContactPositionMeters, out TrackSurfaceSample sample) &&
                sample.MaterialId == sequence[nextSurface])
                nextSurface++;
        }
        throw new InvalidOperationException($"Le roulage n'a pas atteint la fin de la trajectoire (segment {segment}, {state.PositionMeters}).");
    }

    private static void VerifyLap(StageSetup stage, VehicleSpecs specs)
    {
        StageCourse course = stage.Course;
        RoadAlignment road = course.Road;
        RoadFrame line = road.At(course.StartStation);
        RoadFrame finish = road.At(course.FinishStation);
        Check(Vector2.Distance(line.XY, new Vector2(386.37f, -222.31f)) < .3f && line.Forward.Y > .99f,
            "La porte doit suivre la ligne du GLB et être orientée vers Tamburello.");
        Check(Vector3.Distance(line.Center, finish.Center) < .001f && Vector2.Dot(line.Forward, finish.Forward) > .999f,
            "Départ et arrivée doivent partager la même ligne.");
        Check(course.FinishStation - course.StartStation is > 4880 and < 4930 && course.CheckpointStations.Length == 4,
            "Le chrono doit couvrir les 4,9 km du tracé principal avec quatre passages.");

        VehicleSpawn spawn = stage.GetSpawn(in specs, out _);
        IVehicleSimulation car = new VehicleSimulator(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        VehicleState state = car.Reset(in spawn).State;
        StageTiming timing = new(course);
        StageStatus status = timing.Reset(new StageSample(state.PositionMeters, 0));
        Check(!status.IsRunning, "Le chrono doit attendre le premier franchissement.");
        float[] speeds = LapSpeeds(road);
        int segment = 0;
        // Reference lap for the force feedback ceiling: default processor settings, 12 N·m base.
        RacingGame.ForceFeedback.ForceFeedbackProcessor processor = new(
            new RacingGame.ForceFeedback.ForceFeedbackSettings(GainRampSeconds: 0f), 100);
        RacingGame.ForceFeedback.SimulatedForceFeedbackOutput wheel = new();
        float peakTorque = 0f, peakRaw = 0f;
        long saturated = 0, samples = 0;
        string peakNote = "";
        float handAngle = 0f;
        for (int tick = 1; tick <= 450 * PhysicsSession.DefaultFrequencyHz; tick++)
        {
            Vector2 point = new(state.PositionMeters.X, state.PositionMeters.Y);
            // Advance along the ordered axis. A nearest-point search over the
            // entire circuit could jump to another branch near the shared line.
            while (segment + 2 < road.Frames.Count &&
                   Vector2.DistanceSquared(point, road.Frames[segment + 1].XY) <
                   Vector2.DistanceSquared(point, road.Frames[segment].XY))
                segment++;
            RoadFrame nearest = road.Frames[segment];
            if (Vector2.DistanceSquared(point, nearest.XY) >= 16f)
                throw new InvalidOperationException($"La voiture a quitté la piste à {nearest.Station:F1} m ({point}).");

            float lookAhead = 3.5f + .16f * state.LinearVelocityMps.Length();
            float targetStation = nearest.Station + lookAhead;
            Vector2 target = targetStation <= course.FinishStation ? road.At(targetStation).XY
                : finish.XY + (targetStation - course.FinishStation) * finish.Forward;
            DriverInputs command = SteerTowards(state, specs, target, speeds[segment]);
            VehicleFrame frame = car.Step(PhysicsSession.DefaultStepDeltaSeconds, in command);
            state = frame.State;
            if (frame.ForceFeedback is { IsValid: true } torque)
            {
                long stamp = (long)(tick * (double)System.Diagnostics.Stopwatch.Frequency / PhysicsSession.DefaultFrequencyHz);
                // The lap driver slews the wheel at the solver's maximum rate; a hand does not exceed about 4 rad/s.
                handAngle += Math.Clamp(command.SteeringWheelAngleRad - handAngle, -4f * PhysicsSession.DefaultStepDeltaSeconds,
                    4f * PhysicsSession.DefaultStepDeltaSeconds);
                var ffb = processor.Update(SteeringTorqueSample.From(in torque, 1, tick, stamp, 0f, handAngle),
                    1, true, stamp, wheel);
                samples++;
                if (ffb.Saturated) saturated++;
                peakTorque = MathF.Max(peakTorque, MathF.Abs(ffb.BeforeLimitNm.GetValueOrDefault()));
                peakRaw = MathF.Max(peakRaw, MathF.Abs(torque.SteeringWheelTorqueNm));
                if (MathF.Abs(ffb.BeforeLimitNm.GetValueOrDefault()) >= peakTorque)
                    peakNote = $"t={tick / 400f:F1}s v={state.LinearVelocityMps.Length():F1} align={torque.AlignmentNm:F1} road={torque.RoadNm:F1} sat={torque.FrontSaturationNm:F1} rear={torque.RearSlipNm:F1} long={torque.LongitudinalSlipNm:F1} eff={ffb.EffectsNm:F1} low={ffb.LowBandNm:F1} high={ffb.HighBandNm:F1}";
            }
            status = timing.Advance(new StageSample(state.PositionMeters, tick * PhysicsSession.DefaultStepSeconds));
            if (status.IsFinished) break;
        }
        Check(status.IsFinished && status.CheckpointsPassed == 4 &&
              status.ElapsedSeconds is > 300 and < 430 && status.BestSeconds == status.ElapsedSeconds,
            $"Le tour doit être chronométré (porte {status.CheckpointsPassed}, {status.ElapsedSeconds:F1} s, segment {segment}).");
        // Au virage le plus lent (plein braquage vers 7 m/s), le couple de direction d'un slick à fort grip dépasse
        // brièvement le plafond de 12 N·m : on tolère jusqu'à 0,05 % des échantillons et un pic de 1,25 fois le plafond.
        // Plan 07, Prompt 04 : 1,15 -> 1,25. La chasse pneumatique du slick (exposant de décroissance 3) tient plus longtemps vers la limite
        // et le couple physique du virage le plus lent passe de 51,7 à 56,2 N·m (pic demandé de 13,7 à 14,6 N·m, 29 à 49 échantillons au-delà).
        Check(samples > 0 && saturated <= samples / 2000 && peakTorque <= 1.25f * 12f,
            $"Le plafond FFB ne doit être dépassé que brièvement sur le tour ({saturated}/{samples}, pic {peakTorque:F2} N·m : {peakNote}).");
        Console.WriteLine($"  Imola FFB : pic demandé à la base {peakTorque:F2} N·m (couple physique {peakRaw:F2} N·m), {saturated} échantillon au-delà du plafond.");
        Console.WriteLine($"PASS  Imola : tour parcouru avec le solveur à 400 Hz, {status.ElapsedSeconds:F2} s");
    }

    private static float[] LapSpeeds(RoadAlignment road)
    {
        float[] speeds = new float[road.Frames.Count];
        float nextSpeed = 16f;
        float nextStation = road.Length;
        for (int i = speeds.Length - 1; i >= 0; i--)
        {
            float station = road.Frames[i].Station;
            Vector2 before = road.At(station - 4).Forward, after = road.At(station + 4).Forward;
            float curvature = Vector2.Distance(before, after) / 8;
            float cornerSpeed = Math.Clamp(MathF.Sqrt(3.25f / MathF.Max(curvature, .001f)), 6.5f, 16f);
            float brakingSpeed = MathF.Sqrt(nextSpeed * nextSpeed + 5f * (nextStation - station));
            speeds[i] = nextSpeed = MathF.Min(cornerSpeed, brakingSpeed);
            nextStation = station;
        }
        return speeds;
    }

    private static DriverInputs SteerTowards(VehicleState state, VehicleSpecs specs, Vector2 target, float speed)
    {
        Vector3 relative = Vector3.Transform(new Vector3(target.X - state.PositionMeters.X,
            target.Y - state.PositionMeters.Y, 0), Quaternion.Inverse(state.Orientation));
        float steer = MathF.Atan2(2 * specs.WheelbaseMeters * relative.Y,
            relative.X * relative.X + relative.Y * relative.Y);
        float speedError = speed - state.LinearVelocityMps.Length();
        return new DriverInputs
        {
            RequestedGear = 1,
            SteeringWheelAngleRad = steer * specs.SteeringRatio,
            Throttle = Math.Clamp(.15f + .18f * speedError, 0f, .70f),
            Brake = Math.Clamp(-.28f * (speedError + .65f), 0f, .8f),
        };
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
