using RacingGame.Physics.Track;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Contrôles portés de Registres/FfbPhysicsChecks.cs (plan 126).</summary>
public sealed class FfbPhysicsTests
{
    [Fact(DisplayName = "Porsche 992 GT3 R : couple FFB en virage lent sur asphalte sec à 400 Hz")]
    public void FfbPhysicsScenarios_ConstantRadius_Sec()
    {
        new FfbPhysicsScenarios(TestVehicles.Specs(TestVehicles.ReferenceId), null, 400).ConstantRadius(SurfaceType.TarmacDry, 24f, 11.5f);
    }

    [Fact(DisplayName = "Porsche 992 GT3 R : couple FFB en virage lent sur asphalte mouillé à 400 Hz")]
    public void FfbPhysicsScenarios_ConstantRadius_Mouille()
    {
        new FfbPhysicsScenarios(TestVehicles.Specs(TestVehicles.ReferenceId), null, 400).ConstantRadius(SurfaceType.TarmacWet, 24f, 8.5f);
    }

    [Fact(DisplayName = "Porsche 992 GT3 R : écrêtage du couple FFB en virage rapide à 400 Hz")]
    public void FfbPhysicsScenarios_FastCornerClipping()
    {
        new FfbPhysicsScenarios(TestVehicles.Specs(TestVehicles.ReferenceId), null, 400).FastCornerClipping();
    }

    [Fact(DisplayName = "Porsche 992 GT3 R : couple FFB au début de dérive du train arrière à 400 Hz")]
    public void FfbPhysicsScenarios_RearSlipOnset()
    {
        new FfbPhysicsScenarios(TestVehicles.Specs(TestVehicles.ReferenceId), null, 400).RearSlipOnset();
    }

    [Fact(DisplayName = "Porsche 992 GT3 R : le couple physique de l’avant annonce le sous-virage sur sec")]
    public void FfbPhysicsScenarios_UndersteerAnticipation_Sec()
    {
        new FfbPhysicsScenarios(TestVehicles.Specs(TestVehicles.ReferenceId), null, 400).UndersteerAnticipation(SurfaceType.TarmacDry, 24f, 11.5f);
    }

    [Fact(DisplayName = "Porsche 992 GT3 R : le couple physique de l’avant annonce le sous-virage sur mouillé")]
    public void FfbPhysicsScenarios_UndersteerAnticipation_Mouille()
    {
        new FfbPhysicsScenarios(TestVehicles.Specs(TestVehicles.ReferenceId), null, 400).UndersteerAnticipation(SurfaceType.TarmacWet, 24f, 8.5f);
    }

    [Fact(DisplayName = "Porsche 992 GT3 R : rappel du décrochage de l’arrière moins de 150 ms après +1° (gauche)")]
    public void FfbPhysicsScenarios_RearBreakawayCue_Gauche()
    {
        new FfbPhysicsScenarios(TestVehicles.Specs(TestVehicles.ReferenceId), null, 400).RearBreakawayCue(1f);
    }

    [Fact(DisplayName = "Porsche 992 GT3 R : rappel du décrochage de l’arrière moins de 150 ms après +1° (droite)")]
    public void FfbPhysicsScenarios_RearBreakawayCue_Droite()
    {
        new FfbPhysicsScenarios(TestVehicles.Specs(TestVehicles.ReferenceId), null, 400).RearBreakawayCue(-1f);
    }

    [Fact(DisplayName = "Porsche 992 GT3 R : composante longitudinale du freinage sans ABS nulle sans frein et active au-delà du glissement de saturation")]
    public void FfbPhysicsScenarios_LongitudinalSlipVibration()
    {
        new FfbPhysicsScenarios(TestVehicles.Specs(TestVehicles.ReferenceId), null, 400).LongitudinalSlipVibration();
    }

    [Fact(DisplayName = "Porsche 992 GT3 R : composantes verticale et longitudinale immobiles voiture arrêtée")]
    public void FfbPhysicsScenarios_CuesSilentAtStandstill()
    {
        new FfbPhysicsScenarios(TestVehicles.Specs(TestVehicles.ReferenceId), null, 400).CuesSilentAtStandstill();
    }

    [Fact(DisplayName = "Porsche 992 GT3 R : FFB en physique pure, efforts longitudinaux (blocage, ABS, patinage) : contenu fréquentiel du couple physique à 400 Hz")]
    public void FfbPhysicsScenarios_LongitudinalPhysicalFelt()
    {
        FfbPhysicsScenarios.LongitudinalPhysicalFelt(TestVehicles.Specs(TestVehicles.ReferenceId), null);
    }

    [Fact(DisplayName = "manifeste : la clé physics.steering.cues supprimée est refusée avec un renvoi à la spécification")]
    public void File_ReadAllText()
    {
        string json = File.ReadAllText(TestPaths.VehicleManifest(TestVehicles.ReferenceId)).Replace("\"steering\": {", "\"steering\": { \"cues\": { \"roadLongitudinalShare\": 1 },");
        try
        {
            VehicleConfigLoader.LoadPackage(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)));
            throw new InvalidOperationException("le manifeste avec physics.steering.cues devait être refusé");
        }
        catch (InvalidDataException ex) when (ex.Message.Contains("physics.steering.cues") && ex.Message.Contains("docs/force-feedback.md")) { }
    }

    [Fact(DisplayName = "Porsche 992 GT3 R : FFB en physique pure, alignement Mz(α) jusqu’à la limite avant")]
    public void FfbPhysicsScenarios_AlignmentTorqueAB()
    {
        new FfbPhysicsScenarios(TestVehicles.Specs(TestVehicles.ReferenceId), null, 400).AlignmentTorqueAB();
    }

    [Fact(DisplayName = "Porsche 992 GT3 R : FFB en physique pure, contre-braquage spontané du décrochage arrière (gauche)")]
    public void FfbPhysicsScenarios_SpontaneousCounterSteer_Gauche()
    {
        new FfbPhysicsScenarios(TestVehicles.Specs(TestVehicles.ReferenceId), null, 400).SpontaneousCounterSteer(1f);
    }

    [Fact(DisplayName = "Porsche 992 GT3 R : FFB en physique pure, contre-braquage spontané du décrochage arrière (droite)")]
    public void FfbPhysicsScenarios_SpontaneousCounterSteer_Droite()
    {
        new FfbPhysicsScenarios(TestVehicles.Specs(TestVehicles.ReferenceId), null, 400).SpontaneousCounterSteer(-1f);
    }

    [Fact(DisplayName = "Porsche 992 GT3 R : composantes cohérentes entre 400 et 2 000 Hz")]
    public void FfbPhysicsScenarios_ComponentsAcrossRates()
    {
        FfbPhysicsScenarios.ComponentsAcrossRates(TestVehicles.Specs(TestVehicles.ReferenceId), null);
    }
}
