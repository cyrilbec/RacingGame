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
/// <item>Trains liés. Couvert (prompt 11) : poutre K2, Panhard K3, compatibilité du débattement KL1 (<see cref="ParcLies"/>), masse et
///   inertie du pont rigide dans le pas (<see cref="SuspensionIntegrationScenarios.RigidAxle"/>), producteur « linkage » (H4b).</item>
/// <item>Compliance des silentblocs. Couvert (prompt 12) : K4, état <c>δ</c> par roue en mise à jour exacte (<see cref="ParcCompliance"/>).</item>
/// <item>États évolutifs. Couvert : thermique à trois nœuds (<see cref="TireThermalModelScenarios"/>), plats
///   (<see cref="TireFlatSpotScenarios"/>), perte et reprise de contact V4, salissure (<c>RubberScenarios</c>, <c>TrackDebrisScenarios</c>).
///   Couvert (prompt 04) : couches surface/masse/carcasse/gaz P1 à P3, sous-cadence à 250 Hz, plat par énergie vidée P4, sorties lues sans effet
///   sur le solveur PS1 (<see cref="ParcEtats"/>).</item>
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
            () => Reference(ParcAnalytique.TR1, ParcTrains.TR1));
        run("parc : trains MacPherson : rapport de levier cos 12° et raideur à la roue 143,5 kN/m",
            () => Reference(ParcAnalytique.TR2, ParcTrains.TR2));
        run("parc : trains multibras (K&C paramétrique) : centre de roulis 0,1167 m",
            () => Reference(ParcAnalytique.TR3, ParcTrains.TR3));
        run("parc : trains anti-cabrage : 29,5 % en traction arrière à 3°",
            () => Reference(ParcAnalytique.TR4, ParcTrains.TR4));
        run("parc : trains effort de levage : 300 N pour 6 000 N de poussée et 80 mm de centre de roulis",
            () => Reference(ParcAnalytique.TR5, ParcTrains.TR5));
        run("parc : trains amortisseur asymétrique basse/haute vitesse : 330 N en compression et 660 N en détente à 0,2 m/s",
            () => Reference(ParcAnalytique.TR6, ParcTrains.TR6));

        // Prompt 11 : trains liés.
        run("parc : liés poutre torsion : 200 N par roue en sens opposés, 0 N à débattements égaux",
            () => Reference(ParcAnalytique.K2, ParcLies.K2));
        run("parc : liés Panhard incliné : centre de roulis 0,31 m, déplacement latéral 2,5 mm par ±50 mm",
            () => Reference(ParcAnalytique.K3, ParcLies.K3));
        run("parc : liés compatibilité du débattement : |q_G − q_D| plafonné à 25 mm par impulsion",
            () => Reference(ParcAnalytique.KL1, ParcLies.KL1));

        // Prompt 12 : compliance.
        run("parc : compliance des silentblocs : pincement établi 0,014 rad, 63,2 % à 20 ms, saturation à 0,05 rad",
            () => Reference(ParcAnalytique.K4, () => ParcCompliance.K4(packagesDirectory)));

        // Prompt 03 : contact humide et meuble.
        run("parc : surfaces aquaplanage : v_on 27,27 m/s, h_eff 0,8 mm (pluie) et 2,0 mm (slick), facteurs 0,575 et 0,6",
            () => Reference(ParcAnalytique.P5, ParcSurfaces.P5));
        run("parc : surfaces pluie à film variable : h_eff croissant, résultat égal au sec à film nul",
            () => Reference(ParcAnalytique.SU2, ParcSurfaces.SU2));
        run("parc : surfaces sol meuble : Janosi 46,87 kPa, Bekker 83,7 mm, traînée de compactage 1 195 N",
            () => Reference(ParcAnalytique.P6, ParcSurfaces.P6));
        run("parc : surfaces catalogue : herbe, terre, gravier, sable, neige et glace distincts (neige et glace dépendantes de la température)",
            () => SurfaceCatalogue());
        run("parc : surfaces neige et glace : coefficient dans les bornes de la littérature, croissant vers le froid",
            ParcSurfaces.SnowIce);

        // Prompt 04 : états du pneu.
        run("parc : états thermique à un nœud : τ 20 s, ΔT(20 s) 9,482 °C, identique sous-cadence",
            () => Reference(ParcAnalytique.P1, ParcEtats.P1));
        run("parc : états thermique conservatif : système isolé à 30 °C, Σ C T constant",
            () => Reference(ParcAnalytique.P2, ParcEtats.P2));
        run("parc : états pression à chaud : 2,376 bar à 80 °C, 1,944 bar à 35 °C ambiants",
            () => Reference(ParcAnalytique.P3, () => ParcEtats.P3(packagesDirectory)));
        run("parc : états plat périodique : 2,0 mm à 0,2 MJ, 3,0 mm à 0,5 MJ, somme intégrée = somme des pas",
            () => Reference(ParcAnalytique.P4, ParcEtats.P4));
        run("parc : états jante : G_j entre carcasse et jante, Σ C T conservé, jante vers l'air τ = C/G",
            ParcEtats.PS2);
        run("parc : états phase de sous-cadence : indice de grille mod N, intégration à 4 ms, Reset, joueur identique au bit",
            () => ParcEtats.PS3(packagesDirectory));
        run("parc : états sorties visuelles et audio : lecture sans effet sur le solveur (identique au bit)",
            () => ParcEtats.PS1(packagesDirectory));

        // Prompts 05 à 07 : monte et bascule par voiture.
        run("parc : monte diagonaux : carcasse plus souple (σ × 1/0,6), poussée de carrossage plus forte",
            () => Mesure("MO1", ParcAnalytique.MO1, 5, "monte à bloc de pneu complet par monte absente (refus d'une monte sans bloc)"));
        run("parc : bascule IndyCar : bloc physicsModel, cibles et blocs de ses trois montes",
            () => Bascule("indycar_2026_road", packagesDirectory, 5));
        run("parc : bascule Mercedes-AMG GT3 : bloc physicsModel, cibles et blocs de ses montes",
            () => Bascule("mercedes_amg_gt3", packagesDirectory, 6));
        run("parc : bascule Porsche Cup : bloc physicsModel, cibles et blocs de ses montes",
            () => Bascule("porsche_992_gt3_cup", packagesDirectory, 7));
        run("parc : bascule Porsche GT3 R : bloc physicsModel, cibles et blocs de ses montes",
            () => Bascule("2024_porsche_992_gt3_r", packagesDirectory, 13));

        // Compatibilité et identité des caches.
        run("parc : identité signature de grille mixte (quatre voitures) et empreinte du mode nouveau",
            () => Identite(packagesDirectory));
    }

    /// <summary>Référence analytique figée puis mesure du code de production.</summary>
    private static void Reference(Action reference, Action measure)
    {
        reference();
        measure();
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
