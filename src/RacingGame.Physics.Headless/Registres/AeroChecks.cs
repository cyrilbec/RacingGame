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

/// <summary>Contrôles aérodynamiques (appui, sillage, roue libre, calibrage).</summary>
internal static class AeroChecks
{
    public static void Register(SuiteContext c)
    {
            c.Run("aérodynamique GT3 : rake, décrochage, roulis, braquage et saut",
                () => AeroScenarios.GroundEffect(c.LoadSpecs(c.PorscheConfigPath)));
            c.Run("aérodynamique active : DRS, reset, convergence et allocations",
                () => AeroScenarios.ActiveAndRealtime(c.LoadSpecs(c.PorscheConfigPath)));
    }
}
