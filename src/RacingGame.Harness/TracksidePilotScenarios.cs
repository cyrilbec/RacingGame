using RacingGame.Race.Server;
using RacingGame.Physics;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Harness;

public static class TracksidePilotScenarios
{
    public static PhysicsSession Create(VehicleSpecs specs, StageSetup stage, int hz, bool loaded, out VehicleSpawn spawn, float throttle = .6f)
    {
        FlatTrack surface = new(SurfaceType.TarmacDry);
        SimulationSetup setup = new(specs, surface);
        spawn = new(new(0, 0, specs.CenterOfMassHeightMeters), Quaternion.Identity);
        var commands = new AdversairesScenarios.ConstantDriver(new() { RequestedGear = 1, Throttle = throttle });
        PhysicsSession session = new(new VehicleSimulator(setup), commands, rate: new(hz));
        LocalRaceComposer.AddOpponent(session, new VehicleSimulator(setup), commands, spawn with { PositionMeters = spawn.PositionMeters + 5 * Vector3.UnitY });
        if (loaded)
        {
            session.ConfigureTireBarriers(stage.TireBarriers);
            // Same profiles and slots as the stage. Each car has a target in its lane: the first object of a lane is at 6 m, the next
            // ones every 3 m further, so that the stage's objects (dozens of cones, plots, signs) never start stacked on one another.
            int[] perLane = new int[2];
            session.ConfigureMobileObjects(stage.MobileObjects.Select(d => new MobileObjectDefinition(
                d.Id, new Vector3(6 + 3 * perLane[d.Pieces.Length == 0 ? 1 : 0]++, d.Pieces.Length == 0 ? 5 : 0, d.HalfSizeMeters.Z), Vector3.UnitX,
                Vector3.UnitZ, d.HalfSizeMeters, d.MassKg, d.InertiaKgM2, d.GroundFriction, d.Restitution,
                d.SleepSpeedMps, d.SleepAngularRadPerSec, d.SleepSeconds, d.RollingResistance, d.BreakForceNewtons,
                d.BreakWindowSeconds, d.Pieces)).ToArray(), surface);
        }
        return session;
    }

    public static void Replay(VehicleSpecs specs, StageSetup stage)
    {
        const int hz = 1000;
        var slow = Sample(60);
        var fast = Sample(144);
        for (int i = 0; i < slow.Length; i++)
            if (!slow[i].AsSpan().SequenceEqual(fast[i]))
                throw new InvalidOperationException($"Écart de l'état mobile au quart de seconde {i + 1}.");

        byte[][] Sample(int fps)
        {
            // Pleins gaz : à 60 % le panneau était touché à 5,4 m/s, à la limite de sa rupture, et une voiture un peu différente ne faisait que le pousser.
            using var session = Create(specs, stage, hz, true, out VehicleSpawn spawn, throttle: 1f);
            session.Reset(spawn);
            byte[][] snapshots = new byte[16][];
            int tick = 0;
            for (int frame = 1; frame <= 4 * fps; frame++)
            {
                PublishedStep last = default;
                while (tick < frame * hz / fps) { last = session.Advance(); tick++; }
                if (frame % (fps / 4) == 0)
                {
                    var objects = last.TracksideObjects;
                    ReadOnlySpan<TracksideMotion> span = objects;
                    snapshots[frame / (fps / 4) - 1] = System.Runtime.InteropServices.MemoryMarshal.AsBytes(
                        span[..last.TracksideObjectCount]).ToArray();
                }
            }
            if (!session.MobileObjects[session.MobileObjectIds.IndexOf("sebring-board-590")].Broken)
                throw new InvalidOperationException("Le rejeu doit comprendre la rupture du panneau.");
            return snapshots;
        }
    }
}
