using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Invariants portés de Registres/ImpactAudioChecks.cs (plan 127).</summary>
public sealed class InvariantsImpactAudioTests
{
    [Fact(DisplayName = "rayon par essieu : hauteur de roue au repos, roue libre à 30 m/s, valeur par défaut et refus (Porsche 992 GT3 R)")]
    public void WheelRadiusScenarios_Verify()
    {
        WheelRadiusScenarios.Verify(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "rayon par essieu : frontière (SessionInfo avant 0,3175, vitesse angulaire publiée v/(R−δ/3) à 20 m/s, repli par essieu)")]
    public void WheelRadiusScenarios_VerifyFrontier()
    {
        WheelRadiusScenarios.VerifyFrontier(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "physique : V2 coin sans amortissement : périodes propres 346,43 et 55,05 ms (400, 1 000, 2 000 Hz)")]
    public void PhysiqueModeleScenarios_V2()
    {
        PhysiqueAnalytique.V2();
        PhysiqueModeleScenarios.V2Mesure();
    }

    [Fact(DisplayName = "physique : T12 post-pic continu : l'effort ne chute pas de 30 % en passant u = 1, il descend avec la vitesse de glissement en excès")]
    public void PhysiqueModeleScenarios_T12PostPic()
    {
        PhysiqueModeleScenarios.T12PostPic();
    }

    [Fact(DisplayName = "parc : états jante : G_j entre carcasse et jante, Σ C T conservé, jante vers l'air τ = C/G")]
    public void ParcEtats_PS2()
    {
        ParcEtats.PS2();
    }

    [Fact(DisplayName = "parc : états thermique conservatif : système isolé à 30 °C, Σ C T constant")]
    public void ParcAnalytique_P2()
    {
        ParcCouverture.Reference(ParcAnalytique.P2, ParcEtats.P2);
    }

    [Fact(DisplayName = "parc : monte diagonaux : carcasse plus souple (σ × 1/0,6), poussée de carrossage plus forte")]
    public void ParcAnalytique_MO1()
    {
        ParcCouverture.Reference(ParcAnalytique.MO1, () => ParcMontes.MO1(TestPaths.Vehicles));
    }
}
