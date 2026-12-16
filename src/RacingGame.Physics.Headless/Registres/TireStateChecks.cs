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

/// <summary>Contrôles de thermique, d'émissions, de gerbe, de plats de pneu, de présentation et de mouvements.</summary>
internal static class TireStateChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("échauffement de la bande au freinage et en virage (Porsche 992)", () =>
        {
            TireThermalScenarios.BrakingHeat(c.LoadSpecs(c.PorscheConfigPath));
            TireThermalScenarios.CorneringHeat(c.LoadSpecs(c.PorscheConfigPath));
        });
        c.Run("thermique pneu : hystérésis (cas de référence 2787,5 W)", TireThermalModelScenarios.Hysteresis);
        c.Run("thermique pneu : pas à trois nœuds (cas de référence du contrat)", TireThermalModelScenarios.ThreeNodeStep);
        c.Run("thermique pneu : couvertures (départ à 80 °C, pression 1,893928 bar)", TireThermalModelScenarios.Blankets);
        c.Run("thermique pneu : sans bloc identique (l'ancien chemin ignore l'hystérésis)", TireThermalModelScenarios.NoBlockIdentical);
        c.Run("thermique pneu : chauffe sur Sebring (départ à froid, 3 tours d'échauffement)", () =>
            TireWarmupScenarios.Sebring(c.Sebring(), c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle)), c.ReferenceVehicle));
        c.Run("thermique pneu : couvertures en session (80 °C au départ, 25 °C sans)", () =>
            TireWarmupScenarios.BlanketsInSession(c.VehicleManifest(c.ReferenceVehicle)));
        c.Run("courbes du modèle de pneu à brosses : Fy, Mz, glissement combiné (Porsche 992)", () =>
            TireBrushScenarios.Curves(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("température, pression, usure spatiale et allocations du modèle de pneu", DynamicsScenarios.SpatialTireState);
        c.Run("brosse discrétisée : adhérence stationnaire et chasse", BrosseDiscretiseeScenarios.StationaryAndTrail);
        c.Run("brosse discrétisée : cadences 400 à 4 000 Hz", BrosseDiscretiseeScenarios.RateConsistency);
        c.Run("brosse discrétisée : marche arrière", BrosseDiscretiseeScenarios.Reverse);
        c.Run("brosse discrétisée : cas de référence du prototype", BrosseDiscretiseeScenarios.PrototypeCases);
        c.Run("brosse discrétisée : finitude", BrosseDiscretiseeScenarios.Finiteness);
        c.Run("brosse discrétisée : ondulation de Mz", BrosseDiscretiseeScenarios.MomentRipple);
        c.Run("brosse discrétisée : copie d'état au bit", BrosseDiscretiseeScenarios.BitwiseStateCopy);
        c.Run("brosse discrétisée : zéro allocation", BrosseDiscretiseeScenarios.ZeroAllocation);
        c.Run("brosse parasite : pas d'alternance de Fx et Mz au-delà du pic (rampe et départs à froid)", BrosseParasiteScenarios.NoAlternation);
        foreach (string liftVehicle in new[] { c.ReferenceVehicle, "porsche_992_gt3_cup", c.SecondVehicle, "indycar_2026_road" })
            c.Run($"lever de pied : virage stabilisé, {liftVehicle}", () => LiftOffScenarios.Report(liftVehicle, c.LoadSpecs(c.VehicleManifest(liftVehicle)), enforce: true));
        c.Run("roulement : décélération en roue libre = Crr·g (point mort, sans aéro)", () => RollingScenarios.FreeRollDeceleration(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("roulement : rayon de roulement effectif R − δ/3 en roulement libre", () => RollingScenarios.EffectiveRollingRadius(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("pression : lois MF 6.1", BrosseDiscretiseeScenarios.PressureLaws);
        c.Run("pression : couple de colonne et pression (Porsche 992 GT3 R)",
            () => BrosseDiscretiseeScenarios.ColumnTorqueAgainstPressure(c.LoadSpecs(c.PorscheConfigPath), null));
        c.Run("émissions : roulage sec, blocage et ABS (Porsche 992)", () => TireEmissionScenarios.Tarmac(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("émissions : burnout à l’arrêt (Porsche 992)", () => TireEmissionScenarios.Burnout(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("émissions : mouillé, vapeur et gerbe (Porsche 992)", () => TireEmissionScenarios.Wet(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("émissions : patinage mouillé, vapeur (Porsche 992)", () => TireEmissionScenarios.WetSpin(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("émissions : gravier et terre (Porsche 992)", () => TireEmissionScenarios.Soils(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("émissions : roue en l’air, reset, déterminisme et zéro allocation (Porsche 992)", () => TireEmissionScenarios.State(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("émissions : publication des compteurs (Porsche 992)", () => TireEmissionScenarios.Publication(c.LoadSpecs(c.PorscheConfigPath)));
        foreach (string costVehicle in new[] { c.ReferenceVehicle, "porsche_992_gt3_cup", c.SecondVehicle, "indycar_2026_road" })
            foreach (int costHz in new[] { 1000, 2000 })
                c.Bench($"coût du pas par voiture : moyenne et 99e centile, {costVehicle}, {costHz} Hz", () => CostBench.StepCostPerCar(c.LoadSpecs(c.VehicleManifest(costVehicle)), costHz));
        c.Bench("émissions : coût à 4 000 Hz (Porsche 992)", () => CostBench.Emissions(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("gerbe : répartition", SprayPlumeScenarios.Split);
        c.Run("gerbe : bouffées et concentration", SprayPlumeScenarios.PuffsAndConcentration);
        c.Run("gerbe : pare-brise", SprayPlumeScenarios.Windscreen);
        c.Run("gerbe : déterminisme et zéro allocation", SprayPlumeScenarios.DeterminismAndAllocation);
        c.Run("gerbe : publication des adversaires", () => SprayPlumeScenarios.Publication(c.LoadSpecs(c.PorscheConfigPath)));

        c.Run("plats de pneu : état, formation, absence de motif au roulement, lecture et validation", TireFlatSpotScenarios.State);
        c.Run("plats de pneu : formation au blocage (Porsche 992)", () => TireFlatSpotScenarios.Lockup(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("plats de pneu : valeurs livrées de la Porsche (blocage de 0,5 s et de 1,5 s)", () => TireFlatSpotScenarios.LockupShipped(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("plats de pneu : zéro allocation par pas à 4 000 Hz (Porsche 992)", () => TireFlatSpotScenarios.StepAllocation(c.LoadSpecs(c.PorscheConfigPath)));
        c.Bench("plats de pneu : coût par pas à 4 000 Hz (Porsche 992)", () => CostBench.FlatSpot(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("plats de pneu : charge au roulement (Porsche 992)", () => TireFlatSpotScenarios.RollingLoad(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("plats de pneu : ressenti au volant et dans l’habitacle (Porsche 992)", () => TireFlatSpotScenarios.SteeringCue(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("interpolation entre publications espacées", PresentationScenarios.SpacedPublications);
        c.Run("rejeu en pause : l'horloge de présentation et la rotation des roues s'arrêtent", PresentationScenarios.PausedClockStopsAdvancing);
        c.Run("mouvement de caisse : repos, accélération et validité", VehicleBodyMotionScenarios.RestAndAcceleration);
        c.Run("transmission et interpolation de la déflexion des pneus", PresentationScenarios.TireDeflectionPresentation);
        c.Run("transmission du plat de pneu à la présentation", PresentationScenarios.TireFlatSpotPresentation);
        c.Run("émissions : transmission à la présentation sans interpolation", PresentationScenarios.TireEmissionPresentation);
        c.Run("émissions : conversion des compteurs en particules (reste, plafond, remise de référence)", PresentationScenarios.EmissionParticleBudget);
        c.Run("transmission et interpolation des déformations de pneus (contrat)", TireDeformationScenarios.ContractInterpolation);
        c.Run("déformations de pneus : estimateur à brosses pur", TireDeformationScenarios.BrushEstimator);
        c.Run("déformations de pneus : publication du solveur (Porsche 992)", () => TireDeformationScenarios.SolverPublishes(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("déformations de pneus : moteur visuel seul (géométrie, invariants, continuité, gains, bornes, lissage)", TireDeformationScenarios.Visualizer);
        c.Run("déformations de pneus : visual.tireDeformation du vehicle.json (bloc complet, absent, clé inconnue, bornes)", () =>
            TireDeformationScenarios.Configuration(c.VehicleManifest(c.ReferenceVehicle)));
        c.Run("déformations de pneus : contours du HUD (même Displace que le pneu 3D, magnification, bornes)", TireDeformationScenarios.HudProfile);
        c.Run("réinitialisation de l’interpolation au changement d’essai", PresentationScenarios.AttemptChange);
        c.Run("mouvements de la tête du pilote : repos, freinage, virage, choc, bornes", () =>
        {
            DriverBodyScenarios.RestAndDirections();
            DriverBodyScenarios.BumpLimitAndSafety();
        });
        c.Run("filet de vitre : repos, virage, oscillation, ondulation, bornes", DriverBodyScenarios.WindowNetSway);
        c.Run("mouvement caméra : calcul (repos, directions, choc, intensité, cadence, zéro allocation)", CameraMotionScenarios.Verify);
        c.Run("mouvement caméra : hôte (décalage de pose par vue, intensité 0 au bit, habitacle stable sur terrain plat)", CameraMotionScenarios.VerifyHost);
        c.Run("peluche capybara : repos, virage, freinage, oscillation, fil détendu, vrille, contacts, reproductibilité", () =>
        {
            KeychainScenarios.RestAndDirections();
            KeychainScenarios.OscillationAndDamping();
            KeychainScenarios.SlackAndTightening();
            KeychainScenarios.TwistAndBounds();
            KeychainScenarios.ContactsAndDeterminism();
        });
    }
}
