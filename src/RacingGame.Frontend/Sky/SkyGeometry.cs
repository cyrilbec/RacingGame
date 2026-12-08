using System.Numerics;

namespace RacingGame.Frontend.Sky;

public static class SkyGeometry
{
    private const double DegToRad = Math.PI / 180.0;

    /// <summary>d = (cos e cos(a-b), cos e sin(a-b), sin e), a = northBearingOfXDeg, b = azimut (contrat-site.md).</summary>
    public static Vector3 WorldDirection(double azimuthDeg, double elevationDeg, double northBearingOfXDeg)
    {
        double delta = (northBearingOfXDeg - azimuthDeg) * DegToRad, e = elevationDeg * DegToRad, ce = Math.Cos(e);
        Vector3 d = new((float)(ce * Math.Cos(delta)), (float)(ce * Math.Sin(delta)), (float)Math.Sin(e));
        return Vector3.Normalize(d);
    }
}
