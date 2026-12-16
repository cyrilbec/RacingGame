using RacingGame.Physics;
using RacingGame.Harness;
using System.Numerics;
using RacingGame.Audio;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Audio.Tests;

/// <summary>What the engine sound reads, as Assetto Corsa feeds it: combustion throttle, one sound per shift, car orientation, pops and extra loops.</summary>
internal static class StudioEngineSoundScenarios
{
    public static void Verify(string cupManifestPath)
    {
        Shifts(VehicleConfigLoader.LoadPackage(cupManifestPath).Physics.ToVehicleSpecs());
        Orientation();
        Mapping();
        Pops();
        Manifests(Path.GetDirectoryName(Path.GetDirectoryName(cupManifestPath)!)!);
    }

    /// <summary>A dog box passes through neutral: one sound per shift, the cut of the upshift and the blip of the downshift reach the sound.</summary>
    private static void Shifts(VehicleSpecs specs)
    {
        Pedals pedals = new() { Inputs = new DriverInputs { RequestedGear = 1, Throttle = .5f } };
        PhysicsSession session = new(new VehicleSimulator(new SimulationSetup(specs, new Flat())), pedals);
        session.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity));
        RecordingAudioBackend backend = new();
        AudioRuntime runtime = new(backend);
        AudioListener listener = new(Vector3.Zero, Vector3.UnitX, Vector3.UnitZ, Vector3.Zero);
        (int sounds, int downs, float min, float max) Run(int gear, float pedal, int steps)
        {
            pedals.Inputs = new DriverInputs { RequestedGear = gear, Throttle = pedal };
            int before = backend.EventCount;
            float min = 1f, max = 0f;
            for (int i = 0; i < steps; i++)
            {
                PublishedStep step = session.Advance();
                runtime.Update(step, step.Attempt, session.AudioEvents, in listener, 1f / PhysicsSession.ReferenceFrequencyHz);
                min = MathF.Min(min, backend.LatestVehicle.EngineLoad01);
                max = MathF.Max(max, backend.LatestVehicle.EngineLoad01);
            }
            AudioDiscreteEvent[] shifts = backend.Events[before..].ToArray().Where(e => e.Kind == AudioEventKind.GearShift).ToArray();
            return (shifts.Length, shifts.Count(e => e.Downshift), min, max);
        }
        int second = PhysicsSession.ReferenceFrequencyHz;
        Run(1, .6f, 2 * second);
        var up = Run(2, 1f, second);
        Require(up.sounds == 1 && up.downs == 0, $"un passage montant joue un seul son ({up.sounds}, dont {up.downs} descendants)");
        Require(up.min < .05f && up.max > .5f, $"la coupure du passage montant atteint le son, pédale à fond (charge {up.min:F2} à {up.max:F2})");
        Run(2, .6f, second);
        var down = Run(1, 0f, second);
        Require(down.sounds == 1 && down.downs == 1, $"un rétrogradage joue un seul son descendant ({down.sounds}, dont {down.downs} descendants)");
        Require(down.max > .2f, $"le coup de gaz du rétrogradage atteint le son, pédale relâchée (charge max {down.max:F2})");
    }

    private static void Orientation()
    {
        RecordingAudioBackend backend = new();
        AudioRuntime runtime = new(backend);
        PublishedStep step = new(1, 1, 0d, default, default)
        {
            Vehicle = default(VehicleFrame) with { State = new VehicleState { Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f) } }
        };
        AudioListener listener = new(Vector3.Zero, Vector3.UnitX, Vector3.UnitZ, Vector3.Zero);
        runtime.Update(step, 1, new SimulationAudioEventQueue(), in listener, 1f / 60f);
        Require(Vector3.Distance(backend.LatestVehicle.Forward, Vector3.UnitY) < 1e-4f && Vector3.Distance(backend.LatestVehicle.Up, Vector3.UnitZ) < 1e-4f,
            $"les sources 3D suivent le cap de la voiture (avant {backend.LatestVehicle.Forward})");
    }

    private static AudioVehicleState Car(float pedal = 1f, float rpm = 8000f, float boost = 0f, float traction = 1f, float damper = 0f) =>
        new(1, 1, true, true, true, rpm, 9000f, pedal, boost, false, Vector3.Zero, new Vector3(30f, 0f, 0f), default, default, default, default,
            PedalThrottle01: pedal, TractionTorqueFraction: traction, SuspensionSpeedMps: damper);

    private static StudioFrame Step(StudioAudioMapper mapper, AudioVehicleState v)
    {
        ConditionedAudioState c = new(v.EngineLoad01, false);
        mapper.Update(in v, in c, 0f, .02f, out StudioFrame f);
        return f;
    }

    private static void Mapping()
    {
        AudioProfile profile = new() { StudioParameters = new StudioParameterSet { TurboFullBoostBar = .5f } };
        StudioAudioMapper mapper = new(profile);
        StudioFrame loaded = Step(mapper, Car(boost: .25f, damper: .25f));
        Require(MathF.Abs(loaded.Boost01 - .5f) < 1e-3f && loaded.BlowOff01 == 0f && MathF.Abs(loaded.Suspension01 - .5f) < 1e-3f && !loaded.TractionControl,
            "boost et vitesse d'amortisseur ramenés à leur pleine échelle");
        StudioFrame lifted = Step(mapper, Car(pedal: 0f, traction: .6f));
        Require(MathF.Abs(lifted.BlowOff01 - .5f) < 1e-3f && lifted.BlowOffDecaySeconds == 0f && lifted.TractionControl,
            "le lever de pied ouvre la décharge ; l'antipatinage s'entend quand il coupe");
        AudioDiscreteEvent up = new(1, 1, AudioEventKind.GearShift, 1f);
        Require(mapper.TryMap(in up, out StudioOneShot a) && mapper.TryMap(up with { Downshift = true }, out StudioOneShot b) && a.State == 1f && b.State == 0f,
            "le paramètre state distingue montée et descente");
    }

    private static void Pops()
    {
        AudioProfile profile = new() { RedlineRpm = 9000f };
        int Count(float rpm)
        {
            BackfireScheduler scheduler = new(new VehicleBackfireConfiguration(), profile);
            int pops = 0;
            for (int i = 0; i < 100; i++)
                if (scheduler.Step(Car(pedal: i < 30 ? 1f : 0f, rpm: rpm), .02f, out _)) pops++;
            return pops;
        }
        int high = Count(8000f), low = Count(3000f);
        Require(high == 3 && low == 0, $"pétarades au lever de pied à haut régime seulement ({high} à 8 000 tr/min, {low} à 3 000)");
    }

    private static void Manifests(string packagesDirectory)
    {
        foreach (string folder in VehiclePackages.PackageFolders(packagesDirectory))
        {
            string id = Path.GetFileName(folder);
            VehiclePackageDefinition package = VehicleConfigLoader.LoadPackage(Path.Combine(folder, "vehicle.json"));
            if (package.Audio is not { Bank: not null, StudioEvents: { } events } audio) continue;
            foreach (string role in new[] { "wheel", "bodywork", "tractionControlExt", "tractionControlInt" })
                Require(events.ContainsKey(role), $"{id} : studioEvents.{role} manque");
            Require(events.ContainsKey("turbo") == (package.Physics.ToVehicleSpecs().Turbo.MaximumBoostAbsoluteBar > 1.05f), $"{id} : turbo joué si et seulement si le moteur est suralimenté");
            Require(audio.Backfire is not null, $"{id} : audio.backfire manque");
        }
    }

    private sealed class Pedals : IDriverCommandSource
    {
        public DriverInputs Inputs;
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => Inputs;
    }

    private sealed class Flat : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, GripScale = 1f, Surface = SurfaceType.TarmacDry, MaterialId = SurfaceMaterialId.Asphalt };
            return true;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
