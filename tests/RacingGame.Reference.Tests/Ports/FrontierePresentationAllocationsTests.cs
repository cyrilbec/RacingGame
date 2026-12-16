using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot B portés de Registres/FrontierePresentationChecks.cs (plan 127) : Équivalences de la frontière qui lisent les allocations.</summary>
[Collection("Allocations")]
public sealed class FrontierePresentationAllocationsTests
{
    [Fact(DisplayName = "fonctionnalités : désactivées (adversaires, eau, saisons, billes, oiseaux, audio, traces, dégâts éteints : aucun module composé, 0 octet par Tick, blocs à default, solveur identique à la session aux modules de présentation allumés)")]
    public void FonctionnalitesDesactiveesScenarios_Verify()
    {
        FonctionnalitesDesactiveesScenarios.Verify();
    }

    [Fact(DisplayName = "frontière : équivalence gomme et eau (textures publiées contre FoldRubber et FoldWater, taille et format, maillage prêt, Tick sans allocation)")]
    public void FrontiereGommeScenarios_Verify()
    {
        FrontiereGommeScenarios.Verify();
    }

    [Fact(DisplayName = "frontière : équivalence entrées (actions, caméra libre, ancrages, pose affichée, vitesse, rejeu, file d'événements, jumelles par réflexion ; 0 octet par appel)")]
    public void FrontiereEntreesScenarios_Verify()
    {
        FrontiereEntreesScenarios.Verify();
    }
}
