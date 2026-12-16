using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/RubberSurfaceChecks.cs (plan 126).</summary>
public sealed class RubberSurfaceTests
{
    [Fact(DisplayName = "gomme : format, interpolation, adhérence et publication")]
    public void RubberScenarios_Verify()
    {
        RubberScenarios.Verify();
    }

    [Fact(DisplayName = "surfaces : catalogue, bornes et matériaux")]
    public void SurfaceCatalogScenarios_Verify()
    {
        SurfaceCatalogScenarios.Verify(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "surfaces : requête de sol à plusieurs niveaux (pont) et vibreur posé sur l'asphalte")]
    public void TrackMultiLevelScenarios_Verify()
    {
        TrackMultiLevelScenarios.Verify();
    }

    [Fact(DisplayName = "sol meuble : arrêt, enfoncement, échouage et glisse (Porsche 992)")]
    public void SoilScenarios_Verify()
    {
        SoilScenarios.Verify(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "sol meuble : texture et chasse du retour de force (Porsche 992)")]
    public void OffTrackFfbScenarios_Verify()
    {
        OffTrackFfbScenarios.Verify(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "surfaces : contamination et bilan de dépôt")]
    public void OffTrackGripScenarios_Contamination()
    {
        OffTrackGripScenarios.Contamination();
    }

    [Fact(DisplayName = "autobloquant à rampes : formule")]
    public void RampLsdScenarios_Formula()
    {
        RampLsdScenarios.Formula();
    }

    [Fact(DisplayName = "transmission : différentiels (précharge, visco-coupleur)")]
    public void TransmissionAuditScenarios_Differentials()
    {
        TransmissionAuditScenarios.Differentials();
    }

    [Fact(DisplayName = "transmission : constantes de pilotage du manifeste")]
    public void TransmissionAuditScenarios_Tuning()
    {
        TransmissionAuditScenarios.Tuning(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "transmission : rayon des roues motrices dans la boîte")]
    public void TransmissionAuditScenarios_GearboxDrivenRadius()
    {
        TransmissionAuditScenarios.GearboxDrivenRadius(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "direction : courbe d'assistance du manifeste")]
    public void TransmissionAuditScenarios_SteeringAssist()
    {
        TransmissionAuditScenarios.SteeringAssist(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "pont bloque : formule")]
    public void SpoolDifferentialScenarios_Formula()
    {
        SpoolDifferentialScenarios.Formula();
    }

    [Fact(DisplayName = "pont bloque : manifeste")]
    public void SpoolDifferentialScenarios_Manifest()
    {
        SpoolDifferentialScenarios.Manifest(TestPaths.VehicleManifest("2024_porsche_992_gt3_r"));
    }

    [Fact(DisplayName = "banc de limite : déterminisme, pneu synthétique, signes et mesures finies")]
    public void LimitBenchScenarios_Invariants()
    {
        LimitBenchScenarios.Invariants(HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)));
    }

    [Fact(DisplayName = "différentiel IndyCar : blocage AR sous gaz et au lever de pied conforme à rF2")]
    public void IndyCarDifferentialScenarios_Verify()
    {
        IndyCarDifferentialScenarios.Verify(HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest("indycar_2026_road")));
    }

    [Fact(DisplayName = "direction IndyCar : rapport réel conforme au manifeste et poids du volant sans assistance")]
    public void IndyCarSteeringScenarios_Verify()
    {
        IndyCarSteeringScenarios.Verify(HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest("indycar_2026_road")));
    }

    [Fact(DisplayName = "cibles : fichiers valides, uniques, sourcés")]
    public void CalibrationTargetScenarios_Invariants()
    {
        CalibrationTargetScenarios.Invariants();
    }

    [Fact(DisplayName = "calibrage : bandes bloquantes (rapport strict, toutes les voitures)")]
    public void CalibrationTargetScenarios_BlockingBands()
    {
        CalibrationQss.LoadStage ??= () => HarnessLoader.LoadStage(Path.Combine(TestPaths.Content, "stages"), "sebring");
        CalibrationTargetScenarios.BlockingBands(TestPaths.Vehicles);
    }

    public static IEnumerable<object[]> LimitBenchScenarios_VerifyCas() => new[] { TestVehicles.ReferenceId, TestVehicles.SecondId, "porsche_992_gt3_cup" }.Select(id => new object[] { id });

    [Theory(DisplayName = "banc de limite : {0}")]
    [MemberData(nameof(LimitBenchScenarios_VerifyCas))]
    public void LimitBenchScenarios_Verify(string limitId)
    {
        LimitBenchScenarios.Verify(limitId, HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(limitId)));
    }

    public static IEnumerable<object[]> LimitBenchScenarios_StraightNoiseCas() => new[] { TestVehicles.ReferenceId, "porsche_992_gt3_cup" }.Select(id => new object[] { id });

    [Theory(DisplayName = "retour de force : ligne droite et arrêt sans vibration de la mécanique de direction (angle à ±1 pas de codeur, {0})")]
    [MemberData(nameof(LimitBenchScenarios_StraightNoiseCas))]
    public void LimitBenchScenarios_StraightNoise(string noiseVehicle)
    {
        LimitBenchScenarios.StraightNoise(HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(noiseVehicle)));
    }

    public static IEnumerable<object[]> PowertrainBench_ReportCas() => new[] { TestVehicles.ReferenceId, TestVehicles.SecondId, "porsche_992_gt3_cup", "indycar_2026_road" }.Select(id => new object[] { id });

    [Theory(DisplayName = "calibrage groupe motopropulseur : {0} : bancs G1-G6, H, B1-B3, D1 (sortie résumée, mesures finies)")]
    [MemberData(nameof(PowertrainBench_ReportCas))]
    public void PowertrainBench_Report(string id)
    {
        PowertrainBench.Report(id, HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(id)));
    }
}

/// <summary>Contrôles à mesure d'allocation de Registres/RubberSurfaceChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class RubberSurfaceAllocationsTests
{
    [Fact(DisplayName = "gomme : déterminisme du solveur")]
    public void RubberScenarios_Determinism()
    {
        RubberScenarios.Determinism(TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
