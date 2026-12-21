using System.Numerics;
using RacingGame.Harness;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Rollback;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>
/// Plan 140, prompt 11 : les corrections d'un même contact livrées en un seul lot ou en plusieurs lots, séparés par le repos du travail étalé, donnent la même ligne.
/// Pas de réseau : les corrections arrivent à des pas choisis, le test attend que la bascule ait eu lieu.
/// </summary>
public sealed class RollbacksEtalesRepetesTests
{
    private const int Hz = 1000, Total = 700;

    private readonly record struct Late(int ReceivedAt, ContactCorrection Correction);

    private static ContactCorrection Hit(long contactStep, float dvx, float dvy, float dwz = 0f) =>
        new(contactStep, new Vector3(dvx, dvy, 0f), new Vector3(0f, 0f, dwz), Vector3.Zero);

    private static DriverInputs Command(long step) => new()
    {
        Throttle = .8f,
        SteeringWheelAngleRad = .25f * MathF.Sin(step / 150f),
    };

    private static VehicleState Run(IReadOnlyList<Late> late, out PlayerRollback rollback)
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        SimulationRate rate = new(Hz);
        VehicleSimulator player = AdversairesScenarios.Solver(specs, opponent: false);
        VehicleSimulator shadow = AdversairesScenarios.Solver(specs, opponent: true);
        player.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
        rollback = new PlayerRollback(player, shadow, rate);
        VehicleState state = default;
        try
        {
            long step = 1;
            for (; step <= Total; step++)
            {
                foreach (Late l in late)
                {
                    ContactCorrection correction = l.Correction;
                    if (l.ReceivedAt == step) rollback.Receive(in correction);
                }
                // Contact long : à chaque pas entre 180 et 290, la voiture applique elle-même une impulsion provisoire (le contact en attente du pas).
                if (step is >= 180 and <= 290) player.WritePendingContact(new PendingContactState(new Vector3(-.05f, .08f, 0f), new Vector3(0f, 0f, .004f), Vector3.Zero, true));
                DriverInputs command = Command(step);
                rollback.BeginStep(step, in command);
                state = player.Advance(rate.StepDeltaSeconds, in command).State;
                // Le thread de travail a besoin de temps réel pour rattraper ; le résultat ne dépend pas du pas de la bascule.
                if (rollback.JobActive) Thread.SpinWait(200_000);
                else if (late.Any(l => l.ReceivedAt == step + 1 || l.ReceivedAt == step + 40)) Thread.SpinWait(20_000_000);
            }
            Assert.False(rollback.JobActive, "le dernier travail doit avoir basculé");
        }
        catch { rollback.Dispose(); throw; }
        return state;
    }

    [InlineData(200, 210, 300, 450)]
    [InlineData(200, 260, 300, 450)]
    [InlineData(200, 290, 300, 450)]
    [InlineData(260, 200, 300, 450)]
    [InlineData(250, 190, 300, 380)]
    [InlineData(200, 270, 300, 420)]
    [Theory(DisplayName = "rollbacks étalés répétés : plusieurs lots séparés par le repos du travail donnent la ligne d'un seul lot")]
    public void SeveralBatchesEqualOne(int firstContact, int secondContact, int firstReceived, int secondReceived)
    {
        ContactCorrection first = Hit(firstContact, .4f, 1.1f, .2f);
        ContactCorrection second = Hit(secondContact, -.3f, .9f, -.1f);
        VehicleState one = Run([new Late(firstReceived, first), new Late(firstReceived, second)], out PlayerRollback oneRollback);
        VehicleState two = Run([new Late(firstReceived, first), new Late(secondReceived, second)], out PlayerRollback twoRollback);
        try
        {
            Assert.Equal(1, oneRollback.Spread);
            Assert.Equal(2, twoRollback.Spread);
            Assert.Equal(0, twoRollback.AtPresent);
            Assert.True(Vector3.Distance(one.PositionMeters, two.PositionMeters) < 1e-5f, $"position {one.PositionMeters} / {two.PositionMeters}");
            Assert.True(Vector3.Distance(one.LinearVelocityMps, two.LinearVelocityMps) < 1e-5f, $"vitesse {one.LinearVelocityMps} / {two.LinearVelocityMps}");
        }
        finally { oneRollback.Dispose(); twoRollback.Dispose(); }
    }
}
