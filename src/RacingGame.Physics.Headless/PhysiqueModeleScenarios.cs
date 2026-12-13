using System.Text.Json.Nodes;
using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Scénarios « physique : » du plan 108 (mode nouveau, option <c>physicsModel</c> du manifeste). Chaque cas vérifie d'abord sa
/// référence analytique indépendante (<see cref="PhysiqueAnalytique"/>), qui passe, puis la mesure du mode nouveau, qui échoue
/// avec la cause attendue tant que le chemin opt-in est incomplet (<see cref="PhysiqueOptIn"/>). Les cas H1 et S1 à S4
/// (référence) portent sur l'historique et passent déjà. Les prompts 02 à 05 branchent les mesures ; aucune assertion n'est
/// assouplie.
/// </summary>
internal static partial class PhysiqueModeleScenarios
{
    /// <summary>Libellés enregistrés, dans l'ordre ; RG_ONLY="physique : " les retient tous.</summary>
    internal static void Register(Action<string, Action> run, string packagesDirectory, Func<StageSetup> sebring)
    {
        // C1 : chargement, versions, rejeu et caches.
        run("physique : H2 rejeu d'avant le bloc : signature absente lue legacy, verdict Exact, format 4",
            () => H2());
        run("physique : H3 signatures croisées (m6|opp=550 contre legacy et inverse) : refus nommant les deux",
            () => H3());
        run("physique : H6 OptimalTrajectory sans ModelSignature : ignorée avec AVERT",
            () => H6());

        // C2 : cadence et planification.

        // C3 : verticale, suspension, aéro.
        run("physique : V1 coin à l'équilibre : compression du pneu et du ressort (400, 1 000, 2 000 Hz)",
            () => { PhysiqueAnalytique.V1(); V1Mesure(); });
        run("physique : V2 coin sans amortissement : périodes propres 346,43 et 55,05 ms (400, 1 000, 2 000 Hz)",
            () => { PhysiqueAnalytique.V2(); V2Mesure(); });
        run("physique : V3 énergie passive : (1 + (ω dt)²)^-10 à 1 000 et 2 000 Hz, jamais croissante",
            () => { PhysiqueAnalytique.V3(); V3Mesure(); });
        run("physique : V4 rebond et perte de contact : chute, impact, durée de contact, Fz ≥ 0, énergie non croissante",
            () => { PhysiqueAnalytique.V4(); V4Mesure(); });
        run("physique : V5 pompage et roulis : K_h = 175 kN/m, K_r = 226,8 kN/m",
            () => { PhysiqueAnalytique.V5(); V5Mesure(); });
        run("physique : V6 butée progressive : 1 625 N à 5 mm",
            () => { PhysiqueAnalytique.V6(); V6Mesure(); });
        run("physique : V7 appui aéro statique : 6 615 N, compression avant 8,505 mm",
            () => { PhysiqueAnalytique.V7(); V7Mesure(); });
        run("physique : V8 échelon de vitesse : l'effort aéro du pas n ne dépend pas de la pose du pas n",
            () => V8Mesure());
        run("physique : K1 anti-plongée, frein outboard : 24,4 %",
            () => { PhysiqueAnalytique.K1(); K1Mesure(); });
        run("physique : K1b réaction à l'appui, frein inboard : somme des réactions = couple appliqué, pas de double comptage",
            () => K1bMesure());

        // C4 : tangent, carcasse, retour de force.
        run("physique : T1 arrêt sous la limite statique : roues bloquées sur 6,72 %, e = 0,875 mm, dérive ≤ 10 mm sur 10 s",
            () => { PhysiqueAnalytique.T1(); T1Mesure(); });
        run("physique : T2 relaxation à vitesse de roulement : σ = 0,4 m, τ = 19,90 ms (400, 1 000, 2 000 Hz)",
            () => { PhysiqueAnalytique.T2(); T2Mesure(); });
        run("physique : T2b relaxation à l'arrêt : ressort, e = 0,988 mm",
            () => { PhysiqueAnalytique.T2b(); T2bMesure(); });
        run("physique : T3 plan incliné : retenue à 0,9 μ, glissement à 1,1 μ au-dessus de la limite statique",
            () => { PhysiqueAnalytique.T3(); T3Mesure(); });
        run("physique : T4 compliance de direction : gain établi 0,7407 C_α, états δ et e séparés",
            () => { PhysiqueAnalytique.T4(); T4Mesure(); });
        run("physique : T5 freinage et braquage combinés : angle de la force 48,01° puis 53,13°, miroir gauche/droite",
            () => { PhysiqueAnalytique.T5(); T5Mesure(); });
        run("physique : T6 poussée de carrossage : 397,5 N vers l'intérieur du virage",
            () => { PhysiqueAnalytique.T6(); T6Mesure(); });
        run("physique : T7 couple colonne par travail virtuel : 15,28 puis 35,65 N·m, une contribution par effort, miroir",
            () => { PhysiqueAnalytique.T7(); T7Mesure(); });
        run("physique : T8 assistance de direction : T_bt = 10,067 N·m en au plus 2 itérations, sans assistance T_bt = T_col",
            () => { PhysiqueAnalytique.T8(); T8Mesure(); });
        run("physique : T9 torsion à l'arrêt : M_ψ sature à 127,2 N·m",
            () => { PhysiqueAnalytique.T9(); T9Mesure(); });
        run("physique : T10 raideurs dérivées : a = 0,0852 m, C_α = 99,98 kN/rad, t_0 = 28,40 mm",
            () => { PhysiqueAnalytique.T10(); T10Mesure(); });
        run("physique : T12 post-pic continu : l'effort ne chute pas de 30 % en passant u = 1, il descend avec la vitesse de glissement en excès",
            T12PostPic);


        // Prompt 06 : variante GT3 R (A/B reproductible, RG_PHYSICS_MODEL).

        // C6 : bancs de séparation (RG_ONLY="physique : banc pneu" ou "physique : banc train").
        run("physique : banc pneu historique : E1 courbes Fy(α) et X(κ) de la brosse, pente, pic, miroir, forces combinées",
            () => BancPneuHistorique());
        run("physique : banc pneu nouveau : E1 brosse à carcasse, échelon de dérive à 10 et 30 m/s, carrossage, charge ; E7 torsion",
            () => BancPneuNouveau());
    }

    /// <summary>Référence analytique (doit passer), puis mesure du mode nouveau (échoue tant que le chemin opt-in est incomplet).</summary>
    private static void Mesure(string cas, Action reference, PhysiqueOptIn.Stage stage)
    {
        reference();
        PhysiqueOptIn.Require(cas, stage);
    }

    // ---- C1 --------------------------------------------------------------------------------------------------------

    /// <summary>Signature construite par la règle de C1 ; la comparaison de deux sessions est le refus de H3.</summary>
    internal static string ExpectedSignature(int revision, params string[] cars) =>
        cars.Length == 0 ? "legacy" : $"m{PhysicsModelRevision.Current}|opp=550|{string.Join(',', cars.Select(car => $"{car}:{revision}"))}";
}

/// <summary>
/// Sonde du chemin opt-in : le chargement, la signature, la trajectoire et la planification sont branchés par le prompt 02 (voir
/// PhysiqueModeleScenarios.Chargement.cs) ; restent les mesures de la verticale, du tangent et de la direction, qui échouent avec la
/// cause attendue jusqu'aux prompts 03 à 05.
/// </summary>
internal static class PhysiqueOptIn
{
    internal enum Stage { Verticale, Tangent, Direction }

    /// <summary>Échoue avec la cause attendue ; une fois l'étape branchée, le prompt concerné remplace l'appel par la mesure.</summary>
    internal static void Require(string cas, Stage stage)
    {
        throw new InvalidOperationException($"{cas} : chemin opt-in incomplet : mesure du mode nouveau (étape {stage}) non branchée, à écrire par le prompt qui l'intègre (03 verticale, 04 tangent, 05 direction).");
    }
}
