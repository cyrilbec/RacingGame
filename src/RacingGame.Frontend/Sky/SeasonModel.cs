namespace RacingGame.Frontend.Sky;

public enum LeafHabit : byte { Deciduous, Semi, Evergreen }

/// <summary>Dates de phénologie d'une essence (jours de l'année), contrat-phenologie.md. Floraison et poussée de printemps facultatives.</summary>
public readonly record struct SpeciesPhenology(
    LeafHabit Habit, double MinLeaf,
    int BudBreakDoy, int FullLeafDoy, int ColorStartDoy, int ColorPeakDoy, int LeafFallEndDoy,
    int? BloomStartDoy = null, int? BloomPeakDoy = null, int? BloomEndDoy = null,
    int? SpringFlushStartDoy = null, int? SpringFlushEndDoy = null);

/// <summary>Modèle saisonnier (contrat-phenologie.md). Signatures seulement : le corps vient avec le prompt suivant du plan 91.</summary>
public static class SeasonModel
{
    public const double ReferenceLatitudeDeg = 35, LatitudeShiftDaysPerDeg = 3.0;

    public static double Leaf(in SpeciesPhenology species, double dayOfYear, double latitudeDeg) => throw new NotImplementedException();
    public static double Autumn(in SpeciesPhenology species, double dayOfYear, double latitudeDeg) => throw new NotImplementedException();
    public static double Bloom(in SpeciesPhenology species, double dayOfYear, double latitudeDeg) => throw new NotImplementedException();
    public static double SpringFlush(in SpeciesPhenology species, double dayOfYear, double latitudeDeg) => throw new NotImplementedException();

    /// <summary>grassGreen01 (12 valeurs, au 15 du mois) interpolé linéairement, circulaire.</summary>
    public static double GrassGreen(double[] monthlyGrassGreen01, double dayOfYear) => throw new NotImplementedException();
}
