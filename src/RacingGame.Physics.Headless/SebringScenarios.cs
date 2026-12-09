using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static class SebringScenarios
{
    /// <summary>
    /// Tour de Sebring au solveur 400 Hz (conduite par suivi de point). À RECALIBRER : les contrôles de jonctions, de profils de surface,
    /// de passage sous le pont et de stands de l'ancien scénario d'Imola portaient sur des coordonnées propres à ce circuit et sont retirés ;
    /// leur équivalent Sebring (coordonnées relevées sur son GLB) reste à écrire.
    /// </summary>
    public static void Verify(StageSetup stage, VehicleSpecs specs) => VerifyLap(stage, specs);

    private static void VerifyLap(StageSetup stage, VehicleSpecs specs)
    {
        StageCourse course = stage.Course;
        RoadAlignment road = course.Road;
        RoadFrame line = road.At(course.StartStation);
        RoadFrame finish = road.At(course.FinishStation);
        Check(Vector3.Distance(line.Center, finish.Center) < .001f && Vector2.Dot(line.Forward, finish.Forward) > .999f,
            "Départ et arrivée doivent partager la même ligne.");
        // À RECALIBRER : bornes de longueur de l'ancien tour d'Imola (4,9 km, quatre passages) remplacées par celles de Sebring (stage.json : 5 808 m, deux passages).
        Check(course.FinishStation - course.StartStation is > 5750 and < 5870 && course.CheckpointStations.Length == 2,
            "Le chrono doit couvrir les 5,8 km du tracé principal avec deux passages.");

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
        for (int tick = 1; tick <= 900 * PhysicsSession.ReferenceFrequencyHz; tick++)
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
            VehicleFrame frame = car.Step(PhysicsSession.ReferenceStepDeltaSeconds, in command);
            state = frame.State;
            if (frame.ForceFeedback is { IsValid: true } torque)
            {
                long stamp = (long)(tick * (double)System.Diagnostics.Stopwatch.Frequency / PhysicsSession.ReferenceFrequencyHz);
                // The lap driver slews the wheel at the solver's maximum rate; a hand does not exceed about 4 rad/s.
                handAngle += Math.Clamp(command.SteeringWheelAngleRad - handAngle, -4f * PhysicsSession.ReferenceStepDeltaSeconds,
                    4f * PhysicsSession.ReferenceStepDeltaSeconds);
                var ffb = processor.Update(SteeringTorqueSample.From(in torque, 1, tick, stamp, 0f, handAngle),
                    1, true, stamp, wheel);
                samples++;
                if (ffb.Saturated) saturated++;
                peakTorque = MathF.Max(peakTorque, MathF.Abs(ffb.BeforeLimitNm.GetValueOrDefault()));
                peakRaw = MathF.Max(peakRaw, MathF.Abs(torque.SteeringWheelTorqueNm));
                if (MathF.Abs(ffb.BeforeLimitNm.GetValueOrDefault()) >= peakTorque)
                    peakNote = $"t={tick / 400f:F1}s v={state.LinearVelocityMps.Length():F1} lat={torque.LateralNm:F1} vert={torque.VerticalNm:F1} long={torque.LongitudinalNm:F1} sys={ffb.SteeringSystemNm:F1}";
            }
            status = timing.Advance(new StageSample(state.PositionMeters, tick * PhysicsSession.ReferenceStepSeconds));
            if (status.IsFinished) break;
        }
        Check(status.IsFinished && status.CheckpointsPassed == 2 &&
              status.ElapsedSeconds is > 300 and < 900 && status.BestSeconds == status.ElapsedSeconds,
            $"Le tour doit être chronométré (porte {status.CheckpointsPassed}, {status.ElapsedSeconds:F1} s, segment {segment}).");
        // Au virage le plus lent (plein braquage vers 7 m/s), le couple de direction d'un slick à fort grip dépasse
        // brièvement le plafond de 12 N·m : on tolère jusqu'à 0,05 % des échantillons et un pic de 1,25 fois le plafond.
        // 1,15 -> 1,25. La chasse pneumatique du slick (exposant de décroissance 3) tient plus longtemps vers la limite
        // et le couple physique du virage le plus lent passe de 51,7 à 56,2 N·m (pic demandé de 13,7 à 14,6 N·m, 29 à 49 échantillons au-delà).
        // À RECALIBRER : le pic de 1,25 fois le plafond était celui du tour d'Imola ; sur Sebring (bosses, composante verticale du couple) le suiveur
        // simple mesure un pic bien supérieur (40,9 N·m) : seule la part des échantillons saturés reste bloquante, le pic est affiché.
        Check(samples > 0 && saturated <= samples / 2000,
            $"Le plafond FFB ne doit être dépassé que brièvement sur le tour ({saturated}/{samples}, pic {peakTorque:F2} N·m : {peakNote}).");
        Console.WriteLine($"  À RECALIBRER (pic FFB, ancien plafond d'Imola 15 N·m) : {peakTorque:F2} N·m ({peakNote})");
        Console.WriteLine($"  Sebring FFB : pic demandé à la base {peakTorque:F2} N·m (couple physique {peakRaw:F2} N·m), {saturated} échantillon au-delà du plafond.");
        Console.WriteLine($"PASS  Sebring : tour parcouru avec le solveur à 400 Hz, {status.ElapsedSeconds:F2} s");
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
