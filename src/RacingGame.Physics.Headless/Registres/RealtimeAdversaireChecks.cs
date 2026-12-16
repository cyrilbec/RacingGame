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

/// <summary>Contrôles de boucle temps réel, de fréquence FFB, d'instantané, de trafic et d'adversaires.</summary>
internal static class RealtimeAdversaireChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("franchissements chronométrés et reset de la spéciale", () => new StageScenarios(c.Sebring().Course).CrossingsAndReset());
        c.Run("corridor et ordre des points de passage", () => new StageScenarios(c.Sebring().Course).CorridorAndCheckpointOrder());
        c.Run("adversaires : grille IA (5 adversaires à AiDriver derrière le joueur, 60 s, états finis, 3 à plus de 450 m et toutes à plus de 300 m)", () => AdversairesScenarios.AiGrid(c.LoadConfiguration(c.PorscheConfigPath), c.ReferenceVehicle, c.LoadSpecs(c.PorscheConfigPath), c.Sebring()));
    }
}
