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

/// <summary>Contrôles de filtre, de preuve, de terrain (dents, dalles, drainage, eau), d'oiseaux, de coût et de pneus pluie.</summary>
internal static class TerrainWildlifeChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("filtre RG_ONLY : plusieurs fragments, casse ignorée, aucun contrôle retenu = échec", CheckFilterScenarios.Verify);
        c.Run("mode chantier : RunTuned rapporte sans échouer, Run échoue", TunedCheck.Verify);
        c.Run("preuve : mesure d'allocation exacte sous collectes forcées par un autre fil (GC concurrente désactivée)", ProofInvarianceScenarios.AllocationMeasureUnderCollections);
        c.Run("preuve : empreinte d'une sortie indépendante de la culture d'affichage", ProofInvarianceScenarios.FingerprintIgnoresDisplayCulture);
        c.Run("météo : échelle d'intensité, interpolation, préréglages, Random, validation, zéro allocation", WeatherScenarios.Verify);
        c.Run("dents : profil, valeurs de référence, bornes, allocation et coude", KerbTeethScenarios.Verify);
        c.Run("dents : revue (continuité à 22 mm, signe de la pente, cap en travers, cap dégénéré)", KerbTeethReviewScenarios.Verify);
        c.Run("dents : fréquence (pic à 74 Hz, amplitude, charge jamais nulle)", () => KerbTeethSolverScenarios.Frequence(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("dents : volant (raie 74 Hz du moment de pivot)", () => KerbTeethSolverScenarios.Volant(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("dents : stabilité (volant droit 2 s)", () => KerbTeethSolverScenarios.Stabilite(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("dents : sans fichier (état identique au bit)", () => KerbTeethSolverScenarios.SansFichier(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("dents : allocation (0 octet par pas)", () => KerbTeethSolverScenarios.Allocation(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("dents : sebring (champ chargé, contact et couverture aux milieux de bande)", () => KerbTeethScenarios.Sebring(c.StagesDirectory));
        c.Run("dents : long beach (champ chargé, contact, couverture, pas, hauteur et coude)", () => KerbTeethScenarios.LongBeach(c.StagesDirectory));
        c.Run("dents : road atlanta (champ chargé, contact, couverture, pas, hauteur et coude)", () => KerbTeethScenarios.RoadAtlanta(c.StagesDirectory));
        c.Run("dents : daytona (champ chargé, contact, couverture, pas, hauteur et coude)", () => KerbTeethScenarios.Daytona(c.StagesDirectory));
        c.Run("dalles : profil (valeurs de référence du contrat)", SlabJointScenarios.Profil);
        c.Run("dalles : lecture (bornes refusées)", SlabJointScenarios.Lecture);
        c.Run("dalles : allocation (0 octet sur 10 000 requêtes)", SlabJointScenarios.Allocation);
        c.Run("dalles : sebring (paquet chargé, chaque joint répond)", () => SlabJointScenarios.Sebring(c.StagesDirectory));
        c.Run("dalles : charge (raie 6,9 Hz, amplitude, charge jamais nulle)", () => SlabJointSolverScenarios.Charge(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("dalles : stabilité (volant droit 3 s)", () => SlabJointSolverScenarios.Stabilite(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("dalles : sans fichier (état identique au bit)", () => SlabJointSolverScenarios.SansFichier(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("dalles : allocation du pas (0 octet par pas)", () => SlabJointSolverScenarios.Allocation(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("drainage : format RWB1, cuvette synthétique, pentes et repli", DrainageScenarios.Verify);
        c.Run("drainage : carte de Sebring (chargement, cuvettes, dévers)", () => DrainageScenarios.Sebring(c.Sebring()));
        c.Run("eau sur la piste : bilan de masse, équilibre, cuvette, séchage, trajectoire des roues, états initiaux, déterminisme", TrackWaterScenarios.Verify);
        c.Run("eau sur la piste : température saisonnière (évaporation, chronologie)", SeasonTemperatureScenarios.Verify);
        c.Run("eau sur la piste : zéro allocation de Step et du passage des roues", TrackWaterScenarios.Allocation);
        c.Bench("eau sur la piste : coût de Step et zéro allocation", CostBench.TrackWater);
        c.Run("oiseaux : envol (voiture à 55 m/s, x entre -85 et -65 m, tous en vol après stagger + 0,2 s)", BirdScenarios.Envol);
        c.Run("oiseaux : passages à y = -100 (ni alerte ni envol) et y = -15 (alerte sans envol)", BirdScenarios.Passages);
        c.Run("oiseaux : fuite (1,5 s après l'envol, chaque oiseau au-delà de son point)", BirdScenarios.Fuite);
        c.Run("oiseaux : vent (déplacement moyen selon x plus faible avec 8 m/s de vent)", BirdScenarios.Vent);
        c.Run("oiseaux : retour (Calm avant calmMax + 25 s, points à 0,05 m, avec et sans alternate)", BirdScenarios.Retour);
        c.Run("oiseaux : accoutumance (3 envols de 60 s d'intervalle, h entre 0,3 et 0,6)", BirdScenarios.Accoutumance);
        c.Run("oiseaux : continuité (aucun saut > 0,4 m en 1/120 s, second passage à l'atterrissage compris)", BirdScenarios.Continuite);
        c.Run("oiseaux : déterminisme (bit à bit ; Evaluate et point de vue sans effet)", BirdScenarios.Determinisme);
        c.Run("oiseaux : densité Few et pluie à 90 %", BirdScenarios.DensiteEtPluie);
        c.Run("oiseaux : vol plané (toujours en vol, rayon et altitude)", BirdScenarios.VolPlane);
        c.Run("oiseaux : allocation (20 groupes, 300 oiseaux, 32 voitures : 0 octet par Step + Evaluate)", BirdScenarios.Allocation);
        c.Run("oiseaux : hôte (Sebring publie, Lod selon la distance, 0 allocation par Tick)", OiseauxHoteScenarios.Hote);
        c.Run("oiseaux : désactivés (None : ni file, ni publieur, tampon 0, vue identique au bit)", OiseauxHoteScenarios.Desactives);
        c.Run("oiseaux : circuits (cinq circuits : espèces de la recette, modèles, publication)", OiseauxHoteScenarios.Circuits);
        c.Run("oiseaux : rejeu (30, 60 et 144 Hz : mêmes envols aux mêmes instants)", OiseauxHoteScenarios.Rejeu);
        c.Run("oiseaux : vent (vent de la météo transmis à Step)", OiseauxHoteScenarios.Vent);
        c.Bench("aérodynamique : sillage, coût de ComputeWakes avec 32 voitures (AVERT au-delà de 10 µs par pas)", () => AeroWakeCostBench.ComputeCost(c.LoadSpecs(c.PorscheConfigPath)));
        c.Bench("hôte : coût par module (séquence de référence, p99 et part du Tick par module ; AVERT au-delà du budget de HostFeatureEntry)", HoteBudgetScenarios.Bench);
        c.Bench("oiseaux : coût par image (1 Step + 1 Evaluate, AVERT au-delà de 0,2 ms)", BirdBench.Cost);
        c.RunTuned("pneus pluie : composés par nom, grip sous I 50 et sur le sec, aquaplanage à 1,5 mm (Porsche)", () => WetTireScenarios.Verify("Porsche", c.PorscheConfigPath));
        c.RunTuned("pneus pluie : composés par nom, fenêtre de température après 120 s d'appui (Porsche)", () => WetTireScenarios.VerifyThermal("Porsche", c.PorscheConfigPath));
        c.RunTuned("pneus pluie : composés par nom, grip sous I 50 et sur le sec, aquaplanage à 1,5 mm (Mercedes-AMG GT3)", () => WetTireScenarios.Verify("Mercedes-AMG GT3", c.VehicleManifest(c.SecondVehicle)));
        c.Run("aquaplanage gradué : λ croît entre 0,5, 1,0 et 2,5 mm d'eau (saturation)", AquaplaningDepthScenarios.Verify);
        c.Run("IA mouillée : Sebring I 50 (slick, pneus pluie), profil sec inchangé, couple au volant sous 2 mm d'eau", () => WetAiScenarios.Verify(c.Sebring(), c.PorscheConfigPath, c.ReferenceVehicle));
        c.Run("météo et rejeu : averse x20 enregistrée puis rejouée (solveur et eau), replay sec sans champ, composé inconnu refusé", () => WeatherReplayScenarios.Verify(c.PorscheConfigPath));
    }
}
