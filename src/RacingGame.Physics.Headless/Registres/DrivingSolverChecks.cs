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
        c.Run("rampes clavier, marche arrière et délais au pas fixe", DrivingScenarios.KeyboardRampsAndReverse);
        c.Run("aide clavier selon la surface et fronts du volant", DrivingScenarios.KeyboardSurfaceAndWheelEdges);
        c.Run("direction clavier progressive à haute vitesse", DrivingScenarios.KeyboardSteeringIsProgressive);
        c.Run("plage de rotation base et angle mécanique par véhicule", DrivingScenarios.WheelRotationRangeAdaptsPerVehicle);
        c.Run("calage moteur : rapport engagé, frein tenu, embrayage relâché, sans gaz (Porsche 992)", () => EngineStallScenarios.BrakedWithClutchReleased(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("changement de rapport au volant avec convertisseur", DrivingScenarios.TorqueConverterShift);
        c.Run("commandes normalisées et transmission séquentielle", DrivingScenarios.ConfiguredSequential);
        c.Run("rétrogradage séquentiel jusqu’au neutre et à la marche arrière", DrivingScenarios.SequentialDownshiftToReverse);
        c.Run("transmission en H, diagnostic et reconnexion", DrivingScenarios.ConfiguredHPattern);
        c.Run("contrat du solveur natif : mesures de roue et couple de direction", () => SolverContractScenarios.WheelAvailability(c.LoadSpecs(c.PorscheConfigPath), new FlatTrack(SurfaceType.TarmacDry)));
        c.Run("composition de session : pilote, injection, rejeu et fabrique", () => SessionCompositionScenarios.Verify(c.LoadConfiguration(c.PorscheConfigPath), c.LoadSpecs(c.PorscheConfigPath), c.Sebring()));
        c.Run("assemblage partagé de la piste et de la pose de départ", () => StageSetupScenarios.Verify(c.VehicleManifest, c.Sebring()));
        c.Run("terrain : requête par emprise identique au bit et majorant des hauteurs (sondes de caisse)", () => TerrainRegionScenarios.Verify(c.Sebring()));
        // « rejeu de la spéciale indépendant de la cadence de lecture » (StageReplayScenarios sur Sebring) : couvert par « sebring : franchissements… ».
    }
}
