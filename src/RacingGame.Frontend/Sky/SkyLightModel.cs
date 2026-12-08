using System.Numerics;

namespace RacingGame.Frontend.Sky;

public readonly record struct SkyLight(float SunDisc, Vector3 SunTransmittanceRel, float SkyIlluminanceRel, float ExposureOffsetEv);

public static class SkyLightModel
{
    public const double ReferenceElevationDeg = 48, SolarIlluminanceLux = 128000, PerceptiveK = 0.7, EvFloor = 5, DefaultTurbidity = 0.08;

    // Table du ciel diffus horizontal et clair (contrat, formule 5). Déclarée avant Reference : ordre d'initialisation statique.
    private static readonly double[] SkyElevationsDeg = { -18, -12, -6, -3, 0, 5, 10, 20, 30, 48, 70, 90 };
    private static readonly double[] SkyLuxTable = { 0.0001, 0.008, 3.4, 40, 500, 4000, 7000, 11000, 14000, 17000, 19000, 20000 };
    private const double ReferenceSkyLux = 17000;

    // Coefficients par canal (680, 550, 440 nm).
    private static readonly double[] RayleighTau0 = { 0.0411, 0.0973, 0.2428 };
    private static readonly double[] AerosolCoefficient = { 1.651, 2.175, 2.906 };
    private const double RayleighScaleHeightM = 8434;

    /// <summary>Référence du contrat : Compute(48, 0), calculée une fois.</summary>
    public static SkyLight Reference { get; } = Compute(ReferenceElevationDeg, 0);

    /// <summary>Sans lune (moonElevationDeg NaN) : plan 87 inchangé. Avec lune : éclairement de nuit de la formule 5 du contrat de nuit, éteint par le soleil.</summary>
    public static SkyLight Compute(double sunElevationDeg, double altitudeM, double turbidityBeta = DefaultTurbidity,
        double moonElevationDeg = double.NaN, double moonPhaseAngleDeg = 0)
    {
        double sunDisc = Smoothstep(-0.8, 0.8, sunElevationDeg);

        Vector3 transmittance = AbsoluteTransmittance(sunElevationDeg, altitudeM, turbidityBeta);
        Vector3 reference = AbsoluteTransmittance(ReferenceElevationDeg, altitudeM, turbidityBeta);
        var relative = new Vector3(
            (float)(transmittance.X / reference.X),
            (float)(transmittance.Y / reference.Y),
            (float)(transmittance.Z / reference.Z));

        double sky = SkyIlluminanceLux(sunElevationDeg);
        double sunLux = SolarIlluminanceLux * transmittance.Y * Math.Max(Math.Sin(ToRadians(Math.Clamp(sunElevationDeg, 0, 90))), 0) * sunDisc;
        double nightScene = 0, nightSky = 0;
        if (!double.IsNaN(moonElevationDeg))
        {
            double en = NightSkyModel.MoonNormalLux(moonElevationDeg, moonPhaseAngleDeg, altitudeM, turbidityBeta);
            double dark = 1 - sunDisc;
            nightSky = dark * NightSkyModel.MoonBoost * (NightSkyModel.MoonSkyDiffuseFraction * en + NightSkyModel.AirglowLux);
            nightScene = nightSky + dark * NightSkyModel.MoonBoost * en * Math.Max(Math.Sin(ToRadians(Math.Clamp(moonElevationDeg, 0, 90))), 0);
        }
        double sceneEv = SceneEv(sunLux + sky + nightScene);
        double refEv = ReferenceEv(altitudeM, turbidityBeta);

        double targetEv = Math.Clamp(refEv + PerceptiveK * (sceneEv - refEv), EvFloor, refEv);

        return new SkyLight(
            (float)sunDisc,
            relative,
            (float)((sky + nightSky) / ReferenceSkyLux),
            (float)(targetEv - refEv));
    }

    /// <summary>RefEv du contrat (SceneEv à 48°), pour le scénario.</summary>
    internal static double ReferenceEv(double altitudeM, double turbidityBeta = DefaultTurbidity)
    {
        double sunLux = SolarIlluminanceLux * AbsoluteTransmittance(ReferenceElevationDeg, altitudeM, turbidityBeta).Y
            * Math.Sin(ToRadians(ReferenceElevationDeg));
        return SceneEv(sunLux + SkyIlluminanceLux(ReferenceElevationDeg));
    }

    // Formules 2 à 4 : transmittance absolue par canal, après masse d'air de Kasten et Young.
    internal static Vector3 AbsoluteTransmittance(double elevationDeg, double altitudeM, double turbidityBeta)
    {
        double e = Math.Clamp(elevationDeg, 0, 90);
        double airMass = 1 / (Math.Sin(ToRadians(e)) + 0.50572 * Math.Pow(Math.Max(e, 0) + 6.07995, -1.6364));
        double rayleighFactor = Math.Exp(-altitudeM / RayleighScaleHeightM);

        double Channel(int i) => Math.Exp(-(RayleighTau0[i] * rayleighFactor + turbidityBeta * AerosolCoefficient[i]) * airMass);
        return new Vector3((float)Channel(0), (float)Channel(1), (float)Channel(2));
    }

    // Formule 5 : Esky(e), interpolation linéaire de log10(lux) bornée aux extrémités de la table.
    private static double SkyIlluminanceLux(double elevationDeg)
    {
        double[] xs = SkyElevationsDeg;
        if (elevationDeg <= xs[0]) return SkyLuxTable[0];
        if (elevationDeg >= xs[^1]) return SkyLuxTable[^1];

        int i = 0;
        while (elevationDeg > xs[i + 1]) i++;
        double t = (elevationDeg - xs[i]) / (xs[i + 1] - xs[i]);
        double log10Lux = Math.Log10(SkyLuxTable[i]) + t * (Math.Log10(SkyLuxTable[i + 1]) - Math.Log10(SkyLuxTable[i]));
        return Math.Pow(10, log10Lux);
    }

    // Formule 6 : SceneEv = log2(E / 2.5).
    private static double SceneEv(double illuminanceLux) => Math.Log2(illuminanceLux / 2.5);

    internal static double Smoothstep(double a, double b, double x)
    {
        double t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180;
}
