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
            c.Run("rotors : 0 octet alloué par pas (roues et moteur en rotation)", () => RotorGyroScenarios.NoAllocation(c.LoadSpecs(c.PorscheConfigPath)));
            c.Run("moteur : frottements, M1 FMEP et couple de frottement (4,194 L, 2000 et 9000 tr/min)", PowertrainPhysicsScenarios.FrictionM1);
            c.Run("moteur : frottements, M2 pompage à gaz fermés (26,700 N·m)", PowertrainPhysicsScenarios.FrictionM2);
            c.Run("moteur : frottements, M4 combustion coupée (-124,817 N·m)", PowertrainPhysicsScenarios.FrictionM4);
            c.Run("moteur : wastegate, T2 fraction d'un pas (0,0016653)", PowertrainPhysicsScenarios.WastegateT2);
            c.Run("moteur : push-to-pass, P1 quota après 10 s actives", PowertrainPhysicsScenarios.PushToPassP1);
            c.Run("moteur : push-to-pass, P2 activation refusée sans quota", PowertrainPhysicsScenarios.PushToPassP2);
            c.Run("moteur : push-to-pass, P3 délai de réactivation", PowertrainPhysicsScenarios.PushToPassP3);
            c.Run("freins : thermique, B1 bilan de chaleur du disque", PowertrainPhysicsScenarios.BrakeB1);
            c.Run("freins : thermique, B4 refroidissement par le vent, jamais sous l'ambiante", PowertrainPhysicsScenarios.BrakeB4);
    }
}
