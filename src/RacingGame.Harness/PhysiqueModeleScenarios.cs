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
    /// <summary>Libellés enregistrés, dans l'ordre ; RG_ONLY="physique : " les retient tous.</summary>
    public static void Register(Action<string, Action> run, string packagesDirectory, Func<StageSetup> sebring)
    {
        // C1 : chargement, versions, rejeu et caches.
        run("physique : H2 rejeu d'avant le bloc : signature absente lue legacy, verdict Exact, format 4",
            () => H2());
        run("physique : H3 signatures croisées (m<révision>|opp=550 contre legacy et inverse) : refus nommant les deux",
            () => H3());
        run("physique : H6 OptimalTrajectory sans ModelSignature : ignorée avec AVERT",
            () => H6());

        // C2 : cadence et planification.

        // C3 : verticale, suspension, aéro.
        run("physique : V2 coin sans amortissement : périodes propres 346,43 et 55,05 ms (400, 1 000, 2 000 Hz)",
            () => { PhysiqueAnalytique.V2(); V2Mesure(); });

        // C4 : tangent, carcasse, retour de force.
        run("physique : T12 post-pic continu : l'effort ne chute pas de 30 % en passant u = 1, il descend avec la vitesse de glissement en excès",
            T12PostPic);


        // Prompt 06 : variante GT3 R (A/B reproductible, RG_PHYSICS_MODEL).

        // C6 : bancs de séparation (RG_ONLY="physique : banc pneu" ou "physique : banc train").
    }

    // ---- C1 --------------------------------------------------------------------------------------------------------

    /// <summary>Signature construite par la règle de C1 ; la comparaison de deux sessions est le refus de H3.</summary>
    public static string ExpectedSignature(int revision, params string[] cars) =>
        cars.Length == 0 ? "legacy" : $"m{PhysicsModelRevision.Current}|opp=550|{string.Join(',', cars.Select(car => $"{car}:{revision}"))}";
}

