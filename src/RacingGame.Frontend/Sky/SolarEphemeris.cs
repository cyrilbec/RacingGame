namespace RacingGame.Frontend.Sky;

public static class SolarEphemeris
{
    /// <summary>Azimut (0 N, 90 E) et élévation apparente, en degrés.</summary>
    public static (double AzimuthDeg, double ElevationDeg) Position(DateTime utc, double latDeg, double lonDeg) => throw new NotImplementedException();

    /// <summary>Ascension droite et déclinaison apparentes (Meeus ch. 25), jd en temps dynamique.</summary>
    internal static (double RaDeg, double DecDeg) EquatorialTT(double jdTt) => throw new NotImplementedException();
}
