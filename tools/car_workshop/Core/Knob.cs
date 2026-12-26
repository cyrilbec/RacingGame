using RacingGame.ForceFeedback;
using RacingGame.Host.Workshop;

namespace CarWorkshop;

/// <summary>Un curseur : une valeur du véhicule (chemin JSON) ou un réglage du joueur (<c>joueur.*</c>).</summary>
/// <param name="Min">Borne basse ; avec <paramref name="Relative"/>, écart à la valeur du fichier.</param>
/// <param name="Relative">Bornes autour de la valeur du fichier : facteur si positif (0,5 : ±50 %), sinon écart absolu.</param>
/// <param name="Absent">Valeur montrée quand le véhicule n'a pas ce champ ; nulle : le curseur est masqué.</param>
public sealed record Knob(string Key, string Page, string Name, string Unit, double Min, double Max, int Decimals, string What, string Low, string High,
    double Relative = 0, double? Absent = null)
{
    public const string Weight = "physics.cockpit.steeringWeight", PlayerPrefix = "joueur.";
    private const string Steering = "physics.steering.", Kinematics = "physics.suspension.front.kinematics.", Tyre = "physicsModel.front.", Rear = "physicsModel.rear.", Abs = "physics.driverAids.abs.", Compound = "physics.tires.compounds.list[0].compound.";
    public const string PageSteering = "Direction", PageGeometry = "Géométrie", PageTyre = "Pneus", PageBrakes = "Freins", PageChassis = "Châssis", PagePlayer = "Joueur";

    public static readonly Knob[] All =
    [
        new(Weight, PageSteering, "Poids de la direction", "", 0, 1, 3, "Part du couple de colonne envoyée à la base. Ne touche ni l'amortissement ni le frottement.", "volant léger, plus de marge avant le plafond", "volant lourd, pics écrêtés", Absent: .19),
        new(Steering + "system.frictionNm", PageSteering, "Frottement", "N·m", 0, 1, 3, "Frottement sec de la crémaillère et de la colonne.", "le volant revient seul, détails fins nets", "volant qui colle au centre, petits détails masqués", Absent: 0),
        new(Steering + "system.dampingNmsPerRad", PageSteering, "Amortissement", "N·m·s/rad", 0, 2, 3, "Freine le volant selon sa vitesse.", "volant vif, peut osciller lâché", "volant épais, contre-braquage plus lent", Absent: 0),
        new(Steering + "system.inertiaKgM2", PageSteering, "Inertie", "kg·m²", 0, .08, 4, "Masse en rotation de la direction, en plus de la jante.", "réponse immédiate", "volant lourd à lancer et à arrêter", Absent: 0),
        new(Steering + "assist.lowSlope", PageSteering, "Assistance : part", "", 0, 2, 3, "Aide fournie par N·m au volant sous l'effort maximal. 0 : pas d'assistance.", "couple brut", "couple réduit, pente plus faible au centre"),
        new(Steering + "assist.kneeNm", PageSteering, "Assistance : effort maximal", "N·m", 0, 80, 1, "Couple au volant où l'assistance plafonne ; au-delà, l'effort monte sans aide.", "aide vite épuisée", "aide jusqu'aux gros efforts"),

        new(Kinematics + "upperOuter[0]", PageGeometry, "Chasse : rotule haute", "m", -.025, .025, 4, "Position avant-arrière de la rotule haute. La reculer augmente l'angle et le bras de chasse.", "recule : plus de couple, limite moins lisible", "avance : couple plus léger, le pneu s'entend mieux", Relative: -1),
        new(Kinematics + "lowerOuter[0]", PageGeometry, "Chasse : rotule basse", "m", -.04, .04, 4, "Position avant-arrière de la rotule basse. L'avancer augmente le bras de chasse au sol.", "recule : moins de chasse", "avance : plus de chasse", Relative: -1),
        new(Kinematics + "lowerOuter[1]", PageGeometry, "Déport : rotule basse", "m", -.03, .03, 4, "Position latérale de la rotule basse. L'écarter de la roue augmente le bras des freinages et des bosses.", "vers l'intérieur : plus de déport, plus de secousses", "vers la roue : moins de déport", Relative: -1),
        new(Kinematics + "rackTravelPerSteeringRadian", PageGeometry, "Crémaillère : course par radian", "m/rad", .6, 1.4, 5, "Démultiplication. Une direction plus directe demande plus de couple.", "lente et légère", "directe et lourde", Relative: 1),

        new(Tyre + "carcassTorsionalStiffnessNmPerRad", PageTyre, "Avant : carcasse en torsion", "N·m/rad", .4, 2.5, 0, "Torsion de l'empreinte sous le couple d'auto-alignement.", "couple plus rond, en retard", "couple plus vif", Relative: 1),
        new(Tyre + "carcassLateralStiffnessNPerM", PageTyre, "Avant : carcasse latérale", "N/m", .5, 2, 0, "Déplacement latéral du pneu avant que l'effort monte.", "réponse retardée", "réponse immédiate", Relative: 1),
        new(Tyre + "brushStiffnessLateralNPerM2", PageTyre, "Avant : gomme latérale", "N/m²", .5, 2, 0, "Angle de dérive pour atteindre l'adhérence maximale, et vitesse à laquelle le couple s'allège.", "limite progressive", "limite nette et tôt", Relative: 1),

        new(Tyre + "brushStiffnessLongitudinalNPerM2", PageTyre, "Avant : gomme en long", "N/m²", .5, 2, 0, "Glissement pour atteindre le freinage maximal.", "blocage progressif", "blocage net", Relative: 1),
        new(Rear + "carcassLateralStiffnessNPerM", PageTyre, "Arrière : carcasse latérale", "N/m", .5, 2, 0, "Temps que met l'arrière à prendre appui.", "arrière paresseux", "arrière vif", Relative: 1),
        new(Rear + "brushStiffnessLateralNPerM2", PageTyre, "Arrière : gomme latérale", "N/m²", .5, 2, 0, "Angle de dérive de l'arrière à la limite.", "glisse progressive", "glisse soudaine", Relative: 1),
        new(Compound + "front.lateralGrip", PageTyre, "Avant : adhérence en virage", "", .8, 1.2, 3, "Coefficient de la première gomme du véhicule.", "sous-virage", "avant mordant", Relative: 1),
        new(Compound + "rear.lateralGrip", PageTyre, "Arrière : adhérence en virage", "", .8, 1.2, 3, "Coefficient de la première gomme du véhicule.", "survirage", "arrière collé", Relative: 1),
        new(Compound + "front.longitudinalGrip", PageTyre, "Avant : adhérence au freinage", "", .8, 1.2, 3, "Coefficient de la première gomme du véhicule.", "bloque plus tôt", "freine plus court", Relative: 1),

        new("physics.frontBrakeTorqueNm", PageBrakes, "Couple avant", "N·m", .5, 1.5, 0, "Couple d'un frein avant, pédale à fond.", "il faut appuyer plus", "bloque plus tôt", Relative: 1),
        new("physics.rearBrakeTorqueNm", PageBrakes, "Couple arrière", "N·m", .5, 1.5, 0, "Couple d'un frein arrière, pédale à fond.", "voiture stable, avant chargé", "arrière mobile au freinage", Relative: 1),
        new(Abs + "targetSlipRatio", PageBrakes, "ABS : glissement visé", "", .04, .25, 3, "Glissement où l'ABS relâche.", "coupe tôt, distance plus longue", "laisse glisser"),
        new(Abs + "releaseRatePerSecond", PageBrakes, "ABS : vitesse de relâchement", "1/s", .3, 3, 1, "Rapidité avec laquelle la pression tombe.", "pulsation douce", "pulsation sèche", Relative: 1),
        new(Abs + "applyRatePerSecond", PageBrakes, "ABS : vitesse de reprise", "1/s", .3, 3, 1, "Rapidité avec laquelle la pression remonte.", "freinage moins efficace", "cycles rapides", Relative: 1),
        new(Abs + "cycle.holdSeconds", PageBrakes, "ABS : maintien", "s", 0, .05, 3, "Temps de pression basse à chaque cycle.", "pulsation rapide", "pulsation lente"),

        new("physics.suspension.front.antiRollRateNPerMeter", PageChassis, "Barre antiroulis avant", "N/m", .3, 2, 0, "Report de charge pris par l'avant.", "avant accrocheur", "sous-virage", Relative: 1),
        new("physics.suspension.rear.antiRollRateNPerMeter", PageChassis, "Barre antiroulis arrière", "N/m", .3, 2, 0, "Report de charge pris par l'arrière.", "arrière stable", "survirage", Relative: 1),
        new("physics.suspension.front.springRateNPerMeter", PageChassis, "Ressorts avant", "N/m", .5, 1.6, 0, "Raideur à la roue.", "souple", "ferme", Relative: 1),
        new("physics.suspension.rear.springRateNPerMeter", PageChassis, "Ressorts arrière", "N/m", .5, 1.6, 0, "Raideur à la roue.", "souple", "ferme", Relative: 1),
        new("physics.suspension.front.damperFriction.forceN", PageChassis, "Frottement des amortisseurs avant", "N", 10, 300, 0, "Frottement sec : retient les petits mouvements.", "bosses fines filtrées", "bosses fines transmises"),

        new("joueur.lateral", PagePlayer, "Efforts latéraux", "", 0, 2, 2, "Gain des efforts de virage. Réglage du joueur, jamais écrit par l'outil.", "", ""),
        new("joueur.vertical", PagePlayer, "Charge et route", "", 0, 3, 2, "Gain du relief et des vibreurs.", "", ""),
        new("joueur.longitudinal", PagePlayer, "Freinage et motricité", "", 0, 3, 2, "Gain du freinage, du blocage et de l'ABS.", "", ""),
        new("joueur.details", PagePlayer, "Détails", "", 0, 3, 2, "Gain de ce qui est plus rapide que la coupure.", "", ""),
        new("joueur.coupure", PagePlayer, "Coupure des détails", "Hz", 1, 100, 0, "Fréquence au-dessus de laquelle un signal est un détail.", "", ""),
        new("joueur.mecanique", PagePlayer, "Mécanique de direction", "", 0, 2, 2, "Gain du frottement, de l'amortissement et de l'inertie.", "", ""),
        new("joueur.lissage", PagePlayer, "Lissage", "Hz", 0, 100, 0, "Passe-bas du couple. 0 : aucun.", "", "")
    ];

    public bool IsPlayer => Key.StartsWith(PlayerPrefix, StringComparison.Ordinal);

    /// <summary>Clé complète d'un réglage donné en entier, par sa fin, ou chemin JSON tel quel.</summary>
    public static string Resolve(string text)
    {
        if (text is "poids") return Weight;
        string[] found = [.. All.Select(k => k.Key).Where(k => k == text || k.EndsWith("." + text, StringComparison.OrdinalIgnoreCase) || k.EndsWith(text, StringComparison.OrdinalIgnoreCase) && text.Contains('.'))];
        return found.Length == 1 ? found[0] : found.Length > 1 ? throw new ArgumentException($"« {text} » désigne plusieurs réglages : {string.Join(", ", found)}.")
            : text.Contains('.') ? text : throw new ArgumentException($"Réglage « {text} » inconnu. « reglages <voiture> » les liste ; un chemin JSON complet du véhicule convient aussi.");
    }

    public static Func<ForceFeedbackSettings, float, ForceFeedbackSettings>? PlayerSetting(string key) => key switch
    {
        "joueur.lateral" => (s, v) => s with { LateralGain = v },
        "joueur.vertical" => (s, v) => s with { VerticalGain = v },
        "joueur.longitudinal" => (s, v) => s with { LongitudinalGain = v },
        "joueur.details" => (s, v) => s with { DetailGain = v },
        "joueur.coupure" => (s, v) => s with { DetailCutoffHertz = v },
        "joueur.mecanique" => (s, v) => s with { SteeringSystemGain = v },
        "joueur.lissage" => (s, v) => s with { FilterHertz = v },
        _ => null
    };

    private static double PlayerValue(string key, ForceFeedbackSettings s) => key switch
    {
        "joueur.lateral" => s.LateralGain, "joueur.vertical" => s.VerticalGain, "joueur.longitudinal" => s.LongitudinalGain, "joueur.details" => s.DetailGain,
        "joueur.coupure" => s.DetailCutoffHertz, "joueur.mecanique" => s.SteeringSystemGain, _ => s.FilterHertz
    };

    /// <summary>Valeur sans l'essai : fichier, ou profil du joueur. Nulle : le véhicule n'a pas ce réglage.</summary>
    public double? Origin(VehicleFile car, Player player) => IsPlayer ? PlayerValue(Key, player.Settings) : car.Read(Key) ?? Absent;

    /// <summary>Réglages du joueur d'un essai, tels que le jeu les reçoit ; nul sans réglage du joueur.</summary>
    public static WorkshopMix? Mix(Variant variant)
    {
        float? Of(string key) => variant.Changes.TryGetValue(PlayerPrefix + key, out double value) ? (float)value : null;
        WorkshopMix mix = new(Of("lateral"), Of("vertical"), Of("longitudinal"), Of("details"), Of("coupure"), Of("mecanique"), Of("lissage"));
        return mix == new WorkshopMix() ? null : mix;
    }

    public (double Min, double Max) Range(double origin) => Relative switch
    {
        > 0 => (origin * Min, origin * Max),
        < 0 => (origin + Min, origin + Max),
        _ => (Min, Math.Max(Max, origin))
    };
}
