using RacingGame.Harness;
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

/// <summary>Contrôles de pas léger, d'IA, de tour optimal et de rejeu.</summary>
internal static class AiOptimalReplayChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("pas léger : identique au bit à Step (dix manœuvres de l'empreinte, 400 et 1 000 Hz)", () => PasLegerScenarios.Verify(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("session : pas léger identique au bit (joueur, 5 adversaires, essuie-glaces, 400, 1 000 et 2 000 Hz)", () => PasLegerScenarios.VerifySession(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("IA : couloir roulable (boucle, spéciale en ligne, matériaux autorisés)", AiDriverScenarios.VerifyCorridors);
        c.Run("gomme : tour de référence le long d'un mur proche de l'axe", () => RubberBaselineScenarios.VerifyWallClearance(c.LoadSpecs(c.PorscheConfigPath)));
        c.RunTuned("IA : profil de vitesse, tours de l’ovale pour chaque véhicule, déterminisme, rythme, ligne décalée, spéciale en ligne", () =>
        {
            (string Id, VehicleSpecs Specs)[] vehicles = VehiclePackages.PackageFolders(c.PackagesDirectory)
                .Select(folder => (Id: Path.GetFileName(folder), Specs: c.LoadSpecs(Path.Combine(folder, "vehicle.json"))))
                .OrderBy(vehicle => vehicle.Id != c.ReferenceVehicle).ThenBy(vehicle => vehicle.Id, StringComparer.Ordinal).ToArray();
            AiDriverScenarios.VerifyProfile(AiDriverScenarios.CapabilityOf(vehicles[0].Id, vehicles[0].Specs));
            AiDriverScenarios.VerifyLaps(vehicles);
        });
        c.Run("IA : continuité du braquage (le volant ne fait pas d’à-coups au passage des nœuds de la ligne)", () =>
        {
            VehicleSpecs specs = c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle));
            AiDriverScenarios.VerifySteeringSmoothness(c.ReferenceVehicle, in specs);
        });
        c.Run("IA : limites de piste (Strict, Curbs, Free, marge d’une demi-largeur de voiture) et coefficients de vitesse du profil", () =>
        {
            VehicleSpecs specs = c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle));
            OptimalLapScenarios.VerifyLimitsAndScale(c.ReferenceVehicle, in specs);
        });
        c.Run("IA : ligne au chrono (bornes du couloir, pente, boucle refermée, premier nœud d’une spéciale, déterminisme, plafond)", () =>
        {
            VehicleSpecs specs = c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle));
            OptimalLapScenarios.VerifyLineOptimizer(c.ReferenceVehicle, in specs);
        });
        c.Run("IA : chrono optimal sur l’ovale (valide, jamais plus lent que le régulier, plus rapide, échauffement, rejeu exact)", () =>
        {
            VehicleSpecs specs = c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle));
            OptimalLapScenarios.VerifyStage("ovale", SyntheticStage.Oval(), c.ReferenceVehicle, in specs, minimumGainFraction: .04, loops: 1);
        });
        c.Run("IA : chrono optimal sur la spéciale en ligne (valide, jamais plus lent que le régulier, plus rapide, rejeu exact)", () =>
        {
            VehicleSpecs specs = c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle));
            OptimalLapScenarios.VerifyStage("spéciale en ligne", SyntheticStage.Chicane(), c.ReferenceVehicle, in specs, minimumGainFraction: .02, loops: 0);
        });
        c.Run("IA : chrono optimal, mêmes options et même tour (parallèle ou séquentiel, graine), budget et repli sur le tour régulier", () =>
        {
            VehicleSpecs specs = c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle));
            OptimalLapScenarios.VerifyDeterminismAndBudget(c.ReferenceVehicle, in specs);
        });
        c.Run("IA : chrono optimal en limites strictes (marge d’une demi-largeur de voiture, ligne et trajectoire dans le couloir)", () =>
        {
            VehicleSpecs specs = c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle));
            OptimalLapScenarios.VerifyStrictLimits(c.ReferenceVehicle, in specs);
        });
        c.Run("tour optimal : fichiers à jour (empreinte des .optimal.json hors Sebring)", () => TourOptimalScenarios.VerifyUpToDate(c.StagesDirectory, c.PackagesDirectory));
        c.Run("optimal : export piste (Sebring : nœuds du couloir Curbs, courbure intégrée 2π à 1 %, left > right)", () =>
        {
            VehicleSpecs specs = c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle));
            MltpExportScenarios.VerifyTrack(c.Sebring(), "sebring", in specs);
        });
        c.Run("optimal : export identification (GT3 R : appui en v², skidpad avec maximum de Fy/Fz par essieu, g-g-v égal à MeasureEnvelope à 2 %)", () =>
        {
            VehicleSpecs specs = c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle));
            MltpExportScenarios.VerifyIdentification(c.ReferenceVehicle, in specs);
        });
        c.Run("Replay : aller-retour d’écriture et de lecture, toutes les commandes au bit près", ReplayScenarios.RoundTrip);
        c.Run("Replay : taille bornée d’un flux de 160 000 pas qui varient à chaque pas", ReplayScenarios.SizeBound);
        c.Run("Replay : le décorateur d’enregistrement est transparent, la source rejoue pas à pas (Porsche 992)", () =>
            ReplayScenarios.RecorderIsTransparent(c.ReferenceVehicle, c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("Replay : un tour de l’ovale piloté par l’IA, écrit, relu et re-simulé à l’identique (Porsche 992)", () =>
            ReplayScenarios.DeterministicLap(c.ReferenceVehicle, c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("Replay : le décorateur d’enregistrement est transparent, la source rejoue pas à pas (Mercedes-AMG GT3)", () =>
            ReplayScenarios.RecorderIsTransparent(c.SecondVehicle, c.LoadSpecs(c.VehicleManifest(c.SecondVehicle))));
        c.Run("Replay : un tour de l’ovale piloté par l’IA, écrit, relu et re-simulé à l’identique (Mercedes-AMG GT3)", () =>
            ReplayScenarios.DeterministicLap(c.SecondVehicle, c.LoadSpecs(c.VehicleManifest(c.SecondVehicle))));
        c.Run("Replay : fichiers tronqués, de signature ou de version fausse, altérés ou aux comptes incohérents refusés", ReplayScenarios.InvalidFiles);
        c.Run("Replay : compatibilité (exact, avertissement, refus)", ReplayScenarios.Compatibility);
    }
}
