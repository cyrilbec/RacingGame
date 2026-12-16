using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Contrôles portés de Registres/ControlsCockpitChecks.cs (plan 126).</summary>
public sealed class ControlsCockpitTests
{
    [Fact(DisplayName = "tableau de bord : logique des LED, config invalide et config fictive")]
    public void DashboardScenarios_Logic()
    {
        DashboardScenarios.Logic();
    }

    [Fact(DisplayName = "tableau de bord : écran amg, chrono et LED de la Mercedes-AMG GT3")]
    public void DashboardScenarios_AmgPackage()
    {
        DashboardScenarios.AmgPackage(TestPaths.VehicleManifest("mercedes_amg_gt3"));
    }

    [Fact(DisplayName = "tableau de bord : écran gt3 de la 992 Cup")]
    public void DashboardScenarios_CupPackage()
    {
        DashboardScenarios.CupPackage(TestPaths.VehicleManifest("porsche_992_gt3_cup"));
    }

    [Fact(DisplayName = "point de passage optimal selon la courbe de couple")]
    public void DashboardScenarios_UpshiftPoint()
    {
        DashboardScenarios.UpshiftPoint(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "tableau de bord : signal rainLight")]
    public void DashboardScenarios_RainLightSignal()
    {
        DashboardScenarios.RainLightSignal(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "cockpit : niveaux d’aides, répartition de freinage et signaux")]
    public void CockpitScenarios_LevelsPorscheConfigurationSignals()
    {
        CockpitScenarios.Levels();
        CockpitScenarios.PorscheConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
        CockpitScenarios.Signals(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "cockpit : cartographies moteur (Mercedes-AMG GT3)")]
    public void CockpitScenarios_EngineMapsMercedes()
    {
        CockpitScenarios.EngineMaps(TestVehicles.Specs(TestVehicles.SecondId));
    }

    [Fact(DisplayName = "cockpit : signaux (Mercedes-AMG GT3)")]
    public void CockpitScenarios_SignalsMercedes()
    {
        CockpitScenarios.Signals(TestVehicles.Specs(TestVehicles.SecondId));
    }

    [Fact(DisplayName = "cockpit : cartographies moteur (Porsche 992)")]
    public void CockpitScenarios_EngineMapsPorsche()
    {
        CockpitScenarios.EngineMaps(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "cockpit : commandes, réglages par véhicule et transmission au solveur")]
    public void CockpitScenarios_ControlsAndSettings()
    {
        CockpitScenarios.ControlsAndSettings();
    }
}
