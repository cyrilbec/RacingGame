using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Hosting;
using RacingGame.Session.Race;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>La session remplit la file que lit le son des contacts, seulement si on la lui demande.</summary>
public sealed class ContactSamplesTests
{
    private sealed class Braking : IDriverCommandSource
    {
        public bool UsesRaceView => false;
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => new() { Brake = 1f };
    }

    [Theory(DisplayName = "contacts : un échantillon par pas de physique dans la file du son, aucune file si elle n'est pas demandée")]
    [InlineData(true)]
    [InlineData(false)]
    public void OneSamplePerStep(bool asked)
    {
        StageSetup stage = SyntheticStage.Oval();
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(Path.Combine(GameHostScenarios.FindClientRoot(), "vehicles", "porsche_992_gt3_cup", "vehicle.json")).Physics;
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, configuration.ToVehicleSpecs(), stage,
            new SimulationRate(SimulationRate.DefaultFrequencyHz), DriverOverride: new Braking(), ContactSamples: asked));
        try
        {
            composed.Session.Reset(composed.Spawn);
            ContactQueue? queue = composed.Session.ContactSamples;
            Assert.Equal(asked, queue is not null);
            if (queue is null) return;
            queue.Trim(0);
            int read = 0;
            ContactSample last = default;
            for (int i = 0; i < 500; i++)
            {
                composed.Session.Advance();
                while (queue.TryRead(out ContactSample sample)) (last, read) = (sample, read + 1);
            }
            Assert.Equal(500, read);
            float load = 0;
            for (int i = 0; i < WheelContactSamples.Count; i++) load += last.Wheels[i].LoadNewtons;
            // Voiture à l'arrêt : les quatre roues portent son poids.
            Assert.InRange(load, 11000f, 16000f);
        }
        finally { composed.Session.Dispose(); }
    }
}
