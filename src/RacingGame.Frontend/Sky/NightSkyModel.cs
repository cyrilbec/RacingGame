using System.Numerics;

namespace RacingGame.Frontend.Sky;

public readonly record struct NightSky(float MoonDisc, float MoonIlluminanceRel, Vector3 MoonColor, float StarVisibility, float EmissiveScale);

/// <summary>Modèle de nuit (contrat-nuit-modele.md). Signatures seulement : le corps vient au prompt 03.</summary>
public static class NightSkyModel
{
    public const double MoonBoost = 40, MoonZenithLux = 0.27, AirglowLux = 0.002, MoonSkyDiffuseFraction = 0.25, EmissiveK = 0.35;

    /// <summary>Loi de phase f(α) de Krisciunas et Schaefer 1991.</summary>
    public static double PhaseFactor(double phaseAngleDeg) => throw new NotImplementedException();

    public static NightSky Compute(double sunElevDeg, double moonElevDeg, double moonPhaseAngleDeg, double altitudeM, double turbidityBeta) => throw new NotImplementedException();

    /// <summary>Éclairage du ciel avec lune et lueur nocturne (formule 5) : SkyIlluminanceRel, SceneEv, ExposureOffsetEv.</summary>
    public static SkyLight ComputeLight(double sunElevDeg, double moonElevDeg, double moonPhaseAngleDeg, double altitudeM, double turbidityBeta) => throw new NotImplementedException();

    public static Quaternion CelestialRotation(DateTime utc, double latDeg, double lonDeg, double northBearingOfXDeg) => throw new NotImplementedException();

    public static bool HeadlightsOn(double sunElevDeg, float rain01, float fogDensity) => throw new NotImplementedException();

    public static bool TrackLightsOn(double sunElevDeg) => throw new NotImplementedException();
}
