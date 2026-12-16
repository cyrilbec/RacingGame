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

/// <summary>Contrôles de fonctionnalités, d'équivalences, de vent, de présentation et de scène.</summary>
internal static class FrontierePresentationChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("frontière : rejeu refusé au lancement (erreur rendue par la session, aucun processus démarré)", FrontiereRejeuScenarios.LancementRefuse);
    }
}
