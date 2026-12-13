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

/// <summary>Contrôles visuels par véhicule, d'essuie-glaces et de pare-brise.</summary>
internal static class VisualWiperChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("déformations de pneus : visual.tireDeformation du vehicle.json (Mercedes-AMG GT3)", () =>
            TireDeformationScenarios.Configuration(c.VehicleManifest(c.SecondVehicle)));
        c.Run("rétroviseur central : visual.centerMirrorMode (défaut mirror, camera lu, valeur invalide rejetée, Porsche = mirror)", () =>
            VehicleContractScenarios.CenterMirrorMode(c.VehicleManifest(c.ReferenceVehicle)));
        c.Run("habitacle sombre : visual.cabinLighting (Porsche lue, absente = pas de sonde, défauts, valeurs invalides rejetées)", () =>
            VehicleContractScenarios.CabinLighting(c.VehicleManifest(c.ReferenceVehicle)));
        c.Run("contrat manifeste : visual.hoodCamera (bloc complet du contrat lu, défauts partiels, sans mount, bornes refusées dont mount.pitchHz 200)", () =>
            VehicleContractScenarios.HoodCamera(c.VehicleManifest(c.ReferenceVehicle)));
        c.Run("peluche capybara : visual.keychain du vehicle.json (Porsche, absente, désactivée, surcharges invalides)", () =>
            KeychainScenarios.Configuration(c.VehicleManifest(c.ReferenceVehicle)));
        c.Run("rétroviseur central : visual.centerMirrorMode (Mercedes-AMG GT3 = mirror)", () =>
            VehicleContractScenarios.CenterMirrorMode(c.VehicleManifest(c.SecondVehicle)));
        c.Run("habitacle sombre : visual.cabinLighting (Mercedes-AMG GT3)", () =>
            VehicleContractScenarios.CabinLighting(c.VehicleManifest(c.SecondVehicle)));
        c.Run("support de caméra capot : réponse, signes, bras de levier, moyenne d'image, robustesse", HoodMountScenarios.Verify);
        c.Run("peluche capybara : visual.keychain et visual.nodes du vehicle.json (Mercedes-AMG GT3)", () =>
            KeychainScenarios.Configuration(c.VehicleManifest(c.SecondVehicle)));
        c.Run("essuie-glace : repos, contact permanent sur la vitre, vent de travers, accélérations", () =>
        {
            WiperScenarios.ParkedAndStationary();
            WiperScenarios.StaysOnGlass();
            WiperScenarios.CrosswindAndLateralForce();
            WiperScenarios.BumpAndDeterminism();
        });
        c.Run("essuie-glaces : moteur, tringlerie, parking, intermittent, balayage, deux balais, Off = passif", WiperSystemScenarios.MotorAndLinkage);
        c.Run("essuie-glaces : frottement (repos, vitesse, adhérence-glissement, décollage, indépendance, sans allocation)", WiperSystemScenarios.Friction);
        c.Run("essuie-glaces : données du moteur (rotor, courant, événements)", WiperSystemScenarios.MotorData);
        c.Run("pare-brise mouillé : couverture, essuyage, décrochage par le vent, frottement des balais sur vitre mouillée, séchage", WindscreenScenarios.Verify);
        c.Run("pare-brise : glissement des gouttes (vitesse, vent, mouvements de la caisse)", WindscreenScenarios.VerifyDrops);
        c.Run("gerbe : pare-brise reçu", WindscreenDropScenarios.SprayReceived);
        c.Run("pare-brise : eau poussée par les balais (charge, dépôt, traces, remplissage)", WindscreenScenarios.VerifyBlades);
        c.Run("pare-brise simulé : impacts", WindscreenDropScenarios.Impacts);
        c.Run("pare-brise simulé : adhérence et gravité", WindscreenDropScenarios.AdhesionAndGravity);
        c.Run("pare-brise simulé : traînée et écoulement", WindscreenDropScenarios.DragAndFlow);
        c.Run("pare-brise simulé : inertie et vibrations", WindscreenDropScenarios.InertiaAndVibrations);
        c.Run("pare-brise simulé : coalescence", WindscreenDropScenarios.Coalescence);
        c.Run("pare-brise simulé : budget", WindscreenDropScenarios.Budget);
        c.Bench("pare-brise simulé : budget : durée", CostBench.Windscreen);
        c.Run("pare-brise simulé : film et sillages", WindscreenDropScenarios.FilmAndTrails);
        c.Run("pare-brise simulé : balai", WindscreenDropScenarios.Blade);
        c.Run("essuie-glaces : session physique (mode de la commande, balais publiés, file audio, 400 et 2000 Hz, replay)", WiperSystemScenarios.Session);
        c.Run("essuie-glaces : son (silence, porte, tentative, borne, déterminisme, extérieur, sifflement, frottement, clac, allocation, audio.wipers, runtime)", () =>
            WiperAudioScenarios.Verify(c.VehicleManifest(c.ReferenceVehicle)));
        c.Run("pluie : son (silence au sec, niveau croissant, toit, déterminisme, gerbe des pneus, crissement mouillé, balais sans broutement, runtime, allocation)", RainAudioScenarios.Verify);
        c.Run("crissement des pneus : silence en appui tenu, crissement en sortie large, composés, mappage, bloc squeal refusé (Porsche 992 GT3 R)", () =>
            TireSquealScenarios.Verify(c.VehicleManifest(c.ReferenceVehicle)));
        c.Run("crissement des pneus : silence en appui tenu, crissement en sortie large, composés (Mercedes-AMG GT3)", () =>
            TireSquealScenarios.Verify(c.VehicleManifest(c.SecondVehicle), shared: false));
        c.Run("essuie-glaces : audio.wipers du vehicle.json (Mercedes-AMG GT3, absente = silence, valeurs physiques exclues)", () =>
            WiperAudioScenarios.Verify(c.VehicleManifest(c.SecondVehicle), shared: false));
        c.Run("essuie-glaces : visual.wipers du vehicle.json (Porsche, absente, 0 et 5 balais, champs inconnus, ancienne forme)", () =>
            WiperSystemScenarios.Manifest(c.VehicleManifest(c.ReferenceVehicle), WiperSystemScenarios.PorscheBlades));
        c.Run("essuie-glaces : visual.wipers du vehicle.json (Mercedes-AMG GT3 : deux balais, pivots WiperPivot et WiperPivot2)", () =>
            WiperSystemScenarios.Manifest(c.VehicleManifest(c.SecondVehicle), WiperSystemScenarios.AmgBlades));
    }
}
