using RacingGame.Frontend.Sky;

namespace RacingGame.Physics.Headless;

// Contrôle « ciel : saisons » : cas de référence de docs/plans/91-saisons-road-atlanta/contrat-phenologie.md. Échoue tant que SeasonModel n'est pas écrit.
internal static class SeasonScenarios
{
    // Essence fictive du gabarit du contrat.
    private static readonly SpeciesPhenology Deciduous = new(LeafHabit.Deciduous, 0, 95, 125, 285, 305, 330,
        BloomStartDoy: 100, BloomPeakDoy: 110, BloomEndDoy: 130, SpringFlushStartDoy: 90, SpringFlushEndDoy: 110);

    public static void Verify()
    {
        Abs(SeasonModel.Leaf(Deciduous, 110, 35), 0.5, 1e-9, "d = 110, Leaf");
        Abs(SeasonModel.Autumn(Deciduous, 295, 35), 0.5, 1e-9, "d = 295, Autumn");
        Abs(SeasonModel.Leaf(Deciduous, 295, 35), 1, 1e-9, "d = 295, Leaf");
        Abs(SeasonModel.Leaf(Deciduous, 317.5, 35), 0.5, 1e-9, "d = 317,5, Leaf");
        Abs(SeasonModel.Leaf(Deciduous, 116, 37), 0.5, 1e-9, "latitude 37, d = 116, Leaf (printemps + 6 jours)");

        // Bornes du caduc.
        Abs(SeasonModel.Leaf(Deciduous, 20, 35), 0, 1e-9, "caduc en janvier");
        Abs(SeasonModel.Leaf(Deciduous, 200, 35), 1, 1e-9, "caduc en été");
        Abs(SeasonModel.Leaf(Deciduous, 350, 35), 0, 1e-9, "caduc après la chute");
        Abs(SeasonModel.Autumn(Deciduous, 100, 35), 0, 1e-9, "Autumn au printemps");
        Abs(SeasonModel.Autumn(Deciduous, 320, 35), 1, 1e-9, "Autumn pendant la chute");
        Abs(SeasonModel.Autumn(Deciduous, 340, 35), 0, 1e-9, "Autumn après la chute");
        // L'automne est décalé en sens inverse du printemps : latitude 37, colorPeak 299, d = 299 donne Autumn 1.
        Abs(SeasonModel.Autumn(Deciduous, 299, 37), 1, 1e-9, "latitude 37, colorPeak − 6 jours");

        // Le 366e jour compte comme le 365e.
        Abs(SeasonModel.Leaf(Deciduous, 366, 35), SeasonModel.Leaf(Deciduous, 365, 35), 1e-9, "jour 366 = jour 365");

        // Semi-persistant et persistant.
        SpeciesPhenology semi = Deciduous with { Habit = LeafHabit.Semi, MinLeaf = 0.6 };
        Abs(SeasonModel.Leaf(semi, 20, 35), 0.6, 1e-9, "semi-persistant minLeaf 0,6, d = 20");
        Abs(SeasonModel.Leaf(semi, 200, 35), 1, 1e-9, "semi-persistant en été");
        SpeciesPhenology evergreen = Deciduous with { Habit = LeafHabit.Evergreen };
        Abs(SeasonModel.Leaf(evergreen, 20, 35), 1, 1e-9, "persistant en hiver");

        // Floraison et poussée de printemps : triangles ; 0 si absentes.
        Abs(SeasonModel.Bloom(Deciduous, 105, 35), 0.5, 1e-9, "Bloom, montée");
        Abs(SeasonModel.Bloom(Deciduous, 110, 35), 1, 1e-9, "Bloom, pic");
        Abs(SeasonModel.Bloom(Deciduous, 120, 35), 0.5, 1e-9, "Bloom, descente");
        Abs(SeasonModel.Bloom(Deciduous, 200, 35), 0, 1e-9, "Bloom, hors période");
        Abs(SeasonModel.SpringFlush(Deciduous, 100, 35), 1, 1e-9, "SpringFlush, milieu");
        Abs(SeasonModel.SpringFlush(Deciduous, 200, 35), 0, 1e-9, "SpringFlush, hors période");
        SpeciesPhenology plain = new(LeafHabit.Deciduous, 0, 95, 125, 285, 305, 330);
        Abs(SeasonModel.Bloom(plain, 110, 35), 0, 1e-9, "Bloom absent");
        Abs(SeasonModel.SpringFlush(plain, 100, 35), 0, 1e-9, "SpringFlush absent");

        // Herbe : janvier 0,2, février 0,4, d = 30 (15 janvier = jour 15, 15 février = jour 46).
        double[] grass = { 0.2, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4, 0.4 };
        Abs(SeasonModel.GrassGreen(grass, 30), 0.2 + 0.2 * 15 / 31, 0.005, "grassGreen01, d = 30");
        Abs(SeasonModel.GrassGreen(grass, 15), 0.2, 1e-9, "grassGreen01, 15 janvier");
    }

    private static void Abs(double actual, double expected, double tolerance, string what) =>
        Require(Math.Abs(actual - expected) <= tolerance, $"{what} : {actual} au lieu de {expected} (± {tolerance})");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("saisons : " + message);
    }
}
