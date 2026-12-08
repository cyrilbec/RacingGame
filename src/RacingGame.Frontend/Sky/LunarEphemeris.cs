namespace RacingGame.Frontend.Sky;

public static class LunarEphemeris
{
    public static (double AzimuthDeg, double ElevationDeg, double DistanceKm) Position(DateTime utc, double latDeg, double lonDeg) => throw new NotImplementedException();

    public static (double PhaseAngleDeg, double IlluminatedFraction) Phase(DateTime utc) => throw new NotImplementedException();

    /// <summary>Longitude, latitude écliptiques (degrés) et distance (km), jd en temps dynamique (Meeus ch. 47).</summary>
    internal static (double LambdaDeg, double BetaDeg, double DistanceKm) EclipticTT(double jdTt) => throw new NotImplementedException();

    /// <summary>Phase (Meeus 48), jd en temps dynamique.</summary>
    internal static (double PhaseAngleDeg, double IlluminatedFraction) PhaseTT(double jdTt) => throw new NotImplementedException();
}
