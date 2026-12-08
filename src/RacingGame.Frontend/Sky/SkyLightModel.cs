using System.Numerics;

namespace RacingGame.Frontend.Sky;

public readonly record struct SkyLight(float SunDisc, Vector3 SunTransmittanceRel, float SkyIlluminanceRel, float ExposureOffsetEv);

public static class SkyLightModel
{
    public const double ReferenceElevationDeg = 48, SolarIlluminanceLux = 128000, PerceptiveK = 0.7, EvFloor = 3, DefaultTurbidity = 0.08;

    public static SkyLight Compute(double sunElevationDeg, double altitudeM, double turbidityBeta = DefaultTurbidity) => throw new NotImplementedException();

    public static SkyLight Reference => throw new NotImplementedException();

    /// <summary>RefEv du contrat (SceneEv à 48°), pour le scénario.</summary>
    internal static double ReferenceEv(double altitudeM, double turbidityBeta = DefaultTurbidity) => throw new NotImplementedException();
}
