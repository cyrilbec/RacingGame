using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/ControlsCockpitChecks.cs (plan 126).</summary>
public sealed class ControlsCockpitTests
{
    private static (string, VehicleConfiguration)[] FuelCars() => [("Porsche", HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId))), ("Mercedes-AMG GT3", HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.SecondId)))];

    [Fact(DisplayName = "tableau de bord : LED du package Porsche")]
    public void DashboardScenarios_Packages()
    {
        DashboardScenarios.Packages(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "tableau de bord : seuils de l'état de piste et tendance de pluie")]
    public void DashboardScenarios_RainHudThresholds()
    {
        DashboardScenarios.RainHudThresholds();
    }

    [Fact(DisplayName = "cockpit : 992 Cup sans ABS ni TC")]
    public void CockpitScenarios_CupWithoutAids()
    {
        CockpitScenarios.CupWithoutAids(TestPaths.VehicleManifest("porsche_992_gt3_cup"));
    }

    [Fact(DisplayName = "cockpit : section cockpit, écran et chrono de la Mercedes-AMG GT3")]
    public void CockpitScenarios_AmgConfiguration()
    {
        CockpitScenarios.AmgConfiguration(TestPaths.VehicleManifest(TestVehicles.SecondId));
    }

    [Fact(DisplayName = "cockpit : ABS et antipatinage réglables (Mercedes-AMG GT3)")]
    public void CockpitScenarios_Aids_Amg()
    {
        CockpitScenarios.Aids(TestVehicles.Specs(TestVehicles.SecondId));
    }

    [Fact(DisplayName = "cockpit : répartition de freinage (Mercedes-AMG GT3)")]
    public void CockpitScenarios_BrakeBias_Amg()
    {
        CockpitScenarios.BrakeBias(TestVehicles.Specs(TestVehicles.SecondId));
    }

    [Fact(DisplayName = "cockpit : cartographie de pédale (Mercedes-AMG GT3)")]
    public void CockpitScenarios_ThrottleShape_Amg()
    {
        CockpitScenarios.ThrottleShape(TestVehicles.Specs(TestVehicles.SecondId));
    }

    [Fact(DisplayName = "cockpit : ABS et antipatinage réglables (Porsche 992)")]
    public void CockpitScenarios_Aids_Porsche()
    {
        CockpitScenarios.Aids(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "cockpit : répartition de freinage (Porsche 992)")]
    public void CockpitScenarios_BrakeBias_Porsche()
    {
        CockpitScenarios.BrakeBias(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "cockpit : cartographie de pédale (Porsche 992)")]
    public void CockpitScenarios_ThrottleShape_Porsche()
    {
        CockpitScenarios.ThrottleShape(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "essence : charge par défaut au demi-plein")]
    public void FuelScenarios_DefaultLoad()
    {
        FuelScenarios.DefaultLoad(FuelCars());
    }

    [Fact(DisplayName = "essence : FuelTankSpecs.At cohérent avec Combine")]
    public void FuelScenarios_TankMatchesCombine()
    {
        FuelScenarios.TankMatchesCombine(FuelCars());
    }

    [Fact(DisplayName = "essence : charge variable, pilote combiné et refus")]
    public void FuelScenarios_VariableLoad()
    {
        FuelScenarios.VariableLoad(FuelCars());
    }

    [Fact(DisplayName = "essence : masses de la Porsche à vide et à plein")]
    public void FuelScenarios_Porsche()
    {
        FuelScenarios.Porsche(FuelCars()[0].Item2);
    }

    [Fact(DisplayName = "essence : masses de la Mercedes-AMG GT3 à vide et à plein")]
    public void FuelScenarios_Amg()
    {
        FuelScenarios.Amg(FuelCars()[1].Item2);
    }
}
