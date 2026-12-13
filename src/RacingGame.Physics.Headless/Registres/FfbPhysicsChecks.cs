using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Headless;
using RacingGame.Physics.Track;
using RacingGame.Controls.DirectInput;
using RacingGame.Session;
using RacingGame.Audio;

namespace RacingGame.Physics.Headless.Registres;

/// <summary>Contrôles du retour de force issus de la physique (Porsche 992 et textures).</summary>
internal static class FfbPhysicsChecks
{
    public static void Register(SuiteContext c, FfbPhysicsTrace? ffbTrace)
    {

            // Construit au premier contrôle qui le demande : l'enregistrement ne charge rien.
            Lazy<FfbPhysicsScenarios> lazyPorsche = new(() => new(c.LoadSpecs(c.PorscheConfigPath), ffbTrace, 400));
            FfbPhysicsScenarios porsche() => lazyPorsche.Value;
            c.RunTuned("Porsche 992 GT3 R : couple FFB en virage lent sur asphalte sec à 400 Hz",
                () => porsche().ConstantRadius(SurfaceType.TarmacDry, 24f, 11.5f));
            c.RunTuned("Porsche 992 GT3 R : couple FFB en virage lent sur asphalte mouillé à 400 Hz",
                () => porsche().ConstantRadius(SurfaceType.TarmacWet, 24f, 8.5f));
            c.RunTuned("Porsche 992 GT3 R : écrêtage du couple FFB en virage rapide à 400 Hz", () => porsche().FastCornerClipping());
            c.Run("Porsche 992 GT3 R : couple FFB au début de dérive du train arrière à 400 Hz", () => porsche().RearSlipOnset());
            c.Run("Porsche 992 GT3 R : le couple physique de l’avant annonce le sous-virage sur sec",
                () => porsche().UndersteerAnticipation(SurfaceType.TarmacDry, 24f, 11.5f));
            c.Run("Porsche 992 GT3 R : le couple physique de l’avant annonce le sous-virage sur mouillé",
                () => porsche().UndersteerAnticipation(SurfaceType.TarmacWet, 24f, 8.5f));
            c.Run("Porsche 992 GT3 R : rappel du décrochage de l’arrière moins de 50 ms après +1° (gauche)", () => porsche().RearBreakawayCue(1f));
            c.Run("Porsche 992 GT3 R : rappel du décrochage de l’arrière moins de 50 ms après +1° (droite)", () => porsche().RearBreakawayCue(-1f));
            c.Run("Porsche 992 GT3 R : composante longitudinale du freinage sans ABS nulle sans frein et active au-delà du glissement de saturation", () => porsche().LongitudinalSlipVibration());
            c.Run("Porsche 992 GT3 R : composantes verticale et longitudinale immobiles voiture arrêtée", () => porsche().CuesSilentAtStandstill());
            foreach (float kmh in new[] { 50f, 150f, 250f })
                c.Run($"Porsche 992 GT3 R : volant lâché sans oscillation entretenue à {kmh:F0} km/h", () => porsche().ReleasedWheelStability(kmh));
            foreach (float kmh in new[] { 50f, 150f, 250f })
                c.Run($"Porsche 992 GT3 R : volant lâché stable par la mécanique de direction seule (le processeur n’ajoute plus rien) à {kmh:F0} km/h",
                    () => porsche().ReleasedWheelMechanicsOnly(kmh));
            c.Run("Porsche 992 GT3 R : mesure de la voie physique de l’ABS (niveaux 2, 8, 12 et 0, sec et mouillé)",
                () => FfbPhysicsScenarios.AbsPhysicalPathMeasurement(c.LoadSpecs(c.PorscheConfigPath), ffbTrace));
            c.Run("Porsche 992 GT3 R : ABS ressenti au volant (niveaux 2, 8, 12 et 0, arrêtée, 400, 800, 1 000 et 2 000 Hz)",
                () => FfbPhysicsScenarios.AbsFeltAtWheel(c.LoadSpecs(c.PorscheConfigPath), ffbTrace));
            c.Run("Porsche 992 GT3 R : FFB en physique pure, efforts longitudinaux (blocage, ABS, patinage) : contenu fréquentiel du couple physique à 400 Hz",
                () => FfbPhysicsScenarios.LongitudinalPhysicalFelt(c.LoadSpecs(c.PorscheConfigPath), ffbTrace));
            c.Run("manifeste : la clé physics.steering.cues supprimée est refusée avec un renvoi à la spécification", () =>
            {
                string json = File.ReadAllText(c.PorscheConfigPath).Replace("\"steering\": {", "\"steering\": { \"cues\": { \"roadLongitudinalShare\": 1 },");
                try
                {
                    VehicleConfigLoader.LoadPackage(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)));
                    throw new InvalidOperationException("le manifeste avec physics.steering.cues devait être refusé");
                }
                catch (InvalidDataException ex) when (ex.Message.Contains("physics.steering.cues") && ex.Message.Contains("docs/force-feedback.md")) { }
            });
            c.Run("Porsche 992 GT3 R : FFB en physique pure, partition exacte du couple (latéral, vertical, longitudinal)", () => porsche().TorquePartition());
            c.Run("Porsche 992 GT3 R : FFB en physique pure, alignement Mz(α) jusqu’à la limite avant", () => porsche().AlignmentTorqueAB());
            c.Run("Porsche 992 GT3 R : FFB en physique pure, contre-braquage spontané du décrochage arrière (gauche)", () => porsche().SpontaneousCounterSteer(1f));
            c.Run("Porsche 992 GT3 R : FFB en physique pure, contre-braquage spontané du décrochage arrière (droite)", () => porsche().SpontaneousCounterSteer(-1f));
            c.Run("Porsche 992 GT3 R : garde de pureté du FFB, consigne = NominalGain × T + mécanique de direction", () => porsche().PurityReport());
            c.Run("Porsche 992 GT3 R : garde de pureté du FFB, linéarité des curseurs et consigne nulle à l’arrêt", () => porsche().PuritySliders());
            c.Run("Porsche 992 GT3 R : référence « physique seule » du FFB, rapport des écarts par manœuvre (version actuelle contre physique seule)", () => porsche().PhysicsOnlyReferenceReport());
            c.Run("Porsche 992 GT3 R : composantes cohérentes entre 400 et 2 000 Hz",
                () => FfbPhysicsScenarios.ComponentsAcrossRates(c.LoadSpecs(c.PorscheConfigPath), ffbTrace));
            foreach (string textureVehicle in new[] { c.ReferenceVehicle, "porsche_992_gt3_cup", c.SecondVehicle, "indycar_2026_road" })
                c.Run($"texture FFB : {textureVehicle} : allègement, ripage et volant lâché (rapport)",
                    () => new FfbPhysicsScenarios(c.LoadSpecs(c.VehicleManifest(textureVehicle)), ffbTrace, 1000).TextureReport());
    }
}
