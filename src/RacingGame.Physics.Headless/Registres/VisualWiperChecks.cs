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
        c.Run("support de caméra capot : réponse, signes, bras de levier, moyenne d'image, robustesse", HoodMountScenarios.Verify);
        c.Run("essuie-glaces : moteur, tringlerie, parking, intermittent, balayage, deux balais, Off = passif", WiperSystemScenarios.MotorAndLinkage);
        c.Run("essuie-glaces : frottement (repos, vitesse, adhérence-glissement, décollage, indépendance, sans allocation)", WiperSystemScenarios.Friction);
        c.Run("essuie-glaces : données du moteur (rotor, courant, événements)", WiperSystemScenarios.MotorData);
        c.Run("pare-brise mouillé : couverture, essuyage, décrochage par le vent, frottement des balais sur vitre mouillée, séchage", WindscreenScenarios.Verify);
        c.Run("pare-brise : eau poussée par les balais (charge, dépôt, traces, remplissage)", WindscreenScenarios.VerifyBlades);
        c.Bench("pare-brise simulé : budget : durée", CostBench.Windscreen);
        c.Run("essuie-glaces : session physique (mode de la commande, balais publiés, file audio, 400 et 2000 Hz, replay)", WiperSystemScenarios.Session);
        c.Run("pluie : son (silence au sec, niveau croissant, toit, déterminisme, gerbe des pneus, crissement mouillé, balais sans broutement, runtime, allocation)", RainAudioScenarios.Verify);
    }
}
