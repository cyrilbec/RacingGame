using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static class StageReplayScenarios
{
    public static void VerifyShoulderReplay(StageSetup stage, VehicleSpecs specs, Action<string, VehicleSimulator> record,
        FfbPhysicsTrace? ffbTrace = null)
    {
        // This straight near the village has a clear shoulder on the left of the road.
        RoadFrame road = stage.Course.Road.At(60f);
        Vector3 start = road.Center;
        if (!stage.Terrain.TryQuery(in start, out TrackSurfaceSample ground))
            throw new InvalidOperationException("La pose du rejeu se trouve hors du terrain importé.");
        float frontSag = specs.EstimateStaticRideHeight(true).RideHeightLossMeters;
        float rearSag = specs.EstimateStaticRideHeight(false).RideHeightLossMeters;
        float sag = float.Lerp(rearSag, frontSag, specs.FrontWeightDistribution);
        start.Z = ground.HeightMeters + specs.CenterOfMassHeightMeters - sag;
        float yaw = MathF.Atan2(road.Forward.Y, road.Forward.X) + MathF.PI / 2f;
        Vector3 outward = new(-road.Forward.Y, road.Forward.X, 0f);
        VehicleSpawn spawn = new(start, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, yaw));

        const int hz = PhysicsSession.ReferenceFrequencyHz;
        const int settleTicks = hz / 2;
        const int forwardTicks = hz;
        const int brakeTicks = 3 * hz / 4;
        const int reverseSelectTicks = hz / 3;
        const int reverseStartsAt = settleTicks + forwardTicks + brakeTicks + reverseSelectTicks;
        DriverInputs[] commands =
        [
            .. Enumerable.Repeat(new DriverInputs { RequestedGear = 1, Brake = 0.65f }, settleTicks),
            .. Enumerable.Repeat(new DriverInputs { RequestedGear = 1, Throttle = 0.65f }, forwardTicks),
            .. Enumerable.Repeat(new DriverInputs { RequestedGear = 1, Brake = 1f, Clutch = 1f }, brakeTicks),
            .. Enumerable.Repeat(new DriverInputs { RequestedGear = -1, Brake = 1f, Clutch = 1f }, reverseSelectTicks),
            .. Enumerable.Repeat(new DriverInputs { RequestedGear = -1, Throttle = 0.6f }, 3 * hz),
        ];
        VehicleSimulator solver = new(new SimulationSetup(specs, stage.Terrain));
        PhysicsSession session = new(solver, new ScriptedDriver(commands), stage.Course);
        (PublishedStep Published, PhysicsTelemetry Telemetry)[] expected = new (PublishedStep, PhysicsTelemetry)[commands.Length + 1];
        bool crossedMixedSurface = false;
        bool leftAsphalt = false;
        int recoveryTicks = 0;
        float peakMixedTorque = 0f, peakShoulderTorque = 0f, peakRecoveryTorque = 0f;
        FfbPhysicsTraceContext traceContext = default;
        for (int attempt = 1; attempt <= 2; attempt++)
        {
            PublishedStep reset = session.Reset(in spawn);
            if (ffbTrace is { } trace) traceContext = trace.Begin("rejeu_accotement_col_du_village", reset.Vehicle);
            Compare(reset, 0);
            for (int tick = 1; tick <= commands.Length; tick++)
                Compare(session.Advance(), tick);

            void Compare(PublishedStep published, int tick)
            {
                PhysicsTelemetry telemetry = solver.ReadTelemetry();
                if (published.Attempt != attempt || published.Tick != tick || telemetry.SimulationTick != tick)
                    throw new InvalidOperationException($"Numérotation invalide du rejeu (essai {attempt}, pas {tick}).");
                if (tick > 0)
                    ffbTrace?.Write(in traceContext, tick, published.SimulationTimeSeconds, published.Vehicle, in commands[tick - 1], telemetry);
                if (attempt == 2)
                {
                    if (published != (expected[tick].Published with { Attempt = attempt }) || !telemetry.Equals(expected[tick].Telemetry))
                        throw new InvalidOperationException($"Le rejeu physique diverge après reset au pas {tick}.");
                    return;
                }

                expected[tick] = (published, telemetry);
                if (tick == 0) return;
                if (published.Vehicle.ForceFeedback is not { IsValid: true } ffb || !float.IsFinite(ffb.SteeringWheelTorqueNm))
                    throw new InvalidOperationException($"Couple de direction indisponible au pas {tick} sur le Col du Village.");
                float torque = MathF.Abs(ffb.SteeringWheelTorqueNm);
                record("rejeu_accotement", solver);
                WheelTelemetry wheel = telemetry.FrontLeft;
                if (tick == settleTicks && !OnAsphalt(wheel))
                    throw new InvalidOperationException("La roue avant gauche ne prend pas son appui initial sur l’asphalte.");
                if (tick <= reverseStartsAt)
                {
                    if (wheel is { HasContact: true, Surface: SurfaceType.TarmacDry, DominantSurfaceWeight: > 0f and < 0.98f })
                    {
                        crossedMixedSurface = true;
                        peakMixedTorque = MathF.Max(peakMixedTorque, torque);
                    }
                    if (wheel is { HasContact: true, Surface: SurfaceType.Dirt or SurfaceType.Grass, DominantSurfaceWeight: > 0.99f })
                    {
                        leftAsphalt = true;
                        peakShoulderTorque = MathF.Max(peakShoulderTorque, torque);
                    }
                }
                else if (OnAsphalt(wheel) && published.Vehicle.State.Gear == -1 && wheel.LongitudinalForceNewtons < -200f &&
                    Vector3.Dot(published.Vehicle.State.LinearVelocityMps, outward) < -1f)
                {
                    recoveryTicks++;
                    peakRecoveryTorque = MathF.Max(peakRecoveryTorque, torque);
                }
            }
        }
        if (!crossedMixedSurface || !leftAsphalt || recoveryTicks < hz / 20)
            throw new InvalidOperationException($"Aller-retour incomplet (appui mixte : {crossedMixedSurface}, sortie sur l’accotement : {leftAsphalt}, reprise de traction : {recoveryTicks} pas).");
        Console.WriteLine($"  Col du Village : pics en appui mixte/accotement/reprise {peakMixedTorque:F2}/{peakShoulderTorque:F2}/{peakRecoveryTorque:F2} N·m");
        if (MathF.Min(peakMixedTorque, MathF.Min(peakShoulderTorque, peakRecoveryTorque)) < .05f)
            throw new InvalidOperationException("L’aller-retour doit transmettre au volant les efforts des trois phases.");

        static bool OnAsphalt(WheelTelemetry wheel) =>
            wheel is { HasContact: true, Surface: SurfaceType.TarmacDry, DominantSurfaceWeight: > 0.99f, NormalLoadNewtons: > 500f };
    }

    public static void Verify(StageCourse course)
    {
        float[] gates = [course.StartStation, .. course.CheckpointStations, course.FinishStation];
        int stepsPerAttempt = Math.Max(192, 16 * gates.Length);
        VehicleSpawn spawn = new(course.Road.At(course.SpawnStation).Center,
            Quaternion.Identity);
        DriverInputs[] commands = Enumerable.Range(1, stepsPerAttempt)
            .Select(step => new DriverInputs { RequestedGear = 1, Throttle = (step % 20) / 20f })
            .ToArray();

        PublishedStep[] expected = Replay([]);
        foreach (int[] schedule in new[] { new[] { 13, 13, 14 }, new[] { 6, 7, 7 }, new[] { 2, 3, 3 }, new[] { 1, 31, 2, 43 } })
        {
            PublishedStep[] actual = Replay(schedule);
            if (!expected.AsSpan().SequenceEqual(actual))
                throw new InvalidOperationException($"Divergence du rejeu avec les intervalles {string.Join(", ", schedule)}.");
        }

        PublishedStep firstFinish = expected[stepsPerAttempt];
        PublishedStep reset = expected[stepsPerAttempt + 1];
        if (!firstFinish.Stage.IsFinished || firstFinish.Stage.CheckpointsPassed != course.CheckpointStations.Length ||
            firstFinish.Stage.ElapsedSeconds != 16d * gates.Length / PhysicsSession.ReferenceFrequencyHz - 16d / PhysicsSession.ReferenceFrequencyHz ||
            reset.Attempt != 2 || reset.Tick != 0 || reset.Stage.IsRunning || reset.Stage.IsFinished ||
            reset.Stage.BestSeconds != firstFinish.Stage.ElapsedSeconds)
        {
            throw new InvalidOperationException("La trajectoire du rejeu doit terminer la spéciale et conserver le meilleur temps au reset.");
        }

        PublishedStep[] Replay(int[] schedule)
        {
            CrossingSolver solver = new(course.Road, gates, commands);
            PhysicsSession session = new(solver, new ScriptedDriver(commands), course);
            TripleBuffer<PublishedStep> latest = new(default);
            List<PublishedStep> recording = new(2 * (stepsPerAttempt + 1));
            int nextRead = schedule.Length > 0 ? schedule[0] : int.MaxValue;
            int interval = 0;

            for (int attempt = 1; attempt <= 2; attempt++)
            {
                Record(session.Reset(in spawn));
                for (int step = 1; step <= stepsPerAttempt; step++)
                    Record(session.Advance());
            }
            return recording.ToArray();

            void Record(PublishedStep snapshot)
            {
                recording.Add(snapshot);
                latest.TryPublish(in snapshot);
                if (recording.Count != nextRead) return;
                if (!latest.TryRead(out PublishedStep presented) || !presented.SameAs(in snapshot))
                    throw new InvalidOperationException("Le lecteur doit obtenir la publication complète la plus récente.");
                interval = (interval + 1) % schedule.Length;
                nextRead += schedule[interval];
            }
        }
    }

    private sealed class CrossingSolver(RoadAlignment road, float[] gates, DriverInputs[] expectedCommands) : IVehicleSimulation
    {
        private int _tick;
        private Vector3 _position;

        public VehicleFrame Reset(in VehicleSpawn spawn)
        {
            _tick = 0;
            _position = spawn.PositionMeters;
            return Frame(0f);
        }

        public VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command)
        {
            if (fixedDeltaSeconds != PhysicsSession.ReferenceStepDeltaSeconds || !command.Equals(expectedCommands[_tick]))
                throw new InvalidOperationException($"Pas ou commande incorrecte au tick {_tick + 1}.");

            _tick++;
            int gate = (_tick + 1) / 16 - 1;
            if (_tick % 16 is 15 or 0 && gate < gates.Length)
            {
                RoadFrame frame = road.At(gates[gate]);
                _position = _tick % 16 == 0 ? frame.Center : frame.Center - new Vector3(frame.Forward, 0);
            }
            return Frame(command.Throttle);
        }

        private VehicleFrame Frame(float throttle) => new(new VehicleState(
            _position, Quaternion.Identity, new Vector3(throttle, 0f, 0f),
            Vector3.Zero, 1000f + 500f * throttle, 1));
    }
}
