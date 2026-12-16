using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/ImpactAudioChecks.cs (plan 126).</summary>
[Collection("Allocations")]
public sealed class ImpactAudioAllocationsTests
{
    [Fact(DisplayName = "cinématique de suspension : double triangle (parallélogramme, angles statiques, Ackermann, braquage induit, centre de roulis, leviers), dérivées, tables, zéro allocation")]
    public void SuspensionKinematics_Verify()
    {
        SuspensionKinematicsScenarios.Verify();
    }

    [Fact(DisplayName = "parc : états thermique à un nœud : τ 20 s, ΔT(20 s) 9,482 °C, identique sous-cadence")]
    public void Parc_ÉtatsThermique_P1()
    {
        ParcCouverture.Reference(ParcAnalytique.P1, ParcEtats.P1);
    }

    [Fact(DisplayName = "parc : états pression à chaud : 2,376 bar à 80 °C, 1,944 bar à 35 °C ambiants")]
    public void Parc_ÉtatsPression_P3()
    {
        ParcCouverture.Reference(ParcAnalytique.P3, () => ParcEtats.P3(TestPaths.Vehicles));
    }

    [Fact(DisplayName = "parc : états plat périodique : 2,0 mm à 0,2 MJ, 3,0 mm à 0,5 MJ, somme intégrée = somme des pas")]
    public void Parc_ÉtatsPlat_P4()
    {
        ParcCouverture.Reference(ParcAnalytique.P4, ParcEtats.P4);
    }
}
