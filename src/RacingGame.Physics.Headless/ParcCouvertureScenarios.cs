using System.Text.Json.Nodes;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Scénarios « parc : » du plan 109 (matrice de couverture de docs/plans/109-migration-parc-physique/contrat-parc.md). Chaque
/// cas de la matrice vérifie d'abord sa référence analytique (<see cref="ParcAnalytique"/>, qui passe), puis la mesure du mode nouveau
/// (<see cref="ParcOptIn"/>), qui échoue avec la cause attendue tant que le prompt cité ne l'a pas branchée. Les prompts 02 à 08
/// remplacent seulement l'appel à <see cref="ParcOptIn.Require"/> par la mesure : références, valeurs et tolérances sont
/// intouchables (une valeur ne se règle jamais sur la mesure courante). Itération : <c>RG_ONLY="parc : "</c> ; un lot :
/// <c>"parc : trains"</c>, <c>"parc : liés"</c>, <c>"parc : compliance"</c>, <c>"parc : états"</c>, <c>"parc : surfaces"</c>,
/// <c>"parc : monte"</c>, <c>"parc : bascule"</c>, <c>"parc : identité"</c>.
///
/// Cartographie (existant couvert / à adapter / à implémenter ; prompt de reprise) :
/// <list type="table">
/// <item>Trains indépendants. Couvert : double triangle, anti-plongée K1/K1b, pompage/roulis V5, butée V6, banc train
///   (<see cref="PhysiqueModeleScenarios"/>). À implémenter : producteurs pushrod/pullrod TR1, MacPherson TR2, multibras TR3,
///   anti-cabrage TR4, effort de levage TR5, amortisseur asymétrique basse/haute vitesse TR6. Prompt 02.</item>
/// <item>Trains liés. Couvert : rien (producteur « linkage » refusé au chargement). À implémenter : poutre K2, Panhard K3,
///   compatibilité du débattement KL1. Prompt 11.</item>
/// <item>Compliance des silentblocs. Couvert : rien. À implémenter : K4. Prompt 12.</item>
/// <item>États évolutifs. Couvert : thermique à trois nœuds (<see cref="TireThermalModelScenarios"/>), plats
///   (<see cref="TireFlatSpotScenarios"/>), perte et reprise de contact V4, salissure (<c>RubberScenarios</c>, <c>TrackDebrisScenarios</c>).
///   À adapter : P1, P2 sous-cadence, salissure du mode nouveau. À implémenter : couches masse/carcasse/gaz P1 à P3, plat par énergie
///   vidée P4, sorties visuelles/audio indépendantes du solveur PS1. Prompt 04.</item>
/// <item>Pneus et surfaces. Couvert : <c>Aquaplaning.Lift</c> (Horne, <see cref="WetGripScenarios"/>, <c>AquaplaningDepthScenarios</c>),
///   sol meuble historique (<see cref="SoilScenarios"/>, herbe, gravier, sable, terre). À adapter : P5 (<c>h_eff</c> par sculpture),
///   film variable SU2. À implémenter : Bekker et Janosi–Hanamoto P6, neige et glace SU3 (matériaux repliés sur la terre dans le
///   catalogue). Prompt 03.</item>
/// <item>Montes. Couvert : trois montes Firestone de l'IndyCar (<c>VerifyIndyCarTires</c>), composés par essieu. À implémenter : bloc complet
///   par monte (MO1 diagonaux), refus d'une monte sans bloc. Prompts 05 à 07.</item>
/// <item>Bascule par voiture. Couvert : H1 à H8 (plan 108). À implémenter : bloc, cibles <c>targets/&lt;véhicule&gt;.json</c> et montes de
///   l'IndyCar (05), de l'AMG GT3 (06), de la Porsche Cup (07) ; empreinte <c>solver-m1.json</c> (premier prompt de bascule) ;
///   grille mixte (08).</item>
/// </list>
/// </summary>
internal static class ParcCouverture
{
    private static readonly string[] Cars = ["indycar_2026_road", "mercedes_amg_gt3", "porsche_992_gt3_cup", "2024_porsche_992_gt3_r"];

    internal static void Register(Action<string, Action> run, string packagesDirectory)
    {
        // Prompt 02 : trains indépendants.
        run("parc : trains pushrod/pullrod : rapport de levier 0,68 et raideur à la roue 36 992 N/m",
            () => Mesure("TR1", ParcAnalytique.TR1, 2, "producteur de tables pushrod/pullrod à basculeur absent"));
        run("parc : trains MacPherson : rapport de levier cos 12° et raideur à la roue 143,5 kN/m",
            () => Mesure("TR2", ParcAnalytique.TR2, 2, "producteur de tables MacPherson absent"));
        run("parc : trains multibras (K&C paramétrique) : centre de roulis 0,1167 m",
            () => Mesure("TR3", ParcAnalytique.TR3, 2, "producteur de tables multibras et courbes K&C paramétriques absents"));
        run("parc : trains anti-cabrage : 29,5 % en traction arrière à 3°",
            () => Mesure("TR4", ParcAnalytique.TR4, 2, "anti-cabrage du mode nouveau non mesuré"));
        run("parc : trains effort de levage : 300 N pour 6 000 N de poussée et 80 mm de centre de roulis",
            () => Mesure("TR5", ParcAnalytique.TR5, 2, "effort de levage non publié par le mode nouveau"));
        run("parc : trains amortisseur asymétrique basse/haute vitesse : 330 N en compression et 660 N en détente à 0,2 m/s",
            () => Mesure("TR6", ParcAnalytique.TR6, 2, "amortisseur du mode nouveau symétrique (pentes de détente et de compression non distinctes)"));

        // Prompt 11 : trains liés.
        run("parc : liés poutre torsion : 200 N par roue en sens opposés, 0 N à débattements égaux",
            () => Mesure("K2", ParcAnalytique.K2, 11, "essieu semi-rigide absent (producteur « linkage » refusé au chargement)"));
        run("parc : liés Panhard incliné : centre de roulis 0,31 m, déplacement latéral 2,5 mm par ±50 mm",
            () => Mesure("K3", ParcAnalytique.K3, 11, "pont rigide et guidage Panhard absents"));
        run("parc : liés compatibilité du débattement : |q_G − q_D| plafonné à 25 mm par impulsion",
            () => Mesure("KL1", ParcAnalytique.KL1, 11, "butée de torsion de l'essieu lié absente"));

        // Prompt 12 : compliance.
        run("parc : compliance des silentblocs : pincement établi 0,014 rad, 63,2 % à 20 ms, saturation à 0,05 rad",
            () => Mesure("K4", ParcAnalytique.K4, 12, "état de compliance δ absent (C = 0, aucun pincement induit)"));

        // Prompt 03 : contact humide et meuble.
        run("parc : surfaces aquaplanage : v_on 27,27 m/s, h_eff 0,8 mm (pluie) et 2,0 mm (slick), facteurs 0,575 et 0,6",
            () => Mesure("P5", ParcAnalytique.P5, 3, "h_eff par profondeur de sculpture et taux d'entaille absent d'Aquaplaning"));
        run("parc : surfaces pluie à film variable : h_eff croissant, résultat égal au sec à film nul",
            () => Mesure("SU2", ParcAnalytique.SU2, 3, "film variable non relié à la sculpture du mode nouveau"));
        run("parc : surfaces sol meuble : Janosi 46,87 kPa, Bekker 83,7 mm, traînée de compactage 1 195 N",
            () => Mesure("P6", ParcAnalytique.P6, 3, "cisaillement de Janosi–Hanamoto et traînée de compactage absents"));
        run("parc : surfaces catalogue : herbe, terre, gravier, sable, neige et glace distincts (neige et glace dépendantes de la température)",
            () => SurfaceCatalogue());

        // Prompt 04 : états du pneu.
        run("parc : états thermique à un nœud : τ 20 s, ΔT(20 s) 9,482 °C, identique sous-cadence",
            () => Mesure("P1", ParcAnalytique.P1, 4, "thermique du mode nouveau à trois nœuds seulement (couches masse, carcasse, gaz absentes)"));
        run("parc : états thermique conservatif : système isolé à 30 °C, Σ C T constant",
            () => Mesure("P2", ParcAnalytique.P2, 4, "échanges surface/masse/carcasse non conservatifs ou absents"));
        run("parc : états pression à chaud : 2,376 bar à 80 °C, 1,944 bar à 35 °C ambiants",
            () => Mesure("P3", ParcAnalytique.P3, 4, "gaz de la carcasse absent (pression constante)"));
        run("parc : états plat périodique : 2,0 mm à 0,2 MJ, 3,0 mm à 0,5 MJ, somme intégrée = somme des pas",
            () => Mesure("P4", ParcAnalytique.P4, 4, "énergie de glissement accumulée puis vidée à l'étape 11 absente"));
        run("parc : états sorties visuelles et audio : lecture sans effet sur le solveur (identique au bit)",
            () => ParcOptIn.Require("PS1", 4, "sorties de température, pression, usure, plat et salissure non publiées indépendamment du solveur"));

        // Prompts 05 à 07 : monte et bascule par voiture.
        run("parc : monte diagonaux : carcasse plus souple (σ × 1/0,6), poussée de carrossage plus forte",
            () => Mesure("MO1", ParcAnalytique.MO1, 5, "monte à bloc de pneu complet par monte absente (refus d'une monte sans bloc)"));
        run("parc : bascule IndyCar : bloc physicsModel, cibles et blocs de ses trois montes",
            () => Bascule("indycar_2026_road", packagesDirectory, 5));
        run("parc : bascule Mercedes-AMG GT3 : bloc physicsModel, cibles et blocs de ses montes",
            () => Bascule("mercedes_amg_gt3", packagesDirectory, 6));
        run("parc : bascule Porsche Cup : bloc physicsModel, cibles et blocs de ses montes",
            () => Bascule("porsche_992_gt3_cup", packagesDirectory, 7));

        // Compatibilité et identité des caches.
        run("parc : identité signature de grille mixte (quatre voitures) et empreinte du mode nouveau",
            () => Identite(packagesDirectory));
    }

    private static void Mesure(string cas, Action reference, int prompt, string cause)
    {
        reference();
        ParcOptIn.Require(cas, prompt, cause);
    }

    /// <summary>Catalogue des surfaces : herbe, terre, gravier, sable passent ; neige et glace n'existent pas encore.</summary>
    private static void SurfaceCatalogue()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "surfaces", "surfaces.json");
        JsonObject catalog = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        string[] required = ["grass", "dirt", "gravel", "sand", "snow", "ice"];
        string[] missing = required.Where(id => !catalog.ContainsKey(id)).ToArray();
        string[] unknown = required.Take(4).Where(id => !catalog.ContainsKey(id)).ToArray();
        if (unknown.Length > 0) throw new InvalidOperationException($"parc : surfaces catalogue : entrées de base absentes : {string.Join(", ", unknown)}.");
        (double min, double max) = ParcAnalytique.IceNearZero;
        (double smin, double smax) = ParcAnalytique.Snow;
        Console.WriteLine($"~ cibles de contrôle : glace {min:F2} à {max:F2} près de 0 °C, neige {smin:F2} à {smax:F2} (estimation de la littérature)");
        if (missing.Length > 0) ParcOptIn.Require("SU3", 3, $"catalogue sans {string.Join(" ni ", missing)} (matériaux repliés sur la terre)");
        foreach (string id in new[] { "snow", "ice" })
            if (catalog[id] is not JsonObject entry || !entry.ContainsKey("temperatureDependent"))
                ParcOptIn.Require("SU3", 3, $"{id} sans loi de coefficient dépendante de la température");
    }

    /// <summary>Une voiture à basculer : bloc, cibles sourcées et monte par monte, relevés dans le dépôt.</summary>
    private static void Bascule(string vehicleId, string packagesDirectory, int prompt)
    {
        string manifest = Path.Combine(packagesDirectory, vehicleId, "vehicle.json");
        if (!File.Exists(manifest)) throw new InvalidOperationException($"parc : bascule {vehicleId} : manifeste absent ({manifest}).");
        JsonNode root = JsonNode.Parse(File.ReadAllText(manifest))!;
        string[] compounds = root["physics"]?["tires"]?["compounds"]?["list"]?.AsArray()
            .Select(c => c?["name"]?.GetValue<string>() ?? "?").ToArray() ?? Array.Empty<string>();
        if (compounds.Length == 0) throw new InvalidOperationException($"parc : bascule {vehicleId} : aucune monte déclarée.");
        Console.WriteLine($"~ {vehicleId} : {compounds.Length} montes ({string.Join(", ", compounds)})");
        List<string> missing = [];
        if (root["physicsModel"] is null)
            missing.Add("bloc physicsModel absent du manifeste");
        if (!File.Exists(CalibrationTargets.TargetsPath(vehicleId + ".json")))
            missing.Add($"targets/{vehicleId}.json absent");
        if (missing.Count > 0) ParcOptIn.Require($"bascule {vehicleId}", prompt, string.Join(" ; ", missing));
    }

    /// <summary>
    /// Signature d'une grille mixte des quatre voitures (règle de C1, joueur d'abord) et fichier d'empreintes du mode nouveau
    /// <c>fingerprints/solver-m1.json</c> (clé <c>physicsModelRevision</c>) : le premier prompt de bascule le crée.
    /// </summary>
    private static void Identite(string packagesDirectory)
    {
        PhysicsModelCar[] grid = Cars.Select((id, i) => new PhysicsModelCar(id, i % 2 == 0 ? PhysicsModelRevision.Current : PhysicsModelRevision.Historical)).ToArray();
        string expected = "m1|opp=550|indycar_2026_road:1,mercedes_amg_gt3:0,porsche_992_gt3_cup:1,2024_porsche_992_gt3_r:0";
        string actual = PhysicsModelSignature.Build(grid);
        if (actual != expected) throw new InvalidOperationException($"parc : identité : signature {actual} au lieu de {expected}.");
        if (PhysicsModelSignature.Build(Cars.Select(id => new PhysicsModelCar(id, PhysicsModelRevision.Historical)).ToArray()) != PhysicsModelSignature.Legacy)
            throw new InvalidOperationException("parc : identité : une grille historique doit porter la signature legacy.");
        foreach (string id in Cars)
            if (JsonNode.Parse(File.ReadAllText(Path.Combine(packagesDirectory, id, "vehicle.json")))!["physicsModel"] is not null && !File.Exists(Fingerprints()))
                throw new InvalidOperationException($"parc : identité : {id} porte un bloc physicsModel sans empreinte de référence.");
        if (!File.Exists(Fingerprints()))
            ParcOptIn.Require("identité", 5, "fingerprints/solver-m1.json absent : l'empreinte du mode nouveau n'est pas enregistrée, la règle « révision du modèle » ne peut rien vérifier");
        JsonNode reference = JsonNode.Parse(File.ReadAllText(Fingerprints()))!;
        if (reference["physicsModelRevision"]?.GetValue<int>() != PhysicsModelRevision.Current)
            throw new InvalidOperationException("parc : identité : solver-m1.json ne porte pas physicsModelRevision = PhysicsModelRevision.Current.");
    }

    private static string Fingerprints() =>
        Path.Combine(Path.GetDirectoryName(SolverFingerprintScenarios.ReferenceFile())!, "solver-m1.json");
}

/// <summary>Sonde du mode nouveau du plan 109 : échoue avec la cause attendue jusqu'au prompt qui branche la mesure.</summary>
internal static class ParcOptIn
{
    internal static void Require(string cas, int prompt, string cause) =>
        throw new InvalidOperationException($"{cas} : mesure du mode nouveau non branchée : {cause} ; à brancher par le prompt {prompt:00} du plan 109.");
}
