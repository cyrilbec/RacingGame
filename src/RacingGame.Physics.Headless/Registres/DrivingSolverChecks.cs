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

/// <summary>Contrôles de conduite, de transmission et de contrat du solveur.</summary>
internal static class DrivingSolverChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("composition de session : pilote, injection, rejeu et fabrique", () => SessionCompositionScenarios.Verify(c.LoadConfiguration(c.PorscheConfigPath), c.LoadSpecs(c.PorscheConfigPath), c.Sebring()));
        // « rejeu de la spéciale indépendant de la cadence de lecture » (StageReplayScenarios sur Sebring) : couvert par « sebring : franchissements… ».
    }
}
