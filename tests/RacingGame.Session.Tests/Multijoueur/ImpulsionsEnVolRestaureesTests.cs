using RacingGame.Harness;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Server;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Plan 136, prompt 09 : un instantané restauré abandonne les impulsions en vol, que le serveur a jetées.</summary>
public sealed class ImpulsionsEnVolRestaureesTests
{
    [Fact(DisplayName = "Session : après la restauration d'un instantané, les fantômes ne gardent aucune impulsion en vol")]
    public void LoadState_ClearsImpulsesInFlight()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        SimulationRate rate = new(1000);
        PhysicsSession session = new(AdversairesScenarios.Solver(specs, opponent: false), new AdversairesScenarios.ConstantDriver(default), rate: rate);
        // Deux voitures arrêtées qui se recouvrent : le premier pas résout un décalage de position, envoyé à l'IA.
        LocalRaceComposer.AddOpponent(session, AdversairesScenarios.Solver(specs, opponent: true), new AdversairesScenarios.ConstantDriver(default),
            AdversairesScenarios.Pose(specs, 2.5f, 0f));
        session.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
        byte[] snapshot = new byte[session.StateSizeBytes];
        session.SaveState(snapshot);

        session.Advance();
        Assert.True(session.RemoteInFlightCount > 0, "le recouvrement devait envoyer une impulsion à l'IA");

        session.LoadState(snapshot);
        Assert.Equal(0, session.RemoteInFlightCount);
    }
}
