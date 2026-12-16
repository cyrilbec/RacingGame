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
    }
}
