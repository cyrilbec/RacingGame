using RacingGame.Physics;
using System.Text.Json.Nodes;
using RacingGame.Physics.Contracts;

namespace RacingGame.Harness;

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
/// <item>Pneus et surfaces. Couvert : <c>Aquaplaning.Lift</c> (Horne, <c>AquaplaningDepthScenarios</c>),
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
public static class ParcCouverture
{
    public static void Register(Action<string, Action> run, string packagesDirectory)
    {
        // Prompt 02 : trains indépendants.
        run("parc : trains multibras (K&C paramétrique) : centre de roulis 0,1167 m",
            () => Reference(ParcAnalytique.TR3, ParcTrains.TR3));

        // Prompt 11 : trains liés.

        // Prompt 12 : compliance.
        run("parc : compliance des silentblocs : pincement établi 0,014 rad, 63,2 % à 20 ms, saturation à 0,05 rad",
            () => Reference(ParcAnalytique.K4, () => ParcCompliance.K4(packagesDirectory)));

        // Prompt 03 : contact humide et meuble.

        // Prompt 04 : états du pneu.
        run("parc : états thermique conservatif : système isolé à 30 °C, Σ C T constant",
            () => Reference(ParcAnalytique.P2, ParcEtats.P2));
        run("parc : états jante : G_j entre carcasse et jante, Σ C T conservé, jante vers l'air τ = C/G",
            ParcEtats.PS2);
        run("parc : états phase de sous-cadence : indice de grille mod N, intégration à 4 ms, Reset, joueur identique au bit",
            () => ParcEtats.PS3(packagesDirectory));
        run("parc : états sorties visuelles et audio : lecture sans effet sur le solveur (identique au bit)",
            () => ParcEtats.PS1(packagesDirectory));

        // Prompts 05 à 07 : monte et bascule par voiture.
        run("parc : monte diagonaux : carcasse plus souple (σ × 1/0,6), poussée de carrossage plus forte",
            () => Reference(ParcAnalytique.MO1, () => ParcMontes.MO1(packagesDirectory)));
    }

    /// <summary>Référence analytique figée puis mesure du code de production.</summary>
    public static void Reference(Action reference, Action measure)
    {
        reference();
        measure();
    }

    /// <summary>Catalogue des surfaces : herbe, terre, gravier, sable passent ; neige et glace n'existent pas encore.</summary>
    public static void SurfaceCatalogue()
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
}

/// <summary>Sonde du mode nouveau du plan 109 : échoue avec la cause attendue jusqu'au prompt qui branche la mesure.</summary>
public static class ParcOptIn
{
    public static void Require(string cas, int prompt, string cause) =>
        throw new InvalidOperationException($"{cas} : mesure du mode nouveau non branchée : {cause} ; à brancher par le prompt {prompt:00} du plan 109.");
}
