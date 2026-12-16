using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Contrôles portés de Registres/DrivingSolverChecks.cs (plan 126).</summary>
public sealed class DrivingSolverTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "rampes clavier, marche arrière et délais au pas fixe")]
    public void DrivingScenarios_KeyboardRampsAndReverse()
    {
        DrivingScenarios.KeyboardRampsAndReverse();
    }

    [Fact(DisplayName = "aide clavier selon la surface et fronts du volant")]
    public void DrivingScenarios_KeyboardSurfaceAndWheelEdges()
    {
        DrivingScenarios.KeyboardSurfaceAndWheelEdges();
    }

    [Fact(DisplayName = "direction clavier progressive à haute vitesse")]
    public void DrivingScenarios_KeyboardSteeringIsProgressive()
    {
        DrivingScenarios.KeyboardSteeringIsProgressive();
    }

    [Fact(DisplayName = "changement de rapport au volant avec convertisseur")]
    public void DrivingScenarios_TorqueConverterShift()
    {
        DrivingScenarios.TorqueConverterShift();
    }

    [Fact(DisplayName = "contrat du solveur natif : mesures de roue et couple de direction")]
    public void SolverContractScenarios_WheelAvailability()
    {
        SolverContractScenarios.WheelAvailability(TestVehicles.Specs(TestVehicles.ReferenceId), new FlatTrack(SurfaceType.TarmacDry));
    }
}
