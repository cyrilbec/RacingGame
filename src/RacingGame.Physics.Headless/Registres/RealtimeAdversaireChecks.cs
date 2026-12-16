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
        c.Run("filtrage du reset et arrêt du thread temps réel", RealtimeLoopScenarios.ResetAndStop);
        c.Run("pause du chrono et reprise du couple au pas suivant", RealtimeLoopScenarios.PauseAndResume);
        c.Run("Rattrapage borné après un retard à 400 Hz", RealtimeLoopScenarios.CatchUpAfterLongStall);
        c.Run("Cadence physique à 400 Hz : fenêtre stable entre deux lectures", RealtimeLoopScenarios.MetricsReadsKeepCompletedWindow);
        c.Run("Fréquence physique 2 000 Hz : lots de 2 pas, cadencement en temps virtuel, replays 2 000 et 400 Hz (Porsche 992)", () => RealtimeLoopScenarios.Physics2000Hz(c.LoadSpecs(c.PorscheConfigPath)));
        c.Bench("Fréquence physique 2 000 Hz temps réel : 1 990 à 2 010 pas/s, aucun lot abandonné (Porsche 992)", () => RealtimeBench.Physics2000HzRealtime(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("fréquences configurées 400/800/1000/2000 Hz, temps, reset et pause", RealtimeLoopScenarios.ConfiguredRates);
        c.Run("Fréquence FFB : décimation à 360 Hz depuis 400 et 2 000 Hz (lots, moyenne, composante à 19 Hz)", FfbRateScenarios.Decimation);
        c.Run("Fréquence FFB : débordement de la file, 36 lots sautés puis reprise", FfbRateScenarios.Overflow);
        c.Run("Fréquence FFB : un lot par lecture, télémétrie identique au bit près", FfbRateScenarios.SingleBatchMatchesLatest);
        c.Run("échelle de temps de la boucle : cadence proportionnelle, états identiques au pas près (Porsche 992)", () => RealtimeLoopScenarios.TimeScaleKeepsStepsAndResults(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("franchissements chronométrés et reset de la spéciale", () => new StageScenarios(c.Sebring().Course).CrossingsAndReset());
        c.Run("corridor et ordre des points de passage", () => new StageScenarios(c.Sebring().Course).CorridorAndCheckpointOrder());
        c.Run("trafic : contenu (joueur puis adversaires), nouvel essai et file pleine comptée", () => WildlifeTrafficScenarios.ContentAndRetry(c.LoadSpecs(c.PorscheConfigPath)));
        c.Run("adversaires : solo identique (0 adversaire, liste vide, empreinte et état de la session)", () => AdversairesScenarios.SoloIdentical(c.LoadConfiguration(c.PorscheConfigPath), c.LoadSpecs(c.PorscheConfigPath), c.Sebring()));
        foreach ((string layout, string wording) in new[] { ("réparti", "réparti"), ("peloton", "en peloton") })
            c.Run($"adversaires : charge sur circuit (31 adversaires, gomme et eau, 2 000 Hz, {wording}, sans seuil)", () => AdversairesScenarios.CircuitLoad(c.LoadConfiguration(c.PorscheConfigPath), c.ReferenceVehicle, c.LoadSpecs(c.PorscheConfigPath), c.Sebring(), layout));
        c.Run("adversaires parallèles : identiques au bit à la série (30 adversaires IA, circuit, gomme et eau sous pluie, 2 000 Hz, 3 s)", () => ParallelismeScenarios.BitIdentical(c.LoadConfiguration(c.PorscheConfigPath), c.ReferenceVehicle, c.LoadSpecs(c.PorscheConfigPath), c.Sebring()));
        c.Run("adversaires parallèles : identiques au bit à la série (31 adversaires IA dont un hors route, série forcée, mêmes conditions)", () => ParallelismeScenarios.BitIdenticalOffRoad(c.LoadConfiguration(c.PorscheConfigPath), c.ReferenceVehicle, c.LoadSpecs(c.PorscheConfigPath), c.Sebring()));
        c.Run("adversaires : grille IA (5 adversaires à AiDriver derrière le joueur, 60 s, états finis, 3 à plus de 450 m et toutes à plus de 300 m)", () => AdversairesScenarios.AiGrid(c.LoadConfiguration(c.PorscheConfigPath), c.ReferenceVehicle, c.LoadSpecs(c.PorscheConfigPath), c.Sebring()));
    }
}
