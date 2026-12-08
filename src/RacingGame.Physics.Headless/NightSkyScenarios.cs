using System.Numerics;
using RacingGame.Frontend.Sky;

namespace RacingGame.Physics.Headless;

// Contrôle « ciel : nuit » : cas de référence de contrat-nuit-modele.md (altitude 0, beta = 0,08). Échoue tant que le prompt 03 n'est pas fait.
internal static class NightSkyScenarios
{
    private const double Altitude = 0, Beta = 0.08;

    public static void Verify()
    {
        // Loi de phase.
        Abs(NightSkyModel.PhaseFactor(0), 1, 1e-3, "f(0)");
        Abs(NightSkyModel.PhaseFactor(90), 0.0910, 1e-3, "f(90)");

        // Soleil -30°, lune au zénith, pleine.
        NightSky full = NightSkyModel.Compute(-30, 90, 0, Altitude, Beta);
        SkyLight fullLight = NightSkyModel.ComputeLight(-30, 90, 0, Altitude, Beta);
        Rel(full.MoonIlluminanceRel, 1.215e-4, 0.02, "lune au zénith, MoonIlluminanceRel");
        Abs(fullLight.ExposureOffsetEv, -8.81, 0.05, "lune au zénith, ExposureOffsetEv");
        Abs(full.StarVisibility, 0.30, 0.01, "lune au zénith, StarVisibility");

        // Soleil -30°, lune sous l'horizon.
        NightSky dark = NightSkyModel.Compute(-30, -10, 0, Altitude, Beta);
        SkyLight darkLight = NightSkyModel.ComputeLight(-30, -10, 0, Altitude, Beta);
        Require(dark.MoonDisc == 0f, "nuit sans lune : MoonDisc nul");
        Abs(darkLight.ExposureOffsetEv, SkyLightModel.EvFloor - SkyLightModel.ReferenceEv(Altitude), 1e-3, "nuit sans lune, ExposureOffsetEv = plancher");
        Abs(darkLight.ExposureOffsetEv, -10.02, 0.05, "nuit sans lune, ExposureOffsetEv = -10,02");
        Abs(dark.StarVisibility, 1, 0.01, "nuit sans lune, StarVisibility");
        Rel(dark.EmissiveScale, 0.0110, 0.03, "nuit sans lune, EmissiveScale");

        // Soleil 48° : identique au plan 87.
        SkyLight day = NightSkyModel.ComputeLight(48, -30, 0, Altitude, Beta);
        SkyLight reference = SkyLightModel.Reference;
        Require(Math.Abs(day.SunDisc - reference.SunDisc) < 1e-6f && Math.Abs(day.SkyIlluminanceRel - reference.SkyIlluminanceRel) < 1e-6f
            && Math.Abs(day.ExposureOffsetEv - reference.ExposureOffsetEv) < 1e-6f && (day.SunTransmittanceRel - reference.SunTransmittanceRel).Length() < 1e-6f,
            "soleil 48° : identique à Reference du plan 87");

        // Polaris, Road Atlanta (34,2°N ; 83,8°O approx. du site), 2026-06-21 04:00 UTC.
        const double lat = 34.1458, lon = -83.8167, northBearing = 0;
        DateTime utc = new(2026, 6, 21, 4, 0, 0, DateTimeKind.Utc);
        Quaternion q = NightSkyModel.CelestialRotation(utc, lat, lon, northBearing);
        double ra = 37.95 * Math.PI / 180, dec = 89.264 * Math.PI / 180;
        Vector3 polaris = Vector3.Transform(new Vector3((float)(Math.Cos(dec) * Math.Cos(ra)), (float)(Math.Cos(dec) * Math.Sin(ra)), (float)Math.Sin(dec)), q);
        double elevation = Math.Asin(Math.Clamp(polaris.Z, -1f, 1f)) * 180 / Math.PI;
        double azimuth = northBearing - Math.Atan2(polaris.Y, polaris.X) * 180 / Math.PI;
        azimuth = ((azimuth + 180) % 360 + 360) % 360 - 180;
        Abs(elevation, 34.15, 0.6, "Polaris, élévation");
        Abs(azimuth, 0, 1.2, "Polaris, azimut");

        // Règle des phares.
        Require(!NightSkyModel.HeadlightsOn(10, 0, 0.00053f), "phares : soleil 10°, sec, clair, éteints");
        Require(NightSkyModel.HeadlightsOn(2, 0, 0.00053f), "phares : soleil 2°, allumés");
        Require(NightSkyModel.HeadlightsOn(30, 0.5f, 0.00053f), "phares : pluie 0,5, allumés");
        Require(NightSkyModel.HeadlightsOn(30, 0, 0.0016f), "phares : brouillard 0,0016, allumés");
        Require(NightSkyModel.TrackLightsOn(1) && !NightSkyModel.TrackLightsOn(3), "éclairage du circuit : e < 2");
    }

    private static void Abs(double actual, double expected, double tolerance, string what) =>
        Require(Math.Abs(actual - expected) <= tolerance, $"{what} : {actual} au lieu de {expected} (± {tolerance})");

    private static void Rel(double actual, double expected, double tolerance, string what) =>
        Require(Math.Abs(actual - expected) <= tolerance * expected, $"{what} : {actual} au lieu de {expected} (± {tolerance:P0})");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("nuit : " + message);
    }
}
