using RacingGame.Physics.Contracts;

namespace RacingGame.Harness.PhysicsView;

/// <summary>Moment commenté d'une manœuvre : l'outil affiche <paramref name="Text"/> à partir de <paramref name="Seconds"/>. <paramref name="Mark"/> : repère court sur la frise et le plan (tour de circuit).</summary>
public readonly record struct PhysicsViewStep(float Seconds, string Title, string Text, string? Mark = null);

/// <summary>Manœuvre enregistrée : vitesse de départ (0 : à l'arrêt), durée, commentaires et commandes du pilote.</summary>
public sealed record PhysicsViewManeuver(
    string Id, string Title, string Summary, float StartSpeedMps, float Seconds, PhysicsViewStep[] Steps,
    Func<PhysicsViewDriver, float, DriverInputs> Drive, bool Kerb = false);

/// <summary>Catalogue des manœuvres de l'outil de visualisation. Les textes s'adressent à une personne qui ne connaît pas la mécanique.</summary>
public static class PhysicsViewManeuvers
{
    private const float Kmh = 1f / 3.6f;

    public static IReadOnlyList<PhysicsViewManeuver> All { get; } =
    [
        new("arret", "À l'arrêt", "La voiture ne bouge pas : on voit son poids, puis le moteur seul, puis la direction.", 0f, 9f,
        [
            new(0f, "Le poids au repos", "Chaque pneu porte une part du poids. Les ressorts sont déjà un peu écrasés."),
            new(2f, "Coups d'accélérateur au point mort", "Le moteur monte en régime, mais aucune force n'arrive aux roues : la boîte ne transmet rien."),
            new(5f, "Volant à gauche puis à droite", "La crémaillère pousse les biellettes, qui font pivoter les roues avant."),
        ],
        (d, t) => new DriverInputs
        {
            RequestedGear = 0,
            Throttle = t is (> 2f and < 2.7f) or (> 3.3f and < 4f) && d.State.EngineRpm < 6500f ? 1f : 0f,
            Brake = .4f,
            SteeringWheelAngleRad = t is > 5f and < 8.6f ? 1.6f * MathF.Sin((t - 5f) / 3.6f * MathF.Tau) : 0f,
        }),
        new("acceleration", "Départ arrêté", "Pleins gaz depuis l'arrêt, avec les changements de rapport.", 0f, 11f,
        [
            new(0f, "Prêt à partir", "Première engagée, frein serré."),
            new(1f, "Pleins gaz", "Le moteur pousse les roues arrière. La voiture se cabre et l'arrière s'écrase : le poids recule."),
            new(4f, "La vitesse monte", "À chaque rapport supérieur, la poussée aux roues diminue. L'air commence à freiner la voiture et à l'appuyer au sol."),
        ],
        (d, t) =>
        {
            if (t < 1f) return new DriverInputs { RequestedGear = 1, Brake = .6f };
            d.Upshift(t);
            return new DriverInputs { RequestedGear = d.Gear, Throttle = d.LimitWheelspin(MathF.Min(1f, (t - 1f) * 3f)), SteeringWheelAngleRad = d.Straight() };
        }),
        new("freinage", "Freinage appuyé", "De 200 km/h à l'arrêt, en ligne droite.", 200f * Kmh, 7.5f,
        [
            new(0f, "200 km/h stabilisés", "Le moteur ne fait que compenser la résistance de l'air. L'appui de l'air s'ajoute au poids."),
            new(1f, "Freinage", "La voiture plonge : le poids passe sur l'avant. Les pneus avant font le plus gros du travail, les disques chauffent."),
            new(3f, "La vitesse chute", "Moins de vitesse, donc moins d'appui de l'air : les pneus peuvent freiner un peu moins fort."),
            new(6.5f, "À l'arrêt", "Les roues sont bloquées. La voiture se balance encore un peu : ses pneus sont élastiques, comme des ressorts."),
        ],
        (d, t) =>
        {
            if (t < 1f)
            {
                (float throttle, float brake) = d.Hold.Command(d.Speed, 200f * Kmh);
                return new DriverInputs { RequestedGear = d.Gear, Throttle = throttle, Brake = brake, SteeringWheelAngleRad = d.Straight() };
            }
            d.Downshift(t);
            // Pédale dégressive avec la vitesse : l'appui de l'air diminue, un pilote relâche au même rythme.
            float pedal = MathF.Min((t - 1f) / .15f, 1f) * (.42f + .33f * Math.Clamp(d.Speed / (200f * Kmh), 0f, 1f));
            // Point mort sous 30 km/h : le moteur ne cale pas.
            return new DriverInputs { RequestedGear = d.Speed < 30f * Kmh ? 0 : d.Gear, Brake = d.LimitLocking(pedal), SteeringWheelAngleRad = d.Speed > 5f ? d.Straight() : 0f };
        }),
        new("virage", "Virage jusqu'à la limite", "À 100 km/h, le volant tourne de plus en plus jusqu'à ce que l'avant glisse.", 100f * Kmh, 10f,
        [
            new(0f, "Ligne droite", "Les quatre pneus portent une charge normale."),
            new(1f, "On tourne le volant", "Les pneus se tordent et tirent la voiture vers l'intérieur. La caisse penche : le poids passe sur les roues extérieures."),
            new(4f, "À la limite", "Quand toute la surface de contact d'un pneu glisse, tourner plus le volant ne fait plus tourner plus court."),
            new(8.5f, "Retour en ligne droite", "On ramène le volant : les pneus retrouvent leur adhérence."),
        ],
        (d, t) =>
        {
            float wheel = t < 1f ? d.Straight() : t < 8.5f ? d.RampPastFrontLimit(t - 1f, .45f, .5f) : d.HeldWheel * Math.Clamp(1f - (t - 8.5f) / .8f, 0f, 1f);
            (float throttle, float brake) = d.Hold.Command(d.Speed, 100f * Kmh);
            return new DriverInputs { RequestedGear = d.Gear, SteeringWheelAngleRad = wheel, Throttle = d.LimitWheelspin(throttle), Brake = brake };
        }),
        new("slalom", "Slalom", "Gauche, droite, gauche, à 90 km/h : le poids passe d'un côté à l'autre.", 90f * Kmh, 9f,
        [
            new(0f, "Ligne droite", "La voiture est à plat."),
            new(1f, "Slalom", "La caisse se balance. Les amortisseurs freinent ce mouvement, les barres antiroulis limitent l'inclinaison."),
            new(7f, "Fin du slalom", "Les amortisseurs absorbent les dernières oscillations."),
        ],
        (d, t) =>
        {
            float wheel = t is > 1f and < 7f ? d.Corner(.85f * MathF.Sin((t - 1f) * MathF.PI), learn: false) : d.Straight() * .4f;
            (float throttle, float brake) = d.Hold.Command(d.Speed, 90f * Kmh);
            return new DriverInputs { RequestedGear = d.Gear, SteeringWheelAngleRad = wheel, Throttle = throttle, Brake = brake };
        }),
        new("vibreur", "Passage sur un vibreur", "Les roues gauches roulent sur un vibreur à 70 km/h. À regarder au ralenti.", 70f * Kmh, 4f,
        [
            new(0f, "Route lisse", "Les suspensions travaillent peu."),
            new(.6f, "Sur le vibreur", "Chaque dent soulève la roue. Le ressort et l'amortisseur absorbent le choc avant qu'il n'atteigne la caisse."),
            new(2f, "Retour sur la route", "Les roues gauches redescendent, puis la caisse se stabilise."),
        ],
        (d, _) =>
        {
            (float throttle, float brake) = d.Hold.Command(d.Speed, 70f * Kmh);
            return new DriverInputs { RequestedGear = d.Gear, SteeringWheelAngleRad = d.Straight(), Throttle = throttle, Brake = brake };
        }, Kerb: true),
        new("frein_virage", "Freiner en tournant", "En plein virage, on freine : les pneus avant doivent faire deux choses à la fois.", 120f * Kmh, 7f,
        [
            new(0f, "Entrée en virage", "La voiture tourne régulièrement à gauche."),
            new(3f, "On freine en tournant", "Un pneu a une adhérence totale limitée : ce qu'il donne au freinage, il ne l'a plus pour tourner."),
            new(5f, "On relâche le frein", "Les pneus retrouvent toute leur adhérence pour tourner."),
        ],
        (d, t) =>
        {
            float wheel = d.Corner(.8f * Math.Clamp(t / 1.2f, 0f, 1f), learn: t is > 1f and < 3f);
            if (t is > 3f and < 5f) return new DriverInputs { RequestedGear = d.Gear, SteeringWheelAngleRad = wheel, Brake = .22f * Math.Clamp((t - 3f) / .3f, 0f, 1f) };
            (float throttle, float brake) = d.Hold.Command(d.Speed, t <= 3f ? 120f * Kmh : MathF.Min(d.Speed, 120f * Kmh));
            return new DriverInputs { RequestedGear = d.Gear, SteeringWheelAngleRad = wheel, Throttle = throttle, Brake = t > 3f ? 0f : brake };
        }),
        new("sortie_virage", "Accélérer en sortie de virage", "En plein virage, on remet les gaz : les pneus arrière poussent et tournent en même temps.", 80f * Kmh, 7f,
        [
            new(0f, "En virage", "La voiture tourne régulièrement à gauche."),
            new(3f, "On remet les gaz", "Les roues arrière reçoivent le couple du moteur. Le différentiel le répartit entre la gauche et la droite."),
            new(5f, "On redresse", "Moins le volant est tourné, plus les pneus arrière ont d'adhérence disponible pour pousser."),
        ],
        (d, t) =>
        {
            float g = .8f * Math.Clamp(t / 1.2f, 0f, 1f) * Math.Clamp(1f - (t - 5f) / 1.5f, 0f, 1f);
            float wheel = d.Corner(g, learn: t is > 1f and < 3f);
            if (t <= 3f)
            {
                (float hold, float brake) = d.Hold.Command(d.Speed, 80f * Kmh);
                return new DriverInputs { RequestedGear = d.Gear, SteeringWheelAngleRad = wheel, Throttle = hold, Brake = brake };
            }
            d.Upshift(t);
            return new DriverInputs { RequestedGear = d.Gear, SteeringWheelAngleRad = wheel, Throttle = d.LimitRearSlide(Math.Clamp(.3f + (t - 3f) * .3f, 0f, 1f)) };
        }),
    ];

    public static PhysicsViewManeuver Find(string id) =>
        All.FirstOrDefault(item => item.Id == id) ?? throw new ArgumentException($"Manœuvre inconnue : « {id} » (attendu : {string.Join(", ", All.Select(item => item.Id))}).");
}
