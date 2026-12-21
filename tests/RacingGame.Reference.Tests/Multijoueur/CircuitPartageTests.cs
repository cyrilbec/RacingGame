using RacingGame.AI;
using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>
/// Plan 140, prompt 07 (contrat-verification.md, section 2) : la re-simulation d'un tour tourne dans un thread de fond pendant que les sessions du processus avancent. Ce que les deux
/// partagent doit être sans effet l'un sur l'autre : plusieurs sessions qui avancent en même temps sur un même circuit donnent chacune, au bit près, ce que donne une session seule.
/// </summary>
public sealed class CircuitPartageTests
{
    private const int Hz = 1000, Steps = 40_000, Threads = 8;

    // The whole run in one number: every step's position, orientation and velocity, bit for bit (FNV-1a).
    private static ulong Run(StageSetup stage, VehicleConfiguration configuration, VehicleSpecs specs, DriverCapability capability, float pace)
    {
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0f);
        AiDriver driver = new(in specs, line, capability, pace);
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(Hz), DriverOverride: driver));
        try
        {
            VehicleSpawn spawn = composed.Spawn;
            composed.Session.Reset(in spawn);
            ulong hash = 14695981039346656037UL;
            void Mix(float value) => hash = (hash ^ (uint)BitConverter.SingleToInt32Bits(value)) * 1099511628211UL;
            for (int step = 0; step < Steps; step++)
            {
                VehicleState state = composed.Session.Advance().Vehicle.State;
                Mix(state.PositionMeters.X); Mix(state.PositionMeters.Y); Mix(state.PositionMeters.Z);
                Mix(state.Orientation.X); Mix(state.Orientation.Y); Mix(state.Orientation.Z); Mix(state.Orientation.W);
                Mix(state.LinearVelocityMps.X); Mix(state.LinearVelocityMps.Y); Mix(state.LinearVelocityMps.Z);
            }
            return hash;
        }
        finally { composed.Session.Dispose(); }
    }

    [Fact(DisplayName = "circuit partagé : des sessions qui avancent en même temps sur un même circuit donnent chacune les mêmes bits qu'une session seule")]
    public void SessionsConcurrentes()
    {
        VehicleConfiguration configuration = HarnessLoader.LoadConfiguration(HarnessLoader.VehicleManifest(TestPaths.Vehicles, HarnessLoader.ReferenceVehicle));
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        DriverCapability capability = AiDriverScenarios.CapabilityOf(HarnessLoader.ReferenceVehicle, in specs);
        ulong alone = Run(SyntheticStage.Oval(), configuration, specs, capability, 1f);

        StageSetup shared = SyntheticStage.Oval();
        ulong[] together = new ulong[Threads];
        Thread[] threads = new Thread[Threads];
        Exception?[] failures = new Exception?[Threads];
        using Barrier start = new(Threads);
        for (int i = 0; i < Threads; i++)
        {
            int index = i;
            threads[i] = new Thread(() =>
            {
                try
                {
                    start.SignalAndWait();
                    together[index] = Run(shared, configuration, specs, capability, 1f);
                }
                catch (Exception exception) { failures[index] = exception; }
            }) { IsBackground = true, Name = $"circuit-partage-{i}" };
            threads[i].Start();
        }
        foreach (Thread thread in threads) thread.Join();
        Assert.All(failures, failure => Assert.Null(failure));
        Assert.All(together, hash => Assert.Equal(alone, hash));
    }
}
