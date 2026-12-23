using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

public sealed class FuelSloshTests
{
    [Fact(DisplayName = "carburant mobile : masse nulle plein ou vide, maximale à mi-niveau")]
    public void FuelSloshScenarios_MobileMass() => FuelSloshScenarios.MobileMass();

    [Fact(DisplayName = "carburant mobile : échelon amorti, indépendant du pas de 400 à 2 000 Hz")]
    public void FuelSloshScenarios_StepResponse() => FuelSloshScenarios.StepResponse();

    [Fact(DisplayName = "carburant mobile : parois et quantité de mouvement conservée")]
    public void FuelSloshScenarios_WallsAndMomentum() => FuelSloshScenarios.WallsAndMomentum();

    [Fact(DisplayName = "carburant mobile : effet modeste dans la GT3 R")]
    public void FuelSloshScenarios_InCar_Gt3() => FuelSloshScenarios.InCar(TestVehicles.Specs(TestVehicles.ReferenceId), "GT3 R");

    [Fact(DisplayName = "carburant mobile : effet modeste dans la Cup")]
    public void FuelSloshScenarios_InCar_Cup() => FuelSloshScenarios.InCar(TestVehicles.Specs("porsche_992_gt3_cup"), "Cup");

    [Fact(DisplayName = "carburant mobile : réservoir plein, identique au bit")]
    public void FuelSloshScenarios_FullTank() => FuelSloshScenarios.FullTankIsNeutral(TestVehicles.ReferenceId, full: true);

    [Fact(DisplayName = "carburant mobile : réservoir vide, identique au bit")]
    public void FuelSloshScenarios_EmptyTank() => FuelSloshScenarios.FullTankIsNeutral(TestVehicles.ReferenceId, full: false);

    [Fact(DisplayName = "carburant mobile : état dans l'instantané")]
    public void FuelSloshScenarios_Snapshot() => FuelSloshScenarios.Snapshot(TestVehicles.Specs(TestVehicles.ReferenceId));

    [Fact(DisplayName = "carburant mobile : déclaré sur les GT3 et la Cup, absent de l'IndyCar")]
    public void FuelSloshScenarios_Manifests() => FuelSloshScenarios.Manifests(TestVehicles.Specs);
}
