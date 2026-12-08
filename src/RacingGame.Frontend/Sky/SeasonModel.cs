namespace RacingGame.Frontend.Sky;

public enum LeafHabit : byte { Deciduous, Semi, Evergreen }

/// <summary>Dates de phénologie d'une essence (jours de l'année), contrat-phenologie.md. Floraison et poussée de printemps facultatives.</summary>
public readonly record struct SpeciesPhenology(
    LeafHabit Habit, double MinLeaf,
    int BudBreakDoy, int FullLeafDoy, int ColorStartDoy, int ColorPeakDoy, int LeafFallEndDoy,
    int? BloomStartDoy = null, int? BloomPeakDoy = null, int? BloomEndDoy = null,
    int? SpringFlushStartDoy = null, int? SpringFlushEndDoy = null);

/// <summary>Modèle saisonnier (contrat-phenologie.md). Sans allocation par appel ; le jour 366 compte comme le 365.</summary>
public static class SeasonModel
{
    public const double ReferenceLatitudeDeg = 35, LatitudeShiftDaysPerDeg = 3.0;

    private static double Shift(double latitudeDeg) => LatitudeShiftDaysPerDeg * (latitudeDeg - ReferenceLatitudeDeg);

    /// <summary>Rampe de 0 (en <paramref name="a"/>) à 1 (en <paramref name="b"/>), bornée.</summary>
    private static double Ramp(double d, double a, double b) => b <= a ? (d >= b ? 1 : 0) : Math.Clamp((d - a) / (b - a), 0, 1);

    private static double Triangle(double d, double start, double peak, double end)
    {
        if (d <= start || d >= end) return 0;
        return d <= peak ? Ramp(d, start, peak) : 1 - Ramp(d, peak, end);
    }

    public static double Leaf(in SpeciesPhenology species, double dayOfYear, double latitudeDeg)
    {
        if (species.Habit == LeafHabit.Evergreen) return 1;
        double d = Math.Min(dayOfYear, 365), s = Shift(latitudeDeg);
        double leaf = d < species.ColorPeakDoy - s
            ? Ramp(d, species.BudBreakDoy + s, species.FullLeafDoy + s)
            : 1 - Ramp(d, species.ColorPeakDoy - s, species.LeafFallEndDoy - s);
        return species.Habit == LeafHabit.Semi ? Math.Max(leaf, species.MinLeaf) : leaf;
    }

    public static double Autumn(in SpeciesPhenology species, double dayOfYear, double latitudeDeg)
    {
        if (species.Habit == LeafHabit.Evergreen) return 0;
        double d = Math.Min(dayOfYear, 365), s = Shift(latitudeDeg);
        if (d >= species.LeafFallEndDoy - s) return 0;
        return Ramp(d, species.ColorStartDoy - s, species.ColorPeakDoy - s);
    }

    public static double Bloom(in SpeciesPhenology species, double dayOfYear, double latitudeDeg)
    {
        if (species.BloomStartDoy is not int start || species.BloomPeakDoy is not int peak || species.BloomEndDoy is not int end) return 0;
        double s = Shift(latitudeDeg);
        return Triangle(Math.Min(dayOfYear, 365), start + s, peak + s, end + s);
    }

    public static double SpringFlush(in SpeciesPhenology species, double dayOfYear, double latitudeDeg)
    {
        if (species.SpringFlushStartDoy is not int start || species.SpringFlushEndDoy is not int end) return 0;
        double s = Shift(latitudeDeg);
        return Triangle(Math.Min(dayOfYear, 365), start + s, 0.5 * (start + end) + s, end + s);
    }

    /// <summary>grassGreen01 (12 valeurs, au 15 du mois) interpolé linéairement, circulaire.</summary>
    public static double GrassGreen(double[] monthlyGrassGreen01, double dayOfYear) => ClimateModel.Monthly(monthlyGrassGreen01, dayOfYear);
}
