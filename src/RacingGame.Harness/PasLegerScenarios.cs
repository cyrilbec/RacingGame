using RacingGame.Race.Server;
using RacingGame.Physics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>The light step (<see cref="IVehicleStepSource"/>) is bit-identical to Step.</summary>
public static class PasLegerScenarios
{
    private const int FramePeriod = 50;

    public static void Verify(VehicleSpecs specs)
    {
        List<string> failures = [];
        foreach (int hz in SolverFingerprintScenarios.Rates)
            foreach (SolverFingerprintScenarios.Maneuver maneuver in SolverFingerprintScenarios.Maneuvers)
            {
                (VehicleSimulator stepper, _) = SolverFingerprintScenarios.Create(specs, maneuver);
                (VehicleSimulator light, _) = SolverFingerprintScenarios.Create(specs, maneuver);
                if (Hash(light.ReadFrame()) != Hash(stepper.ReadFrame()))
                    failures.Add($"{hz} Hz {maneuver.Name} : ReadFrame initial différent entre les deux solveurs");
                int steps = (int)(maneuver.Seconds * hz);
                float dt = 1f / hz;
                for (int i = 0; i < steps; i++)
                {
                    DriverInputs inputs = maneuver.Inputs((float)i / hz, specs.SteeringRatio);
                    VehicleFrame stepFrame = stepper.Step(dt, in inputs);
                    VehicleStepResult result = ((IVehicleStepSource)light).Advance(dt, in inputs);
                    if (Hash(VehicleStepResult.From(in stepFrame)) != Hash(in result))
                    {
                        failures.Add($"{hz} Hz {maneuver.Name} : résultat léger différent au pas {i}");
                        break;
                    }
                    if (i % FramePeriod == 0 && Hash(light.ReadFrame()) != Hash(in stepFrame))
                    {
                        failures.Add($"{hz} Hz {maneuver.Name} : ReadFrame différent de Step au pas {i}");
                        break;
                    }
                }
            }
        if (failures.Count > 0) throw new InvalidOperationException(string.Join(" ; ", failures));
    }

    private const int SessionOpponents = 5;
    private const double SessionSeconds = 3d;

    /// <summary>Enveloppe qui n'expose que <see cref="IVehicleSimulation"/> : la session prend le chemin de repli.</summary>
    private sealed class FallbackSolver(VehicleSimulator solver) : IVehicleSimulation, IPhysicsModelSource, ITireAmbientReceiver
    {
        // Même planification à 550 Hz et même phase de sous-cadence que le solveur : seul le chemin du pas diffère.
        private readonly IVehicleSimulation inner = solver;
        public int PhysicsModelRevision => solver.PhysicsModelRevision;
        public void SetTireAmbient(float airC, float roadC) => solver.SetTireAmbient(airC, roadC);
        public void SetTireSubRatePhase(int gridIndex, int playerHz) => solver.SetTireSubRatePhase(gridIndex, playerHz);
        public VehicleFrame Reset(in VehicleSpawn spawn) => inner.Reset(in spawn);
        public VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command) => inner.Step(fixedDeltaSeconds, in command);
    }

    private sealed class ScriptDriver(SolverFingerprintScenarios.Maneuver maneuver, float ratio, int hz) : IDriverCommandSource
    {
        public bool ReadsSharedTrackState => false;
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            DriverInputs inputs = maneuver.Inputs((step.StepNumber - 1) / (float)hz, ratio);
            inputs.Wipers = WiperMode.Low;
            return inputs;
        }
    }

    private static PhysicsSession BuildSession(VehicleSpecs specs, int hz, bool fallback)
    {
        SimulationRate rate = new(hz);
        IVehicleSimulation Wrap(VehicleSimulator solver) => fallback ? new FallbackSolver(solver) : solver;
        SolverFingerprintScenarios.Maneuver[] maneuvers = SolverFingerprintScenarios.Maneuvers;
        PhysicsSession session = new(Wrap(AdversairesScenarios.Solver(specs, opponent: false)),
            new ScriptDriver(maneuvers[0], specs.SteeringRatio, hz), rate: rate);
        for (int i = 0; i < SessionOpponents; i++)
            LocalRaceComposer.AddOpponent(session, Wrap(AdversairesScenarios.Solver(specs, opponent: true)),
                new ScriptDriver(maneuvers[(i + 1) % maneuvers.Length], specs.SteeringRatio, hz),
                AdversairesScenarios.Pose(specs, 0f, 200f * (i + 1)));
        session.ConfigureWipers(new WiperSpecs { Blades = [new WiperBladeSpecs()] }, audio: false);
        session.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
        return session;
    }

    internal static string Hash(in PublishedStep step)
    {
        VehicleFrame frame = step.Vehicle;
        return Hash(in frame);
    }

    /// <summary>Session au pas léger contre session au chemin de repli : publications identiques au bit près.</summary>
    public static void VerifySession(VehicleSpecs specs)
    {
        List<string> failures = [];
        foreach (int hz in new[] { 400, 1000, 2000 })
        {
            PhysicsSession light = BuildSession(specs, hz, fallback: false);
            PhysicsSession legacy = BuildSession(specs, hz, fallback: true);
            long lastTick = 0;
            int batch = 0;
            while (lastTick < SessionSeconds * hz)
            {
                PublishedStep a = light.AdvanceBatch(out _);
                PublishedStep b = legacy.AdvanceBatch(out _);
                lastTick = a.Tick;
                string? difference =
                    a.Tick != b.Tick || a.Attempt != b.Attempt ? "pas"
                    : a.SimulationTimeSeconds != b.SimulationTimeSeconds ? "SimulationTimeSeconds"
                    : Hash(in a) != Hash(in b) ? "Vehicle"
                    : a.OpponentCount != b.OpponentCount ? "OpponentCount"
                    : !OpponentBytes(in a).SequenceEqual(OpponentBytes(in b)) ? "Opponents"
                    : !a.Stage.Equals(b.Stage) ? "Stage"
                    : BitConverter.SingleToInt32Bits(a.Throttle01) != BitConverter.SingleToInt32Bits(b.Throttle01) ? "Throttle01"
                    : BitConverter.SingleToInt32Bits(a.SteeringWheelAngleRad) != BitConverter.SingleToInt32Bits(b.SteeringWheelAngleRad)
                        ? "SteeringWheelAngleRad" : null;
                if (difference is not null)
                {
                    failures.Add($"{hz} Hz : {difference} différent au lot {batch} (pas {a.Tick})");
                    break;
                }
                batch++;
            }
            if (batch == 0) failures.Add($"{hz} Hz : aucun lot comparé");
        }
        if (failures.Count > 0) throw new InvalidOperationException(string.Join(" ; ", failures));
    }

    /// <summary>
    /// Empreinte SHA-256 d'une session à cinq adversaires sur trois secondes (chemin léger) : <see cref="PublishedStep.Vehicle"/> et
    /// <see cref="OpponentBytes"/> de chaque lot. Deux exécutions identiques donnent la même empreinte.
    /// </summary>
    public static string SessionFingerprint(VehicleSpecs specs, int hz)
    {
        PhysicsSession session = BuildSession(specs, hz, fallback: false);
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long lastTick = 0;
        while (lastTick < SessionSeconds * hz)
        {
            PublishedStep step = session.AdvanceBatch(out _);
            lastTick = step.Tick;
            hash.AppendData(BitConverter.GetBytes(step.Tick));
            hash.AppendData(System.Text.Encoding.ASCII.GetBytes(Hash(in step)));
            hash.AppendData(OpponentBytes(in step));
        }
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    internal static byte[] OpponentBytes(in PublishedStep step)
    {
        OpponentStates states = step.Opponents;
        Span<OpponentState> span = states;
        return MemoryMarshal.AsBytes(span[..step.OpponentCount]).ToArray();
    }

    private static string Hash(in VehicleStepResult result)
    {
        using SolverFingerprintScenarios.BitHasher hasher = new();
        hasher.Step(in result);
        return hasher.Finish();
    }

    private static string Hash(in VehicleFrame frame)
    {
        using SolverFingerprintScenarios.BitHasher hasher = new();
        hasher.Frame(in frame);
        return hasher.Finish();
    }
}
