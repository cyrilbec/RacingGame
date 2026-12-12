using System.Numerics;

namespace RacingGame.Frontend.Sky;

public readonly record struct NightSky(float MoonDisc, float MoonIlluminanceRel, Vector3 MoonColor, float StarVisibility, float EmissiveScale);

/// <summary>Modèle de nuit (contrat-nuit-modele.md). Contrat : contrat-nuit-modele.md.</summary>
public static class NightSkyModel
{
    public const double MoonBoost = 40, MoonZenithLux = 0.27, AirglowLux = 0.002, MoonSkyDiffuseFraction = 0.25, EmissiveK = 0.35;

    /// <summary>Loi de phase f(α) de Krisciunas et Schaefer 1991.</summary>
    public static double PhaseFactor(double phaseAngleDeg)
    {
        double a = Math.Abs(phaseAngleDeg);
        return Math.Pow(10, -0.4 * (0.026 * a + 4e-9 * a * a * a * a));
    }

    /// <summary>
    /// Éclat de surface équivalent pleine lune : l'éclairement relatif contient la loi de phase, pas la surface éclairée.
    /// Phase = angle entre la direction de la lune et l'opposé de celle du soleil (repère indifférent) ; 0 si la lune est couchée.
    /// </summary>
    public static float MoonSurfaceRel(Vector3 sunDirection, Vector3 moonDirection, float moonDisc, float moonIlluminanceRel)
    {
        if (moonDirection.LengthSquared() <= 0.5f || moonDisc <= 0f || moonIlluminanceRel <= 0f) return 0f;
        Vector3 toSun = sunDirection.LengthSquared() > 1e-12f ? Vector3.Normalize(sunDirection) : Vector3.Zero;
        float cosPhase = Math.Clamp(-Vector3.Dot(toSun, Vector3.Normalize(moonDirection)), -1f, 1f);
        float phaseDeg = (float)(Math.Acos(cosPhase) * 180 / Math.PI);
        return moonIlluminanceRel / Math.Max((float)PhaseFactor(phaseDeg), 1e-3f);
    }

    /// <summary>Éclairement normal de la lune En (lux, formule 2), nul sous l'horizon.</summary>
    internal static double MoonNormalLux(double moonElevDeg, double phaseAngleDeg, double altitudeM, double beta)
    {
        double disc = SkyLightModel.Smoothstep(-0.8, 0.8, moonElevDeg);
        if (disc <= 0) return 0;
        double tv = SkyLightModel.AbsoluteTransmittance(moonElevDeg, altitudeM, beta).Y;
        double tz = SkyLightModel.AbsoluteTransmittance(90, altitudeM, beta).Y;
        return MoonZenithLux * PhaseFactor(phaseAngleDeg) * (tv / tz) * disc;
    }

    public static NightSky Compute(double sunElevDeg, double moonElevDeg, double moonPhaseAngleDeg, double altitudeM, double turbidityBeta)
    {
        double disc = SkyLightModel.Smoothstep(-0.8, 0.8, moonElevDeg);
        double en = MoonNormalLux(moonElevDeg, moonPhaseAngleDeg, altitudeM, turbidityBeta);
        double tRef = SkyLightModel.AbsoluteTransmittance(SkyLightModel.ReferenceElevationDeg, altitudeM, turbidityBeta).Y;
        double rel = MoonBoost * en / (SkyLightModel.SolarIlluminanceLux * tRef);

        Vector3 t = SkyLightModel.AbsoluteTransmittance(moonElevDeg, altitudeM, turbidityBeta);
        Vector3 t90 = SkyLightModel.AbsoluteTransmittance(90, altitudeM, turbidityBeta);
        Vector3 color = new Vector3(0.70f, 0.80f, 1.00f) * (t / t90);
        float max = Math.Max(color.X, Math.Max(color.Y, color.Z));
        color = max > 0 ? color / max : new Vector3(0.70f, 0.80f, 1.00f);

        double k = (1 + Math.Cos(moonPhaseAngleDeg * Math.PI / 180)) / 2;
        double stars = (1 - SkyLightModel.Smoothstep(-15, -6, sunElevDeg)) * (1 - 0.7 * k * SkyLightModel.Smoothstep(0, 30, moonElevDeg));

        SkyLight light = ComputeLight(sunElevDeg, moonElevDeg, moonPhaseAngleDeg, altitudeM, turbidityBeta);
        double emissive = Math.Pow(2, light.ExposureOffsetEv * (1 - EmissiveK));
        return new NightSky((float)disc, (float)rel, color, (float)stars, (float)Math.Min(emissive, 1));
    }

    /// <summary>Éclairage du ciel avec lune et lueur nocturne (formule 5) : SkyIlluminanceRel, SceneEv, ExposureOffsetEv.</summary>
    public static SkyLight ComputeLight(double sunElevDeg, double moonElevDeg, double moonPhaseAngleDeg, double altitudeM, double turbidityBeta) =>
        SkyLightModel.Compute(sunElevDeg, altitudeM, turbidityBeta, moonElevDeg, moonPhaseAngleDeg);

    /// <summary>Équatorial J2000 vers monde ISO : images de (α0,δ0), (α90,δ0) et du pôle, sans réfraction.</summary>
    public static Quaternion CelestialRotation(DateTime utc, double latDeg, double lonDeg, double northBearingOfXDeg)
    {
        double jd = SkyTime.JulianDay(utc);
        // Précession J2000 vers la date (Meeus 21.2, IAU 1976), avant le passage au repère local.
        double t = (jd - 2451545.0) / 36525.0, r = Math.PI / 180 / 3600;
        double zeta = (2306.2181 * t + 0.30188 * t * t + 0.017998 * t * t * t) * r;
        double zz = (2306.2181 * t + 1.09468 * t * t + 0.018203 * t * t * t) * r;
        double theta = (2004.3109 * t - 0.42665 * t * t - 0.041833 * t * t * t) * r;
        double rad = Math.PI / 180;
        Vector3 Image(double ra, double dec)
        {
            double a = ra * rad, d = dec * rad;
            double x0 = Math.Cos(d) * Math.Cos(a), y0 = Math.Cos(d) * Math.Sin(a), z0 = Math.Sin(d);
            double cz = Math.Cos(zeta), sz = Math.Sin(zeta), cZ = Math.Cos(zz), sZ = Math.Sin(zz), ct = Math.Cos(theta), st = Math.Sin(theta);
            double x1 = cz * x0 - sz * y0, y1 = sz * x0 + cz * y0;
            double x2 = ct * x1 - st * z0, z2 = st * x1 + ct * z0;
            double x3 = cZ * x2 - sZ * y1, y3 = sZ * x2 + cZ * y1;
            double raD = Math.Atan2(y3, x3) / rad, decD = Math.Asin(Math.Clamp(z2, -1, 1)) / rad;
            var (az, el) = SkyTime.Horizontal(raD, decD, jd, latDeg, lonDeg);
            return SkyGeometry.WorldDirection(az, el, northBearingOfXDeg);
        }
        Vector3 x = Image(0, 0), y = Image(90, 0), z = Image(0, 90);
        var m = new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1);
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(m));
    }

    public static bool HeadlightsOn(double sunElevDeg, float rain01, float fogDensity) => sunElevDeg < 3 || rain01 > 0.2f || fogDensity >= 0.0016f;

    public static bool TrackLightsOn(double sunElevDeg) => sunElevDeg < 2;
}
