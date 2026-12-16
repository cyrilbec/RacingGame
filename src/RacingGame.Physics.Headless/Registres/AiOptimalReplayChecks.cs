using RacingGame.Harness;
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

/// <summary>Contrôles de pas léger, d'IA, de tour optimal et de rejeu.</summary>
internal static class AiOptimalReplayChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("optimal : export piste (Sebring : nœuds du couloir Curbs, courbure intégrée 2π à 1 %, left > right)", () =>
        {
            VehicleSpecs specs = c.LoadSpecs(c.VehicleManifest(c.ReferenceVehicle));
            MltpExportScenarios.VerifyTrack(c.Sebring(), "sebring", in specs);
        });
        c.Run("Replay : aller-retour d’écriture et de lecture, toutes les commandes au bit près", ReplayScenarios.RoundTrip);
        c.Run("Replay : le décorateur d’enregistrement est transparent, la source rejoue pas à pas (Porsche 992)", () =>
            ReplayScenarios.RecorderIsTransparent(c.ReferenceVehicle, c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("Replay : un tour de l’ovale piloté par l’IA, écrit, relu et re-simulé à l’identique (Porsche 992)", () =>
            ReplayScenarios.DeterministicLap(c.ReferenceVehicle, c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("Replay : le décorateur d’enregistrement est transparent, la source rejoue pas à pas (Mercedes-AMG GT3)", () =>
            ReplayScenarios.RecorderIsTransparent(c.SecondVehicle, c.LoadSpecs(c.VehicleManifest(c.SecondVehicle))));
        c.Run("Replay : un tour de l’ovale piloté par l’IA, écrit, relu et re-simulé à l’identique (Mercedes-AMG GT3)", () =>
            ReplayScenarios.DeterministicLap(c.SecondVehicle, c.LoadSpecs(c.VehicleManifest(c.SecondVehicle))));
    }
}
