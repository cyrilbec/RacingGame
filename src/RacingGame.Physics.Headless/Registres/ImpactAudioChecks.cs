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

/// <summary>Contrôles de chocs, d'audio, de suspension, de contrat de véhicule et de parc.</summary>
internal static class ImpactAudioChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("chocs de carrosserie : fenêtre, réfractaire, frottement, zones, 400 et 1000 Hz, allocations", ChassisImpactScenarios.Verify);
        c.Run("chocs de roue : butée, retombée, vibreur, réfractaire, 400 et 1000 Hz, allocations", WheelImpactScenarios.Verify);
        c.Run("rayon par essieu : hauteur de roue au repos, roue libre à 30 m/s, valeur par défaut et refus (Porsche 992 GT3 R)", () => WheelRadiusScenarios.Verify(c.PorscheConfigPath));
        c.Run("rayon par essieu : frontière (SessionInfo avant 0,3175, vitesse angulaire publiée v/(R−δ/3) à 20 m/s, repli par essieu)", () => WheelRadiusScenarios.VerifyFrontier(c.PorscheConfigPath));
        c.Run("contrat des véhicules : chaque package se charge, se pose, accélère, freine, tourne, couple FFB borné", () => VehicleContractScenarios.Verify(c.PackagesDirectory));
        c.Run("carrossage : poussée active en mode physicsModel (quatre voitures, ΔFy avec et sans clés, anciennes clés refusées)", () => CarrossageScenarios.Verify(c.PackagesDirectory));
        foreach (string folder in VehiclePackages.PackageFolders(c.PackagesDirectory))
            c.Run($"Empreinte du mode nouveau au bit près : {Path.GetFileName(folder)}, 400 et 1 000 Hz, dix manœuvres", () => SolverFingerprintScenarios.VerifyNewModel(folder, c.UpdateFingerprints));
        PhysiqueModeleScenarios.Register(c.Run, c.PackagesDirectory, c.Sebring);
        ParcCouverture.Register(c.Run, c.PackagesDirectory);
        ParcIndyCar.Register(c.Run, c.PackagesDirectory);
    }
}
