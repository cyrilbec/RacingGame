using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/RolloverKerbChecks.cs (plan 126).</summary>
public sealed class RolloverKerbTests
{
    [Fact(DisplayName = "ABS et antipatinage comparés à la même voiture sans aides (Porsche 992)")]
    public void Calibration_VerifyDriverAids()
    {
        CalibrationScenarios.VerifyDriverAids("Porsche 992 GT3 R", TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "calibrage Mercedes-AMG GT3 : ABS et antipatinage comparés à la même voiture sans aides")]
    public void Calibration_VerifyDriverAids2()
    {
        CalibrationScenarios.VerifyDriverAids("Mercedes-AMG GT3", TestVehicles.Specs(TestVehicles.SecondId));
    }

    [Fact(DisplayName = "calibrage Mercedes-AMG GT3 : accélération, freinage 200-0, vitesse atteinte et points de passage des rapports")]
    public void Calibration_VerifyPerformance()
    {
        CalibrationScenarios.VerifyPerformance("Mercedes-AMG GT3", TestVehicles.Specs(TestVehicles.SecondId),
                CalibrationScenarios.PerformanceBands.From(TestVehicles.SecondId));
    }
}
