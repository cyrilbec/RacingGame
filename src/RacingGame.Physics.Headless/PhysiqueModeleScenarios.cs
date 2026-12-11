using System.Text.Json.Nodes;
using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Scénarios « physique : » du plan 108 (mode nouveau, option <c>physicsModel</c> du manifeste). Chaque cas vérifie d'abord sa
/// référence analytique indépendante (<see cref="PhysiqueAnalytique"/>), qui passe, puis la mesure du mode nouveau, qui échoue
/// avec la cause attendue tant que le chemin opt-in est incomplet (<see cref="PhysiqueOptIn"/>). Les cas H1 et S1 à S4
/// (référence) portent sur l'historique et passent déjà. Les prompts 02 à 05 branchent les mesures ; aucune assertion n'est
/// assouplie.
/// </summary>
internal static class PhysiqueModeleScenarios
{
    /// <summary>Libellés enregistrés, dans l'ordre ; RG_ONLY="physique : " les retient tous.</summary>
    internal static void Register(Action<string, Action> run, string packagesDirectory, string porscheManifest)
    {
        // C1 : chargement, versions, rejeu et caches.
        run("physique : H1 historique au bit : 4 manifestes sans bloc, 400 et 1 000 Hz, empreintes de solver.json, SolverRevision 10",
            () => H1(packagesDirectory));
        run("physique : H2 rejeu d'avant le bloc : signature absente lue legacy, verdict Exact, format 4",
            () => PhysiqueOptIn.Require("H2", PhysiqueOptIn.Stage.Signature));
        run("physique : H3 signatures croisées (m1|opp=550 contre legacy et inverse) : refus nommant les deux",
            () => H3());
        run("physique : H4 refus de chargement : revision 99, front absent, peakSlipAngleDegrees saisi, chemin JSON nommé",
            () => H4(porscheManifest));
        run("physique : H5 grille de 8 mixte : série = parallèle au bit, historiques = grille toute historique",
            () => PhysiqueOptIn.Require("H5", PhysiqueOptIn.Stage.Chargement));
        run("physique : H6 OptimalTrajectory sans ModelSignature : ignorée avec AVERT",
            () => PhysiqueOptIn.Require("H6", PhysiqueOptIn.Stage.Trajectoire));
        run("physique : H7 retour arrière : bloc retiré puis recomposé = empreintes H1",
            () => PhysiqueOptIn.Require("H7", PhysiqueOptIn.Stage.Chargement));
        run("physique : H8 Reset et LoadState : état du mode de chaque voiture, état nouveau refusé par une voiture historique",
            () => PhysiqueOptIn.Require("H8", PhysiqueOptIn.Stage.Chargement));

        // C2 : cadence et planification.
        run("physique : S1 planification : 31 adversaires, 4 000 ticks à 1 000 Hz, 2 200 pas chacun, dt de 1 ou 2 ms",
            () => S1());
        run("physique : S2 série = parallèle au bit : 31 adversaires du mode nouveau, circuit mouillé",
            () => PhysiqueOptIn.Require("S2", PhysiqueOptIn.Stage.Planification));
        run("physique : S3 Reset après 5 000 ticks puis rejeu : états et accumulateurs égaux à un premier lancement",
            () => PhysiqueOptIn.Require("S3", PhysiqueOptIn.Stage.Planification));
        run("physique : S4 fréquences effectives 400, 550 et 550 Hz, dt maximal 2,5, 2,0 et 2,0 ms (joueur 400, 1 000, 2 000 Hz)",
            () => S4());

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

    private static void H3()
    {
        string signature = ExpectedSignature(1, "2024_porsche_992_gt3_r", "mercedes_amg_gt3");
        if (signature != "m1|opp=550|2024_porsche_992_gt3_r:1,mercedes_amg_gt3:1" || ExpectedSignature(1) != "legacy")
            throw new InvalidOperationException($"H3 : forme de signature de référence incohérente avec C1 ({signature}).");
        PhysiqueOptIn.Require("H3", PhysiqueOptIn.Stage.Signature);
    }

    /// <summary>
    /// Trois manifestes dérivés de la Porsche : le chargeur doit refuser chacun et nommer le chemin JSON. Aujourd'hui le bloc
    /// n'existe pas : il est ignoré ou refusé sans chemin, ce qui est la cause d'échec attendue.
    /// </summary>
    private static void H4(string porscheManifest)
    {
        (string Name, string Block, string Path)[] cases =
        [
            ("revision inconnue", "{\"revision\":99,\"front\":{},\"rear\":{}}", "physicsModel.revision"),
            ("front absent", "{\"revision\":1,\"rear\":{}}", "physicsModel.front"),
            ("paramètre dérivé saisi", "{\"revision\":1,\"front\":{\"peakSlipAngleDegrees\":8.0},\"rear\":{}}", "physicsModel.front.peakSlipAngleDegrees")
        ];
        List<string> failures = [];
        foreach ((string name, string block, string path) in cases)
        {
            JsonNode manifest = JsonNode.Parse(File.ReadAllText(porscheManifest))!;
            manifest["physicsModel"] = JsonNode.Parse(block);
            try
            {
                using MemoryStream stream = new(System.Text.Encoding.UTF8.GetBytes(manifest.ToJsonString()));
                VehicleConfigLoader.LoadPackage(stream);
                failures.Add($"{name} : manifeste accepté (bloc physicsModel ignoré par le chargeur)");
            }
            catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidDataException or ArgumentException)
            {
                if (!ex.Message.Contains(path, StringComparison.Ordinal))
                    failures.Add($"{name} : refus sans le chemin {path} ({ex.Message.Split('\n')[0]})");
            }
        }
        if (failures.Count > 0)
            throw new InvalidOperationException($"H4 : chemin opt-in incomplet : {string.Join(" ; ", failures)}.");
    }

    // ---- C2 --------------------------------------------------------------------------------------------------------

    private static void S1()
    {
        (int[] perTick, int[] steps, int[] histogram, int maxDt) = PhysiqueAnalytique.Schedule(1000, 31, 4000);
        List<string> failures = [];
        if (steps.Any(s => s != 2200)) failures.Add($"pas par adversaire {steps.Min()}..{steps.Max()} au lieu de 2 200");
        if (perTick.Min() < 16 || perTick.Max() > 18) failures.Add($"voitures par tick {perTick.Min()}..{perTick.Max()} au lieu de 16 à 18");
        if (Math.Abs(perTick.Average() - 17.05) > 1e-9) failures.Add($"moyenne {perTick.Average():F4} au lieu de 17,05");
        if (histogram.Where((count, dt) => dt is not (1 or 2) && count > 0).Any() || maxDt != 2) failures.Add($"dt hors {{1, 2}} ms (maximum {maxDt})");
        // 4 000 ticks, 2 200 pas : dt moyen 4 000 / 2 200 ms par adversaire (la phase décale le premier dt d'un tick au plus).
        double meanDt = (histogram[1] + 2.0 * histogram[2]) / (histogram[1] + histogram[2]);
        if (Math.Abs(meanDt - 4000.0 / 2200) > .01) failures.Add($"dt moyen {meanDt:F4} ms au lieu de {4000.0 / 2200:F4}");
        if (failures.Count > 0) throw new InvalidOperationException($"S1 : référence de planification incohérente avec C2 : {string.Join(" ; ", failures)}.");
        PhysiqueOptIn.Require("S1", PhysiqueOptIn.Stage.Planification);
    }

    private static void S4()
    {
        List<string> failures = [];
        foreach ((int hz, int effective, double maxDtMs) in new[] { (400, 400, 2.5), (1000, 550, 2.0), (2000, 550, 2.0) })
        {
            (_, int[] steps, _, int maxDt) = PhysiqueAnalytique.Schedule(hz, 1, hz);
            if (steps[0] != effective) failures.Add($"{hz} Hz : {steps[0]} pas par seconde au lieu de {effective}");
            double dtMs = maxDt * 1000.0 / hz;
            if (Math.Abs(dtMs - maxDtMs) > 1e-9) failures.Add($"{hz} Hz : dt maximal {dtMs} ms au lieu de {maxDtMs}");
        }
        if (failures.Count > 0) throw new InvalidOperationException($"S4 : référence de planification incohérente avec C2 : {string.Join(" ; ", failures)}.");
        PhysiqueOptIn.Require("S4", PhysiqueOptIn.Stage.Planification);
    }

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
/// Sonde du chemin opt-in : chaque étape vérifie la présence de l'interface que le prompt concerné doit ajouter, sans la
/// référencer (les scénarios compilent avant et après). Une étape absente échoue avec la cause attendue.
/// </summary>
internal static class PhysiqueOptIn
{
    internal enum Stage { Chargement, Signature, Trajectoire, Planification, Verticale, Tangent, Direction }

    private static Type? FindType(string simpleName) => AppDomain.CurrentDomain.GetAssemblies()
        .SelectMany(a => { try { return a.GetTypes(); } catch (System.Reflection.ReflectionTypeLoadException ex) { return ex.Types.OfType<Type>(); } })
        .FirstOrDefault(t => t.Name == simpleName);

    private static bool Has(Type type, string member) =>
        type.GetMember(member, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static).Length > 0;

    private static string? Missing(Stage stage) => stage switch
    {
        Stage.Chargement when FindType("PhysicsModelRevision") is null || !Has(typeof(VehiclePackageDefinition), "PhysicsModel") =>
            "le chargeur ne porte pas le bloc physicsModel (PhysicsModelRevision et VehiclePackageDefinition.PhysicsModel absents) : prompt 02",
        Stage.Signature when !Has(typeof(ReplayHeader), "PhysicsModelSignature") || ReplayFile.CurrentFormatVersion != 4 =>
            $"ReplayHeader sans PhysicsModelSignature, format {ReplayFile.CurrentFormatVersion} au lieu de 4 : prompt 02",
        Stage.Trajectoire when !Has(typeof(OptimalTrajectory), "ModelSignature") =>
            "OptimalTrajectory sans ModelSignature : prompt 02",
        Stage.Planification when FindType("PhysicsModelRevision") is null || FindType("OpponentScheduler") is null =>
            "planification à 550 Hz absente (type OpponentScheduler) : prompt 02",
        _ => null
    };

    /// <summary>Échoue avec la cause attendue ; une fois l'étape branchée, le prompt concerné remplace l'appel par la mesure.</summary>
    internal static void Require(string cas, Stage stage)
    {
        string? missing = Missing(stage);
        if (missing is not null)
            throw new InvalidOperationException($"{cas} : chemin opt-in incomplet : {missing}.");
        throw new InvalidOperationException($"{cas} : chemin opt-in incomplet : mesure du mode nouveau (étape {stage}) non branchée, à écrire par le prompt qui l'intègre (03 verticale, 04 tangent, 05 direction, 02 chargement et planification).");
    }
}
