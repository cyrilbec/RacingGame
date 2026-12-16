using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Tests les plus longs du palier unitaire, déplacés ici par le plan 127 (corps et libellés inchangés).</summary>
public sealed class LentsTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "IA : chrono optimal sur l’ovale (valide, jamais plus lent que le régulier, plus rapide, échauffement, rejeu exact)")]
    public void OptimalLapScenarios_VerifyStageOval()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        OptimalLapScenarios.VerifyStage("ovale", SyntheticStage.Oval(), TestVehicles.ReferenceId, in specs, minimumGainFraction: .04, loops: 1);
    }

    [Fact(DisplayName = "IA : chrono optimal, mêmes options et même tour (parallèle ou séquentiel, graine), budget et repli sur le tour régulier")]
    public void OptimalLapScenarios_VerifyDeterminismAndBudget()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        OptimalLapScenarios.VerifyDeterminismAndBudget(TestVehicles.ReferenceId, in specs);
    }

    [Fact(DisplayName = "frontière : équivalence chargement piste (longueur, points de contrôle, grilles de gomme et d'eau, maillage de superposition, météo programmée, composé)")]
    public void FrontiereChargementPisteScenarios_Verify()
    {
        FrontiereChargementPisteScenarios.Verify();
    }

    [Fact(DisplayName = "pause : échap (Running et Paused, Maj+Échap, jamais aux liaisons)")]
    public void PauseScenarios_Echap()
    {
        PauseScenarios.Echap();
    }

    [Fact(DisplayName = "oiseaux : circuits (cinq circuits : espèces de la recette, modèles, publication)")]
    public void OiseauxHoteScenarios_Circuits()
    {
        OiseauxHoteScenarios.Circuits();
    }

    [Fact(DisplayName = "barrières pneus : TireBarrierOptionOff")]
    public void TireBarrierOptionScenarios_Off()
    {
        TireBarrierOptionScenarios.Off(Path.Combine(Stages, "sebring"), HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)), TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "banc de limite : déterminisme, pneu synthétique, signes et mesures finies")]
    public void LimitBenchScenarios_Invariants()
    {
        LimitBenchScenarios.Invariants(HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(TestVehicles.ReferenceId)));
    }

    public static IEnumerable<object[]> LimitBenchScenarios_VerifyCas() => new[] { TestVehicles.ReferenceId, TestVehicles.SecondId, "porsche_992_gt3_cup" }.Select(id => new object[] { id });

    [Theory(DisplayName = "banc de limite : {0}")]
    [MemberData(nameof(LimitBenchScenarios_VerifyCas))]
    public void LimitBenchScenarios_Verify(string limitId)
    {
        LimitBenchScenarios.Verify(limitId, HarnessLoader.LoadConfiguration(TestPaths.VehicleManifest(limitId)));
    }

    [Fact(DisplayName = "pas léger : identique au bit à Step (dix manœuvres de l'empreinte, 400 et 1 000 Hz)")]
    public void PasLegerScenarios_Verify()
    {
        PasLegerScenarios.Verify(TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
