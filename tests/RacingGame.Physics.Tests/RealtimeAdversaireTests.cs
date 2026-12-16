using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôles portés de Registres/RealtimeAdversaireChecks.cs (plan 126).</summary>
public sealed class RealtimeAdversaireTests
{
    [Fact(DisplayName = "instantané : écriture et lecture (StateWriter, StateReader, mode mesure, comparaison profonde)")]
    public void SnapshotScenarios_WriterAndReader()
    {
        SnapshotScenarios.WriterAndReader();
    }

    [Fact(DisplayName = "instantané : aller-retour au bit (Porsche 992, choc frontal, 1 000 pas après chargement)")]
    public void SnapshotScenarios_RoundTrip()
    {
        SnapshotScenarios.RoundTrip(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "instantané : tous les champs (comparaison profonde du solveur chargé)")]
    public void SnapshotScenarios_AllFields()
    {
        SnapshotScenarios.AllFields(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "adversaires : l'eau n'est avancée que par le solveur du joueur (AdvancesTrackState)")]
    public void AdversairesScenarios_WaterAdvancedByPlayerOnly()
    {
        AdversairesScenarios.WaterAdvancedByPlayerOnly(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "gomme et eau : portée d'accès (aucune cellule modifiée au-delà de AccessReachMeters)")]
    public void ParallelismeScenarios_AccessReach()
    {
        ParallelismeScenarios.AccessReach();
    }

    [Fact(DisplayName = "collisions : sans contact (à 200 m, identique au bit à voitures indépendantes)")]
    public void CollisionsScenarios_NoContact()
    {
        CollisionsScenarios.NoContact(TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}

/// <summary>Contrôles à mesure d'allocation de Registres/RealtimeAdversaireChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class RealtimeAdversaireAllocationsTests
{
    [Fact(DisplayName = "instantané : zéro allocation (1 000 couples SaveState/LoadState)")]
    public void SnapshotScenarios_NoAllocation()
    {
        SnapshotScenarios.NoAllocation(TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
