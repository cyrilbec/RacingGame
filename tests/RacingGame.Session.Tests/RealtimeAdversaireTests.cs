using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Contrôles portés de Registres/RealtimeAdversaireChecks.cs (plan 126).</summary>
public sealed class RealtimeAdversaireTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "Fréquence FFB : ForceFeedbackRate, défaut, liste, rejets, fréquence effective et FollowsBatches")]
    public void FfbRateScenarios_Rate()
    {
        FfbRateScenarios.Rate();
    }
}

/// <summary>Contrôles à mesure d'allocation de Registres/RealtimeAdversaireChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class RealtimeAdversaireAllocationsTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "grappes : règle de fusion (six cas numériques)")]
    public void ParallelismeScenarios_ClusterRule()
    {
        ParallelismeScenarios.ClusterRule();
    }

    [Fact(DisplayName = "adversaires parallèles : 0 octet par lot (31 adversaires, 4 travailleurs)")]
    public void ParallelismeScenarios_NoAllocation()
    {
        ParallelismeScenarios.NoAllocation(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "adversaires parallèles : défaillance au plus petit indice (adversaires 7 et 3 non finis, même message qu'en série)")]
    public void ParallelismeScenarios_FaultLowestIndex()
    {
        ParallelismeScenarios.FaultLowestIndex(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "instantané : piste et chrono (eau, gomme, StageTiming)")]
    public void SnapshotScenarios_TrackAndTiming()
    {
        SnapshotScenarios.TrackAndTiming();
    }

    [Fact(DisplayName = "instantané : session avec deux adversaires (aller-retour au bit, taille)")]
    public void AdversairesScenarios_Snapshot()
    {
        AdversairesScenarios.Snapshot(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "trafic : cadence 20 Hz à 400, 800, 1 000 et 2 000 Hz")]
    public void WildlifeTrafficScenarios_Cadence()
    {
        WildlifeTrafficScenarios.Cadence(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "trafic : non configuré null, empreinte identique au bit et 0 octet par pas")]
    public void WildlifeTrafficScenarios_Untouched()
    {
        WildlifeTrafficScenarios.Untouched(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "adversaires : coût par voiture (0, 1, 5 et 15 adversaires, µs par pas, sans seuil)")]
    public void AdversairesScenarios_Cost()
    {
        AdversairesScenarios.Cost(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "adversaires : charge à 31 adversaires (1 000 et 2 000 Hz, % du budget, sans seuil)")]
    public void AdversairesScenarios_Load()
    {
        AdversairesScenarios.Load(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "adversaires : feu stop (frein 0,5 allume, frein 0 éteint, après 10 pas)")]
    public void AdversairesScenarios_BrakeLight()
    {
        AdversairesScenarios.BrakeLight(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(Skip = "contacts par la connexion : prompt 05", DisplayName = "collisions : choc frontal (10 m/s face à face, quantité de mouvement, séparation = e × approche, interpénétration)")]
    public void CollisionsScenarios_HeadOn()
    {
        CollisionsScenarios.HeadOn(TestVehicles.Specs(TestVehicles.ReferenceId), TestVehicles.Specs(TestVehicles.SecondId));
    }

    [Fact(DisplayName = "collisions : zéro allocation (5 voitures en contact)")]
    public void CollisionsScenarios_NoAllocation()
    {
        CollisionsScenarios.NoAllocation(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(Skip = "contacts par la connexion : prompt 05", DisplayName = "collisions : poussée de 5 s (interpénétration bornée par la tolérance de ChassisContactModel)")]
    public void CollisionsScenarios_LongPush()
    {
        CollisionsScenarios.LongPush(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "collisions : énergie cinétique jamais augmentée par un contact (chocs obliques, restitution 1, contacts multiples)")]
    public void CollisionsScenarios_EnergyNeverIncreases()
    {
        CollisionsScenarios.EnergyNeverIncreases();
    }

    [Fact(DisplayName = "collisions : au-delà de huit contacts, les plus profonds sont gardés (ordre des sphères sans effet)")]
    public void CollisionsScenarios_DeepestContactsKept()
    {
        CollisionsScenarios.DeepestContactsKept();
    }
}
