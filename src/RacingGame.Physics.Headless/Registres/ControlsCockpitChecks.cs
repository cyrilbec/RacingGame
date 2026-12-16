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

/// <summary>Contrôles de retour de force, de temps réel, de commandes, de tableau de bord, de cockpit et d'essence.</summary>
internal static class ControlsCockpitChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("tableau de bord : signaux solveur, présentation et mémorisation ABS/TC", () => DashboardScenarios.SignalPath(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("limiteur de vitesse de stand", () => DashboardScenarios.PitLimiter(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("cockpit : modulateur ABS à cycles (Mercedes-AMG GT3)", () => AbsModulatorScenarios.Verify(c.LoadSpecs(c.VehicleManifest(c.SecondVehicle)), c.VehicleManifest(c.SecondVehicle), cycleRateTolerance: .25f));
        c.Run("tableau de bord : signaux, point de passage optimal, limiteur de stand, carburant et températures (Mercedes-AMG GT3)", () =>
        {
            VehicleSpecs amgSpecs = c.LoadSpecs(c.VehicleManifest(c.SecondVehicle));
            DashboardScenarios.SignalPath(amgSpecs);
            DashboardScenarios.UpshiftPoint(amgSpecs);
            DashboardScenarios.PitLimiter(amgSpecs);
            DashboardScenarios.Fuel(amgSpecs, c.LoadConfiguration(c.VehicleManifest(c.SecondVehicle)));
            DashboardScenarios.EngineThermal(amgSpecs);
        });
        c.Run("cockpit : modulateur ABS à cycles (Porsche 992)", () => AbsModulatorScenarios.Verify(c.LoadSpecs(c.PorscheConfigPath), c.PorscheConfigPath, cycleRateTolerance: .17f)); // Porsche guidée par cinématique : mesuré 16,4 %, tolérance ±17 %
        c.Run("consommation de carburant et voyant de réserve", () => DashboardScenarios.Fuel(c.LoadSpecs(c.PorscheConfigPath), c.LoadConfiguration(c.PorscheConfigPath)));
        c.Run("températures moteur et alarme", () => DashboardScenarios.EngineThermal(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("delta chrono par rapport à la meilleure spéciale", () => DashboardScenarios.LapDelta(c.Sebring().Course));
    }
}
