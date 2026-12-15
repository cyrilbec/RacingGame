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

/// <summary>Contrôles de groupe motopropulseur : frottements, wastegate, push-to-pass, hybride, freins.</summary>
internal static class PowertrainChecks
{
    public static void Register(SuiteContext c)
    {
            // Plan 112, prompt 01 : écrits avant le code, ils échouent tant que l'API des prompts 03 à 07 manque (API absente : …).
            c.Run("rotors : précession des roues sous lacet imposé (Σ I·ω·Ω) et pivot de direction", () => RotorGyroScenarios.WheelPrecession(c.LoadSpecs(c.PorscheConfigPath)));
            c.Run("rotors : réaction du moteur au point mort (−I_e·α_e, premier pas)", () => RotorGyroScenarios.EngineReaction(c.LoadSpecs(c.PorscheConfigPath)));
            c.Run("rotors : 0 octet alloué par pas (roues et moteur en rotation)", () => RotorGyroScenarios.NoAllocation(c.LoadSpecs(c.PorscheConfigPath)));
            c.Run("moteur : frottements, M1 FMEP et couple de frottement (4,194 L, 2000 et 9000 tr/min)", PowertrainPhysicsScenarios.FrictionM1);
            c.Run("moteur : frottements, M2 pompage à gaz fermés (26,700 N·m)", PowertrainPhysicsScenarios.FrictionM2);
            c.Run("moteur : frottements, M4 combustion coupée (-124,817 N·m)", PowertrainPhysicsScenarios.FrictionM4);
            c.Run("moteur : frottements, manifeste du bloc friction", () => PowertrainPhysicsScenarios.FrictionManifest(c.PackagesDirectory));
            c.Run("moteur : wastegate, T1 cibles de pression selon le régime et le push-to-pass", PowertrainPhysicsScenarios.WastegateT1);
            c.Run("moteur : wastegate, T2 fraction d'un pas (0,0016653)", PowertrainPhysicsScenarios.WastegateT2);
            c.Run("moteur : wastegate, manifeste du bloc turbo", () => PowertrainPhysicsScenarios.WastegateManifest(c.PackagesDirectory));
            c.Run("moteur : push-to-pass, P1 quota après 10 s actives", PowertrainPhysicsScenarios.PushToPassP1);
            c.Run("moteur : push-to-pass, P2 activation refusée sans quota", PowertrainPhysicsScenarios.PushToPassP2);
            c.Run("moteur : push-to-pass, P3 délai de réactivation", PowertrainPhysicsScenarios.PushToPassP3);
            c.Run("moteur : push-to-pass, manifeste du bloc pushToPass", () => PowertrainPhysicsScenarios.PushToPassManifest(c.PackagesDirectory));
            c.Run("hybride : H1 déploiement à 11000 tr/min", PowertrainPhysicsScenarios.HybridH1);
            c.Run("hybride : H2 récupération à 6000 tr/min", PowertrainPhysicsScenarios.HybridH2);
            c.Run("hybride : H3 borne basse de l'énergie", PowertrainPhysicsScenarios.HybridH3);
            c.Run("hybride : H4 batterie pleine, aucune récupération", PowertrainPhysicsScenarios.HybridH4);
            c.Run("hybride : H5 bilan d'énergie d'un cycle de 20 s", PowertrainPhysicsScenarios.HybridH5);
            c.Run("hybride : manifeste du bloc hybrid", () => PowertrainPhysicsScenarios.HybridManifest(c.PackagesDirectory));
            c.Run("freins : thermique, B1 bilan de chaleur du disque", PowertrainPhysicsScenarios.BrakeB1);
            c.Run("freins : thermique, B2 couple selon la température", PowertrainPhysicsScenarios.BrakeB2);
            c.Run("freins : thermique, B4 refroidissement par le vent, jamais sous l'ambiante", PowertrainPhysicsScenarios.BrakeB4);
            c.Run("freins : thermique, manifeste du bloc brakes.thermal", () => PowertrainPhysicsScenarios.BrakeManifest(c.PackagesDirectory));
    }
}
