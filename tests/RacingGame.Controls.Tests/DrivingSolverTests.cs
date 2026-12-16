using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Controls.Tests;

/// <summary>Contrôles portés de Registres/DrivingSolverChecks.cs (plan 126).</summary>
public sealed class DrivingSolverTests
{
    [Fact(DisplayName = "plage de rotation base et angle mécanique par véhicule")]
    public void DrivingScenarios_WheelRotationRangeAdaptsPerVehicle()
    {
        DrivingScenarios.WheelRotationRangeAdaptsPerVehicle();
    }

    [Fact(DisplayName = "commandes normalisées et transmission séquentielle")]
    public void DrivingScenarios_ConfiguredSequential()
    {
        DrivingScenarios.ConfiguredSequential();
    }

    [Fact(DisplayName = "rétrogradage séquentiel jusqu’au neutre et à la marche arrière")]
    public void DrivingScenarios_SequentialDownshiftToReverse()
    {
        DrivingScenarios.SequentialDownshiftToReverse();
    }

    [Fact(DisplayName = "transmission en H, diagnostic et reconnexion")]
    public void DrivingScenarios_ConfiguredHPattern()
    {
        DrivingScenarios.ConfiguredHPattern();
    }
}
