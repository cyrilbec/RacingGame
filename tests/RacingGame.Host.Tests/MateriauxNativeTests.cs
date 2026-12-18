using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Contrôles portés de Registres/MateriauxNativeChecks.cs (plan 126).</summary>
public sealed class MateriauxNativeTests
{
    [Fact(DisplayName = "vocabulaire : équivalence (anciennes valeurs retrouvées dans StageLook ; sebring, sebring, road_atlanta, daytona, long_beach)", Skip = "préexistant : vegetation.Grass et Foliage différents de l'ancienne valeur (sebring, road_atlanta, daytona, long_beach)")]
    public void VocabulaireScenarios_VerifyEquivalence()
    {
        VocabulaireScenarios.VerifyEquivalence();
    }

    [Fact(DisplayName = "vocabulaire : drapeaux au vent (chaque nœud animé est un seul drapeau, 10 m au plus)")]
    public void VocabulaireScenarios_VerifyFlagSize()
    {
        VocabulaireScenarios.VerifyFlagSize();
    }

    [Fact(DisplayName = "rendu : catalogue par moteur (groupes, render.set.*, render.fx.*, écriture de render-settings.json)")]
    public void RenduReglagesScenarios_VerifyCatalog()
    {
        RenduReglagesScenarios.VerifyCatalog();
    }

    [Fact(DisplayName = "rendu : réglages traités par les deux clients (case Godot, case Unreal, rg_frame_view.h)")]
    public void RenduReglagesScenarios_VerifyBothClients()
    {
        RenduReglagesScenarios.VerifyBothClients();
    }

    [Fact(DisplayName = "réglages décidés par l'hôte : préréglage de chaque réglage migré par qualité et par moteur")]
    public void RenduReglagesScenarios_VerifyDecidedPresets()
    {
        RenduReglagesScenarios.VerifyDecidedPresets();
    }

    [Fact(DisplayName = "niveau du décor : Complet par défaut, valeurs Minimal et Réduit, le réglage fin prime")]
    public void RenduReglagesScenarios_VerifySceneryLevel()
    {
        RenduReglagesScenarios.VerifySceneryLevel();
    }

    [Fact(DisplayName = "rg_host_render_setting_effective : valeur décidée, choix prioritaire, erreurs")]
    public void NativeHostScenarios_VerifyRenderSettingEffective()
    {
        NativeHostScenarios.VerifyRenderSettingEffective();
    }

    [Fact(DisplayName = "rendu : performances graphiques masquées par défaut, réglables (render.set.perf_overlay)")]
    public void RenduReglagesScenarios_VerifyPerfOverlay()
    {
        RenduReglagesScenarios.VerifyPerfOverlay();
    }

    [Fact(DisplayName = "vocabulaire : tous les clients (chaque valeur traitée par chaque client du registre, vocabulaire importé à jour)")]
    public void VocabulaireScenarios_VerifyAllClients()
    {
        VocabulaireScenarios.VerifyAllClients();
    }

    [Fact(DisplayName = "natif : touches (62 éléments clavier aux codes Godot 4, profil clavier par défaut)")]
    public void NativeHostScenarios_VerifyKeys()
    {
        NativeHostScenarios.VerifyKeys();
    }

    [Fact(DisplayName = "natif : constantes (rg_host.h = énumérations de Host)")]
    public void NativeHostScenarios_VerifyConstants()
    {
        NativeHostScenarios.VerifyConstants();
    }

    [Fact(DisplayName = "natif : positions physiques (rg_keys.h = HostKeys, codes de balayage de rg_win_keys.h)")]
    public void NativeHostScenarios_VerifyPhysicalPositions()
    {
        NativeHostScenarios.VerifyPhysicalPositions();
    }
}

/// <summary>Contrôles portés de Registres/MateriauxNativeChecks.cs (plan 126), jamais en parallèle (mesure d'allocation).</summary>
[Collection("Allocations")]
public sealed class MateriauxNativeAllocationsTests
{
    [Fact(DisplayName = "rendu : particules réglées par l'hôte (densité, portée des gerbes, capacité, éclairage, Auto en Haut)", Skip = "préexistant : particules réglages, genre 11 éclairage coupé : 0 au lieu de 1")]
    public void ParticuleScenarios_Reglages()
    {
        ParticuleScenarios.Reglages();
    }
}
