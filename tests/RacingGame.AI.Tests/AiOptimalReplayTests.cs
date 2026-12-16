using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Contrôles portés de Registres/AiOptimalReplayChecks.cs (plan 126).</summary>
public sealed class AiOptimalReplayTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "IA : couloir roulable (boucle, spéciale en ligne, matériaux autorisés)")]
    public void AiDriverScenarios_VerifyCorridors()
    {
        AiDriverScenarios.VerifyCorridors();
    }

    [Fact(DisplayName = "gomme : tour de référence le long d'un mur proche de l'axe")]
    public void RubberBaselineScenarios_VerifyWallClearance()
    {
        RubberBaselineScenarios.VerifyWallClearance(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "IA : profil de vitesse, tours de l’ovale pour chaque véhicule, déterminisme, rythme, ligne décalée, spéciale en ligne")]
    public void AiDriverScenarios_ProfileAndLaps()
    {
        (string Id, VehicleSpecs Specs)[] vehicles = VehiclePackages.PackageFolders(TestPaths.Vehicles)
            .Select(folder => (Id: Path.GetFileName(folder), Specs: TestVehicles.Specs(Path.GetFileName(folder))))
            .OrderBy(vehicle => vehicle.Id != TestVehicles.ReferenceId).ThenBy(vehicle => vehicle.Id, StringComparer.Ordinal).ToArray();
        AiDriverScenarios.VerifyProfile(AiDriverScenarios.CapabilityOf(vehicles[0].Id, vehicles[0].Specs));
        AiDriverScenarios.VerifyLaps(vehicles);
    }

    [Fact(DisplayName = "IA : continuité du braquage (le volant ne fait pas d’à-coups au passage des nœuds de la ligne)")]
    public void AiDriverScenarios_VerifySteeringSmoothness()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        AiDriverScenarios.VerifySteeringSmoothness(TestVehicles.ReferenceId, in specs);
    }

    [Fact(DisplayName = "IA : limites de piste (Strict, Curbs, Free, marge d’une demi-largeur de voiture) et coefficients de vitesse du profil")]
    public void OptimalLapScenarios_VerifyLimitsAndScale()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        OptimalLapScenarios.VerifyLimitsAndScale(TestVehicles.ReferenceId, in specs);
    }

    [Fact(DisplayName = "IA : ligne au chrono (bornes du couloir, pente, boucle refermée, premier nœud d’une spéciale, déterminisme, plafond)")]
    public void OptimalLapScenarios_VerifyLineOptimizer()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        OptimalLapScenarios.VerifyLineOptimizer(TestVehicles.ReferenceId, in specs);
    }

    [Fact(DisplayName = "IA : chrono optimal sur l’ovale (valide, jamais plus lent que le régulier, plus rapide, échauffement, rejeu exact)")]
    public void OptimalLapScenarios_VerifyStageOval()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        OptimalLapScenarios.VerifyStage("ovale", SyntheticStage.Oval(), TestVehicles.ReferenceId, in specs, minimumGainFraction: .04, loops: 1);
    }

    [Fact(DisplayName = "IA : chrono optimal sur la spéciale en ligne (valide, jamais plus lent que le régulier, plus rapide, rejeu exact)")]
    public void OptimalLapScenarios_VerifyStageChicane()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        OptimalLapScenarios.VerifyStage("spéciale en ligne", SyntheticStage.Chicane(), TestVehicles.ReferenceId, in specs, minimumGainFraction: .02, loops: 0);
    }

    [Fact(DisplayName = "IA : chrono optimal, mêmes options et même tour (parallèle ou séquentiel, graine), budget et repli sur le tour régulier")]
    public void OptimalLapScenarios_VerifyDeterminismAndBudget()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        OptimalLapScenarios.VerifyDeterminismAndBudget(TestVehicles.ReferenceId, in specs);
    }

    [Fact(DisplayName = "IA : chrono optimal en limites strictes (marge d’une demi-largeur de voiture, ligne et trajectoire dans le couloir)")]
    public void OptimalLapScenarios_VerifyStrictLimits()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        OptimalLapScenarios.VerifyStrictLimits(TestVehicles.ReferenceId, in specs);
    }

    [Fact(DisplayName = "tour optimal : fichiers à jour (empreinte des .optimal.json hors Sebring)")]
    public void TourOptimalScenarios_VerifyUpToDate()
    {
        TourOptimalScenarios.VerifyUpToDate(Stages, TestPaths.Vehicles);
    }
}
