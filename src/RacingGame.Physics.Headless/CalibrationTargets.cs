namespace RacingGame.Physics.Headless;

/// <summary>Bandes de référence du plan 20 (contrat-references.md). Source « est. » = estimation non sourcée.</summary>
internal static class CalibrationTargets
{
    internal readonly record struct Band(string Id, string Label, float Min, float Max, string Unit, string Source, string Group, bool Blocking)
    {
        public bool Contains(float v) => v >= Min && v <= Max;
    }

    /// <summary>Une bande listée ici est affichée mais n'est plus exigée par le scénario (prompt 09).</summary>
    internal static readonly HashSet<(string Vehicle, string Id)> Informative = new();

    internal static string ClassOf(string vehicleFolder) => vehicleFolder switch
    {
        "2024_porsche_992_gt3_r" or "mercedes_amg_gt3" => "gt3",
        "porsche_992_gt3_cup" => "cup",
        _ => throw new ArgumentException($"Dossier véhicule inconnu : {vehicleFolder}", nameof(vehicleFolder)),
    };

    internal static IReadOnlyList<Band> For(string vehicleFolder)
    {
        bool gt3 = ClassOf(vehicleFolder) == "gt3";
        var list = new List<Band>();
        list.AddRange(Dry(gt3));
        switch (vehicleFolder)
        {
            case "2024_porsche_992_gt3_r":
                list.Add(B("P1", "QSS Imola, sec, slick", 99.0f, 103.0f, "s", "WEC Imola 2024, GTWC 2022", "qss"));
                list.Add(B("P2", "vitesse de pointe", 260, 275, "km/h", "est. (BoP 416 kW)", "dry"));
                break;
            case "mercedes_amg_gt3":
                list.Add(B("M1", "QSS Imola, sec, slick", 99.0f, 103.5f, "s", "est. (BoP voisine de la Porsche)", "qss"));
                break;
            default:
                list.Add(B("C1", "QSS Imola Cup / QSS Imola GT3 R", 1.02f, 1.05f, "-", "Carrera Cup D 2024 / GTWC Europe", "qss"));
                list.Add(B("C2", "vitesse de pointe", 265, 295, "km/h", "est. (375 kW, traînée réduite)", "dry"));
                break;
        }
        list.AddRange(Wet());
        return list;
    }

    static Band B(string id, string label, float min, float max, string unit, string source, string group, bool? blocking = null)
        => new(id, label, min, max, unit, source, group, blocking ?? !source.StartsWith("est.", StringComparison.Ordinal));

    static IEnumerable<Band> Dry(bool gt3)
    {
        yield return gt3 ? B("D1", "a_y max, R 40 m", 1.45f, 1.75f, "g", "est. classe", "dry") : B("D1", "a_y max, R 40 m", 1.25f, 1.55f, "g", "est. classe", "dry");
        yield return gt3 ? B("D2", "a_y max, 150 km/h", 1.65f, 2.05f, "g", "est.", "dry") : B("D2", "a_y max, 150 km/h", 1.40f, 1.80f, "g", "est.", "dry");
        yield return gt3 ? B("D3", "décélération 220 km/h", 1.70f, 2.10f, "g", "est. (pics réels GT3 1,7-2,0 g)", "dry") : B("D3", "décélération 220 km/h", 1.40f, 1.85f, "g", "est. (pics réels GT3 1,7-2,0 g)", "dry");
        yield return gt3 ? B("D4", "décélération 80 km/h", 1.35f, 1.70f, "g", "est.", "dry") : B("D4", "décélération 80 km/h", 1.15f, 1.50f, "g", "est.", "dry");
        yield return gt3 ? B("D5", "distance 200-0 km/h", 82, 95, "m", "est. classe", "dry") : B("D5", "distance 200-0 km/h", 95, 115, "m", "est. classe", "dry");
        yield return B("D6", "gradient de sous-virage K, R 40 m", 0.2f, 1.5f, "°/g", "Milliken RCVD ch. 5, est.", "dry");
        yield return B("D7", "K, 150 km/h", 0.2f, 1.5f, "°/g", "est.", "dry");
        yield return B("D8", "échelon 0,4 g : T90 lacet", 0.10f, 0.25f, "s", "ISO 7401, est.", "dry");
        yield return B("D9", "échelon : dépassement du lacet", 0, 20, "%", "est.", "dry");
        yield return B("D10", "échelon : T90 a_y - T90 lacet", 0, 0.15f, "s", "ISO 7401, est.", "dry");
    }

    static IEnumerable<Band> Wet()
    {
        const string r = "ratio lat et frein";
        yield return B("W1", $"slick H1 {r}", 0.70f, 0.95f, "-", "est. ; Moore 1975", "wet");
        yield return B("W2", $"pluie H1 {r}", 0.65f, 0.82f, "-", "est.", "wet");
        yield return B("W3", $"slick H2 {r}", 0.40f, 0.60f, "-", "est.", "wet");
        yield return B("W4", $"pluie H2 {r}", 0.55f, 0.78f, "-", "est.", "wet");
        yield return B("W5", $"slick H3 {r}", 0.30f, 0.50f, "-", "est.", "wet");
        yield return B("W6", $"pluie H3 {r}", 0.50f, 0.72f, "-", "est.", "wet");
        yield return B("W7", $"pluie H4 {r}", 0.25f, 0.65f, "-", "est.", "wet");
        yield return B("W8", "pluie H2 ratio frein 220/80 km/h", 0.80f, 1.10f, "-", "Persson 2005, Moore 1975", "wet");
        yield return B("W9", "pluie H3 ratio frein 220/80 km/h", 0.70f, 0.96f, "-", "Persson 2005, Moore 1975", "wet");
        yield return B("W10", "pluie H4 ratio frein 220/80 km/h", 0.40f, 1.20f, "-", "Horne 1963", "wet");
        yield return B("W11", "slick H3 ratio frein 150/80 km/h", 0, 0.82f, "-", "Horne 1963", "wet");
        yield return B("W12", "pluie H3 QSS mouillé / sec - 1", 0.08f, 0.30f, "-", "est. (écarts sec/pluie GT3)", "qss");
        yield return B("W13", "pluie H4 QSS mouillé / sec - 1", 0.15f, 0.65f, "-", "est.", "qss");
        yield return B("W14", "pluie H3 K, R 40 m", 0, 2.5f, "°/g", "est. (reste sous-vireuse)", "wet");
        yield return B("W15", "pluie sur sec / slick sur sec, lat", 0.75f, 0.90f, "-", "vehicle-calibration.md (-10 à -25 %)", "wet");
        yield return B("W16", "pluie ratio lat H4 / H2, 80 km/h", 0.70f, 0.92f, "-", "fiche de cadrage ; bornes est.", "wet", blocking: true);
    }
}
