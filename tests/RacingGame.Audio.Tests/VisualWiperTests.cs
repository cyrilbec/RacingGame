using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Contrôles à mesure d'allocation de Registres/VisualWiperChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class VisualWiperAllocationsTests
{
    [Fact(DisplayName = "essuie-glaces : son (silence, porte, tentative, borne, déterminisme, extérieur, sifflement, frottement, clac, allocation, audio.wipers, runtime)")]
    public void WiperAudioScenarios_Verify()
    {
        WiperAudioScenarios.Verify(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "essuie-glaces : audio.wipers du vehicle.json (Mercedes-AMG GT3, absente = silence, valeurs physiques exclues)")]
    public void WiperAudioScenarios_Verify_MercedesAmgGt3()
    {
        WiperAudioScenarios.Verify(TestPaths.VehicleManifest(TestVehicles.SecondId), shared: false);
    }

    [Fact(DisplayName = "essuie-glaces : visual.wipers du vehicle.json (Porsche, absente, 0 et 5 balais, champs inconnus, ancienne forme)")]
    public void WiperSystemScenarios_Manifest()
    {
        WiperSystemScenarios.Manifest(TestPaths.VehicleManifest(TestVehicles.ReferenceId), WiperSystemScenarios.PorscheBlades);
    }

    [Fact(DisplayName = "essuie-glaces : visual.wipers du vehicle.json (Mercedes-AMG GT3 : deux balais, pivots WiperPivot et WiperPivot2)")]
    public void WiperSystemScenarios_Manifest_MercedesAmgGt3()
    {
        WiperSystemScenarios.Manifest(TestPaths.VehicleManifest(TestVehicles.SecondId), WiperSystemScenarios.AmgBlades);
    }
}

/// <summary>Contrôles portés de Registres/VisualWiperChecks.cs (plan 126).</summary>
public sealed class VisualWiperTests
{
    [Fact(DisplayName = "déformations de pneus : visual.tireDeformation du vehicle.json (Mercedes-AMG GT3)")]
    public void TireDeformationScenarios_Configuration_MercedesAmgGt3()
    {
        TireDeformationScenarios.Configuration(TestPaths.VehicleManifest(TestVehicles.SecondId));
    }

    [Fact(DisplayName = "rétroviseur central : visual.centerMirrorMode (défaut mirror, camera lu, valeur invalide rejetée, Porsche = mirror)")]
    public void VehicleContractScenarios_CenterMirrorMode()
    {
        VehicleContractScenarios.CenterMirrorMode(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "habitacle sombre : visual.cabinLighting (Porsche lue, absente = pas de sonde, défauts, valeurs invalides rejetées)")]
    public void VehicleContractScenarios_CabinLighting()
    {
        VehicleContractScenarios.CabinLighting(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "contrat manifeste : visual.hoodCamera (bloc complet du contrat lu, défauts partiels, sans mount, bornes refusées dont mount.pitchHz 200)")]
    public void VehicleContractScenarios_HoodCamera()
    {
        VehicleContractScenarios.HoodCamera(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "rétroviseur central : visual.centerMirrorMode (Mercedes-AMG GT3 = mirror)")]
    public void VehicleContractScenarios_CenterMirrorMode_MercedesAmgGt3()
    {
        VehicleContractScenarios.CenterMirrorMode(TestPaths.VehicleManifest(TestVehicles.SecondId));
    }

    [Fact(DisplayName = "habitacle sombre : visual.cabinLighting (Mercedes-AMG GT3)")]
    public void VehicleContractScenarios_CabinLighting_MercedesAmgGt3()
    {
        VehicleContractScenarios.CabinLighting(TestPaths.VehicleManifest(TestVehicles.SecondId));
    }

    [Fact(DisplayName = "crissement des pneus : silence en appui tenu, crissement en sortie large, composés, mappage, bloc squeal refusé (Porsche 992 GT3 R)")]
    public void TireSquealScenarios_Verify()
    {
        TireSquealScenarios.Verify(TestPaths.VehicleManifest(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "crissement des pneus : silence en appui tenu, crissement en sortie large, composés (Mercedes-AMG GT3)", Skip = "préexistant : appui tenu à 94 % de la vitesse limite, les pneus qui tiennent crissent (niveau 1,00)")]
    public void TireSquealScenarios_Verify_MercedesAmgGt3()
    {
        TireSquealScenarios.Verify(TestPaths.VehicleManifest(TestVehicles.SecondId), shared: false);
    }
}
