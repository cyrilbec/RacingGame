using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/RecordingDamageChecks.cs (plan 126).</summary>
[Collection("Allocations")]
public sealed class RecordingDamageAllocationsTests
{
    [Fact(DisplayName = "Dégâts : section Porsche (valeurs et zones des 16 sphères)")]
    public void Damage_PorscheSpecs()
    {
        DamageScenarios.PorscheSpecs(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "Dégâts : zone automatique d'une sphère sans champ")]
    public void Damage_AutomaticZone()
    {
        DamageScenarios.AutomaticZone(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "Dégâts : manifeste sans section (Damage == null)")]
    public void Damage_NoSection()
    {
        DamageScenarios.NoSection(TestPaths.VehicleManifest(TestVehicles.ReferenceId), TestPaths.VehicleManifest(TestVehicles.SecondId));
    }

    [Fact(DisplayName = "Dégâts : choc frontal à 5, 30, 60 et 100 km/h (écrasement par zone, énergie dissipée bornée)")]
    public void Damage_FrontalImpacts()
    {
        DamageScenarios.FrontalImpacts(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "Dégâts : glissade le long d'un mur et choc de coin avant gauche")]
    public void Damage_SlideAndCorner()
    {
        DamageScenarios.SlideAndCorner(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "Dégâts : modes Off, VisualOnly et Full (trajectoire au bit près), reset, zéro allocation")]
    public void Damage_ModesAndAllocation()
    {
        DamageScenarios.ModesAndAllocation(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "Dégâts : roues faussées, direction, rupture et fuite de pneu")]
    public void Damage_WheelsAndSteering()
    {
        DamageScenarios.WheelsAndSteering(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "Dégâts : fuite de pneu en pression relative (baisse linéaire, 0 à plat, raideurs à plat, gaz parfaits absolus)")]
    public void Damage_TirePressureLeak()
    {
        DamageScenarios.TirePressureLeak(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "Dégâts : déclenchement des fuites indépendant de la cadence (400, 1 000, 2 000 Hz, pic d'un pas)")]
    public void Damage_LeakTriggerIndependentOfRate()
    {
        DamageScenarios.LeakTriggerIndependentOfRate(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "Dégâts : deux chocs frontaux successifs à 30 km/h (géométrie de collision écrasée, second contact plus tard)")]
    public void Damage_SuccessiveFrontalImpacts()
    {
        DamageScenarios.SuccessiveFrontalImpacts(TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
