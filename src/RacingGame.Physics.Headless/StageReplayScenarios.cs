using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static class StageReplayScenarios
{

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
