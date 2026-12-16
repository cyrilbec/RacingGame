using RacingGame.Physics;
using System.Text.Json.Nodes;
using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Harness;

/// <summary>
/// Scénarios « physique : » du plan 108 (mode nouveau, option <c>physicsModel</c> du manifeste). Chaque cas vérifie d'abord sa
/// référence analytique indépendante (<see cref="PhysiqueAnalytique"/>), qui passe, puis la mesure du mode nouveau, qui échoue
/// avec la cause attendue tant que le chemin opt-in est incomplet (<see cref="PhysiqueOptIn"/>). Les cas H1 et S1 à S4
/// (référence) portent sur l'historique et passent déjà. Les prompts 02 à 05 branchent les mesures ; aucune assertion n'est
/// assouplie.
/// </summary>
public static partial class PhysiqueModeleScenarios
{
    // ---- C1 --------------------------------------------------------------------------------------------------------

    /// <summary>Signature construite par la règle de C1 ; la comparaison de deux sessions est le refus de H3.</summary>
    public static string ExpectedSignature(int revision, params string[] cars) =>
        cars.Length == 0 ? "legacy" : $"m{PhysicsModelRevision.Current}|opp=550|{string.Join(',', cars.Select(car => $"{car}:{revision}"))}";
}

