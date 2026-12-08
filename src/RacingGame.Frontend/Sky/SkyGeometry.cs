using System.Numerics;

namespace RacingGame.Frontend.Sky;

public static class SkyGeometry
{
    /// <summary>d = (cos e cos(a-b), cos e sin(a-b), sin e), a = northBearingOfXDeg (contrat-site.md).</summary>
    public static Vector3 WorldDirection(double azimuthDeg, double elevationDeg, double northBearingOfXDeg) => throw new NotImplementedException();
}
