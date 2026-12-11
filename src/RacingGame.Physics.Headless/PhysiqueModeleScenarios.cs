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
    internal static void Register(Action<string, Action> run, string packagesDirectory, string porscheManifest, Func<StageSetup> sebring)
    {
        // C1 : chargement, versions, rejeu et caches.
        run("physique : H1 historique au bit : 4 manifestes sans bloc, 400 et 1 000 Hz, empreintes de solver.json, SolverRevision 10",
            () => H1(packagesDirectory));
        run("physique : H2 rejeu d'avant le bloc : signature absente lue legacy, verdict Exact, format 4",
            () => H2());
        run("physique : H3 signatures croisées (m1|opp=550 contre legacy et inverse) : refus nommant les deux",
            () => H3());
        run("physique : H4 refus de chargement : revision 99, front absent, peakSlipAngleDegrees saisi, chemin JSON nommé",
            () => H4(porscheManifest));
        run("physique : H5 grille de 8 mixte : série = parallèle au bit, historiques = grille toute historique",
            () => H5(porscheManifest));
        run("physique : H6 OptimalTrajectory sans ModelSignature : ignorée avec AVERT",
            () => H6());
        run("physique : H7 retour arrière : bloc retiré puis recomposé = empreintes H1",
            () => H7(porscheManifest));
        run("physique : H8 Reset et LoadState : état du mode de chaque voiture, état nouveau refusé par une voiture historique",
            () => H8(porscheManifest));

        // C2 : cadence et planification.
        run("physique : S1 planification : 31 adversaires, 4 000 ticks à 1 000 Hz, 2 200 pas chacun, dt de 1 ou 2 ms",
            () => S1(porscheManifest));
        run("physique : S2 série = parallèle au bit : 31 adversaires du mode nouveau, circuit mouillé",
            () => S2(porscheManifest, sebring()));
        run("physique : S3 Reset après 5 000 ticks puis rejeu : états et accumulateurs égaux à un premier lancement",
            () => S3(porscheManifest));
        run("physique : S4 fréquences effectives 400, 550 et 550 Hz, dt maximal 2,5, 2,0 et 2,0 ms (joueur 400, 1 000, 2 000 Hz)",
            () => S4(porscheManifest));

        // C3 : verticale, suspension, aéro.
        run("physique : V1 coin à l'équilibre : compression du pneu et du ressort (400, 1 000, 2 000 Hz)",
            () => Mesure("V1", PhysiqueAnalytique.V1, PhysiqueOptIn.Stage.Verticale));
        run("physique : V2 coin sans amortissement : périodes propres 346,43 et 55,05 ms (400, 1 000, 2 000 Hz)",
            () => Mesure("V2", PhysiqueAnalytique.V2, PhysiqueOptIn.Stage.Verticale));
        run("physique : V3 énergie passive : (1 + (ω dt)²)^-10 à 1 000 et 2 000 Hz, jamais croissante",
            () => V3());
        run("physique : V4 rebond et perte de contact : chute, impact, durée de contact, Fz ≥ 0, énergie non croissante",
            () => Mesure("V4", PhysiqueAnalytique.V4, PhysiqueOptIn.Stage.Verticale));
        run("physique : V5 pompage et roulis : K_h = 175 kN/m, K_r = 226,8 kN/m",
            () => Mesure("V5", PhysiqueAnalytique.V5, PhysiqueOptIn.Stage.Verticale));
        run("physique : V6 butée progressive : 1 625 N à 5 mm",
            () => Mesure("V6", PhysiqueAnalytique.V6, PhysiqueOptIn.Stage.Verticale));
        run("physique : V7 appui aéro statique : 6 615 N, compression avant 8,505 mm",
            () => Mesure("V7", PhysiqueAnalytique.V7, PhysiqueOptIn.Stage.Verticale));
        run("physique : V8 échelon de vitesse : l'effort aéro du pas n ne dépend pas de la pose du pas n",
            () => PhysiqueOptIn.Require("V8", PhysiqueOptIn.Stage.Verticale));
        run("physique : K1 anti-plongée, frein outboard : 24,4 %",
            () => Mesure("K1", PhysiqueAnalytique.K1, PhysiqueOptIn.Stage.Verticale));
        run("physique : K1b réaction à l'appui, frein inboard : somme des réactions = couple appliqué, pas de double comptage",
            () => PhysiqueOptIn.Require("K1b", PhysiqueOptIn.Stage.Verticale));

        // C4 : tangent, carcasse, retour de force.
        run("physique : T1 arrêt sous la limite statique : roues bloquées sur 6,72 %, e = 0,875 mm, dérive nulle",
            () => Mesure("T1", PhysiqueAnalytique.T1, PhysiqueOptIn.Stage.Tangent));
        run("physique : T2 relaxation à vitesse de roulement : σ = 0,4 m, τ = 19,90 ms (400, 1 000, 2 000 Hz)",
            () => Mesure("T2", PhysiqueAnalytique.T2, PhysiqueOptIn.Stage.Tangent));
        run("physique : T2b relaxation à l'arrêt : ressort, e = 0,988 mm",
            () => Mesure("T2b", PhysiqueAnalytique.T2b, PhysiqueOptIn.Stage.Tangent));
        run("physique : T3 plan incliné : retenue à 0,9 μ, glissement à 1,1 μ au-dessus de la limite statique",
            () => Mesure("T3", PhysiqueAnalytique.T3, PhysiqueOptIn.Stage.Tangent));
        run("physique : T4 compliance de direction : gain établi 0,7407 C_α, états δ et e séparés",
            () => Mesure("T4", PhysiqueAnalytique.T4, PhysiqueOptIn.Stage.Tangent));
        run("physique : T5 freinage et braquage combinés : angle de la force 48,01° puis 53,13°, miroir gauche/droite",
            () => Mesure("T5", PhysiqueAnalytique.T5, PhysiqueOptIn.Stage.Tangent));
        run("physique : T6 poussée de carrossage : 397,5 N vers l'intérieur du virage",
            () => Mesure("T6", PhysiqueAnalytique.T6, PhysiqueOptIn.Stage.Tangent));
        run("physique : T7 couple colonne par travail virtuel : 15,28 puis 35,65 N·m, une contribution par effort, miroir",
            () => Mesure("T7", PhysiqueAnalytique.T7, PhysiqueOptIn.Stage.Direction));
        run("physique : T8 assistance de direction : T_bt = 10,067 N·m en au plus 2 itérations, sans assistance T_bt = T_col",
            () => Mesure("T8", PhysiqueAnalytique.T8, PhysiqueOptIn.Stage.Direction));
        run("physique : T9 torsion à l'arrêt : M_ψ sature à 127,2 N·m",
            () => Mesure("T9", PhysiqueAnalytique.T9, PhysiqueOptIn.Stage.Tangent));
        run("physique : T10 raideurs dérivées : a = 0,0852 m, C_α = 99,98 kN/rad, t_0 = 28,40 mm",
            () => Mesure("T10", PhysiqueAnalytique.T10, PhysiqueOptIn.Stage.Tangent));
    }

    /// <summary>Référence analytique (doit passer), puis mesure du mode nouveau (échoue tant que le chemin opt-in est incomplet).</summary>
    private static void Mesure(string cas, Action reference, PhysiqueOptIn.Stage stage)
    {
        reference();
        PhysiqueOptIn.Require(cas, stage);
    }

    // ---- C1 --------------------------------------------------------------------------------------------------------

    private static void H1(string packagesDirectory)
    {
        string[] folders = VehicleContractScenarios.PackageFolders(packagesDirectory).ToArray();
        if (folders.Length != 4) throw new InvalidOperationException($"H1 : {folders.Length} packages au lieu de 4.");
        if (SolverRevision.Current != 10) throw new InvalidOperationException($"H1 : SolverRevision {SolverRevision.Current} au lieu de 10.");
        foreach (string folder in folders)
        {
            JsonNode manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "vehicle.json")))!;
            if (manifest["physicsModel"] is not null)
                throw new InvalidOperationException($"H1 : {Path.GetFileName(folder)} porte déjà un bloc physicsModel (la référence historique est celle des manifestes sans bloc).");
            SolverFingerprintScenarios.Verify(folder, update: false);
        }
        JsonNode reference = JsonNode.Parse(File.ReadAllText(SolverFingerprintScenarios.ReferenceFile()))!;
        int expected = folders.Length * SolverFingerprintScenarios.Rates.Length * SolverFingerprintScenarios.Maneuvers.Length;
        int found = reference["fingerprints"]!.AsArray().Count;
        if (found != expected)
            throw new InvalidOperationException($"H1 : solver.json compte {found} empreintes, attendu {expected} (4 véhicules × {SolverFingerprintScenarios.Rates.Length} fréquences × {SolverFingerprintScenarios.Maneuvers.Length} manœuvres).");
    }

    /// <summary>Signature construite par la règle de C1 ; la comparaison de deux sessions est le refus de H3.</summary>
    internal static string ExpectedSignature(int revision, params string[] cars) =>
        cars.Length == 0 ? "legacy" : $"m{revision}|opp=550|{string.Join(',', cars.Select(car => $"{car}:{revision}"))}";

    // ---- C3 --------------------------------------------------------------------------------------------------------

    private static void V3()
    {
        PhysiqueAnalytique.V3();
        // Lecture littérale de C3 (effort évalué en q seul) : l'énergie croît à 2 000 Hz, ce que « jamais croissante » interdit.
        // L'effort doit être évalué à la position prédite q + dt q̇ ; le test de mesure du prompt 03 impose cette forme.
        double literal = PhysiqueAnalytique.LiteralEnergyRatio(15, 2.4e6, 5e-4, 10);
        if (literal <= 1)
            throw new InvalidOperationException($"V3 : la lecture littérale de C3 devait violer la passivité à 2 000 Hz (énergie {literal:F4}).");
        PhysiqueOptIn.Require("V3", PhysiqueOptIn.Stage.Verticale);
    }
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
