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
        c.Run("preuve : mesure d'allocation exacte sous collectes forcées par un autre fil (GC concurrente désactivée)", ProofInvarianceScenarios.AllocationMeasureUnderCollections);
        c.Run("preuve : empreinte d'une sortie indépendante de la culture d'affichage", ProofInvarianceScenarios.FingerprintIgnoresDisplayCulture);
        c.Run("dents : fréquence (pic à 74 Hz, amplitude, charge jamais nulle)", () => KerbTeethSolverScenarios.Frequence(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("dents : volant (raie 74 Hz du moment de pivot)", () => KerbTeethSolverScenarios.Volant(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("dents : stabilité (volant droit 2 s)", () => KerbTeethSolverScenarios.Stabilite(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("dents : sans fichier (état identique au bit)", () => KerbTeethSolverScenarios.SansFichier(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("dents : allocation (0 octet par pas)", () => KerbTeethSolverScenarios.Allocation(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("dalles : charge (raie 6,9 Hz, amplitude, charge jamais nulle)", () => SlabJointSolverScenarios.Charge(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("dalles : stabilité (volant droit 3 s)", () => SlabJointSolverScenarios.Stabilite(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("dalles : sans fichier (état identique au bit)", () => SlabJointSolverScenarios.SansFichier(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("dalles : allocation du pas (0 octet par pas)", () => SlabJointSolverScenarios.Allocation(c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle))));
        c.Run("drainage : carte de Sebring (chargement, cuvettes, dévers)", () => DrainageScenarios.Sebring(c.Sebring()));
        c.Run("eau sur la piste : bilan de masse, équilibre, cuvette, séchage, trajectoire des roues, états initiaux, déterminisme", TrackWaterScenarios.Verify);
        c.Run("eau sur la piste : zéro allocation de Step et du passage des roues", TrackWaterScenarios.Allocation);
        c.Bench("eau sur la piste : coût de Step et zéro allocation", CostBench.TrackWater);
        c.Run("oiseaux : allocation (20 groupes, 300 oiseaux, 32 voitures : 0 octet par Step + Evaluate)", BirdScenarios.Allocation);
        c.Bench("aérodynamique : sillage, coût de ComputeWakes avec 32 voitures (AVERT au-delà de 10 µs par pas)", () => AeroWakeCostBench.ComputeCost(c.LoadSpecs(c.PorscheConfigPath)));
        c.Bench("hôte : coût par module (séquence de référence, p99 et part du Tick par module ; AVERT au-delà du budget de HostFeatureEntry)", HoteBudgetScenarios.Bench);
        c.Bench("oiseaux : coût par image (1 Step + 1 Evaluate, AVERT au-delà de 0,2 ms)", BirdBench.Cost);
        c.Run("pneus pluie : composés par nom, grip sous I 50 et sur le sec, aquaplanage à 1,5 mm (Porsche)", () => WetTireScenarios.Verify("Porsche", c.PorscheConfigPath));
        c.Run("pneus pluie : composés par nom, grip sous I 50 et sur le sec, aquaplanage à 1,5 mm (Mercedes-AMG GT3)", () => WetTireScenarios.Verify("Mercedes-AMG GT3", c.VehicleManifest(c.SecondVehicle)));
        c.Run("IA mouillée : Sebring I 50 (slick, pneus pluie), profil sec inchangé, couple au volant sous 2 mm d'eau", () => WetAiScenarios.Verify(c.Sebring(), c.PorscheConfigPath, c.ReferenceVehicle));
        c.Run("météo et rejeu : averse x20 enregistrée puis rejouée (solveur et eau), replay sec sans champ, composé inconnu refusé", () => WeatherReplayScenarios.Verify(c.PorscheConfigPath));
    }
}
