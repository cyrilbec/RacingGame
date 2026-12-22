namespace RacingGame.Harness;

/// <summary>Mesures de la deuxième vague du rapport de ressenti (campagne « ressenti » 2) : rappel arrière, limite, ABS, relief, vibreur, arrêt, rattrapage.</summary>
public static partial class FeelReport
{
    /// <summary>Une mesure de couple de colonne et sa version reçue par le joueur (× <c>cockpit.steeringWeight</c> du manifeste, sinon le gain par défaut).</summary>
    private static IEnumerable<Item> Pair(string id, string label, string unit)
    {
        yield return new Item(id, label, unit);
        yield return new Item(id + "_P", label + " (couple reçu par le joueur)", unit, PlayerOf: id);
    }

    private static IEnumerable<Item> Wave2Items()
    {
        yield return new Item("KERB_NM_P", "vibreur 7 cm à 20 m/s : pic de couple (couple reçu par le joueur)", "N·m", PlayerOf: "KERB_NM");
        foreach (Item item in Pair("REAR_PULL_50", "rappel vers le contre-braquage 50 ms après +1° de dérive arrière", "N·m")) yield return item;
        foreach (Item item in Pair("REAR_PULL_300", "rappel vers le contre-braquage 300 ms après +1° de dérive arrière", "N·m")) yield return item;
        yield return new Item("REAR_PULL_R50", "rappel à 50 ms / couple à 1 g (F1)", "-");
        yield return new Item("REAR_PULL_R300", "rappel à 300 ms / couple à 1 g (F1)", "-");
        yield return new Item("LIMIT_PROG_F", "limite : perte d'effort latéral avant par degré de dérive après le pic", "%/°");
        yield return new Item("LIMIT_PROG_R", "limite : perte d'effort latéral arrière par degré de dérive après le pic", "%/°");
        yield return new Item("LIMIT_RECOV", "limite : temps de retour de l'effort latéral avant après une glissade", "s");
        foreach (Item item in Pair("ABS_NM", "freinage ABS en appui : amplitude crête du couple de colonne (2-60 Hz)", "N·m")) yield return item;
        yield return new Item("ABS_HZ", "freinage ABS en appui : fréquence dominante du couple de colonne", "Hz");
        yield return new Item("LOCK_CUE", "temps entre le blocage d'une roue avant et la baisse nette du couple", "ms");
        foreach ((string suffix, string band) in new[] { ("0", "0-10 Hz"), ("10", "10-30 Hz"), ("30", "30-60 Hz"), ("60", "60-120 Hz") })
        {
            foreach (Item item in Pair("ROAD_SMOOTH_" + suffix, $"couple de colonne à 50 m/s, chaussée lisse : {band}", "N·m RMS")) yield return item;
            foreach (Item item in Pair("ROAD_NM_" + suffix, $"couple de colonne à 50 m/s, relief de chaussée : {band}", "N·m RMS")) yield return item;
        }
        foreach (Item item in Pair("ROAD_ZERO", "couple parasite, volant et route parfaitement lisses (0,5-120 Hz)", "N·m RMS")) yield return item;
        foreach (Item item in Pair("CAMBER_KERB_NM", "à cheval sur un vibreur, roue inclinée : pic d'écart de couple", "N·m")) yield return item;
        yield return new Item("CAMBER_KERB_FY", "à cheval sur un vibreur, roue inclinée : pic d'écart d'effort latéral avant", "N");
        foreach (Item item in Pair("CAMBER_KERB_DNM", "à cheval sur un vibreur : pic de couple roue inclinée moins roue droite", "N·m")) yield return item;
        yield return new Item("CAMBER_KERB_DFY", "à cheval sur un vibreur : pic d'effort latéral roue inclinée moins roue droite", "N");
        foreach (Item item in Pair("PARK_NM", "à l'arrêt : vibration du couple (écart type)", "N·m")) yield return item;
        yield return new Item("PARK_DRIFT", "à l'arrêt : dérive de position en 3 s", "m");
        foreach (Item item in Pair("PARK2_NM", "à 2 km/h : vibration du couple (écart type)", "N·m")) yield return item;
        yield return new Item("PARK2_DRIFT", "à 2 km/h : dérive latérale en 3 s", "m");
        foreach (string kind in new[] { "PWR", "LIFT" })
        {
            string name = kind == "PWR" ? "accélération en virage" : "lever de pied en virage";
            yield return new Item("CATCH_" + kind, $"rattrapage ({name}, pilote à 0,15 s) : rattrapée (1) ou non (0)", "-");
            yield return new Item("CATCH_" + kind + "_MAX", $"rattrapage ({name}) : dérive arrière maximale", "°");
            yield return new Item("CATCH_" + kind + "_T", $"rattrapage ({name}) : temps de retour sous 2° de dérive arrière", "s");
            yield return new Item("CATCH_" + kind + "_OVR", $"rattrapage ({name}) : dépassement inverse (coup de raquette)", "°");
        }
    }

    private static readonly IReadOnlyList<Item> Wave2Cache = [.. Wave2Items()];

    private static IReadOnlyList<Item> Wave2 => Wave2Cache;
}
