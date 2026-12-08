using System.Numerics;
using RacingGame.Frontend.Sky;

namespace RacingGame.Host;

/// <summary>
/// Soleil et ciel publiés dans <see cref="FrameView.Sky"/> (version 18). Mode Date seulement si le réglage le demande et que le site
/// existe ; sinon mode Actuel (valeurs « mode 0 »). L'instant UTC est calculé une fois à la séance.
/// </summary>
internal sealed class SkyPublisher : IFramePublisher
{
    private SiteInfo? _site;
    private DateTime _utc;
    private Quaternion _rotation = Quaternion.Identity;

    /// <summary>Réglage lu au départ de la séance : site (absent : mode Actuel) et instant choisi.</summary>
    public void Configure(SiteInfo? site, TimeSettings time)
    {
        _site = time.Mode == HostTimeMode.Date ? site : null;
        _rotation = Quaternion.Identity;
        if (_site is not { } s) return;
        _utc = SiteClock.LocalToUtc(DateOnly.FromDayNumber(time.DayNumber), time.LocalMinutes, SiteClock.Zone(s.TimeZoneId), out _, out _);
        _rotation = NightSkyModel.CelestialRotation(_utc, s.LatitudeDeg, s.LongitudeDeg, s.NorthBearingOfXDeg);
    }

    /// <summary>Le ciel ne garde aucun état : rien à remettre à zéro.</summary>
    public void Reset() { }

    public void Publish(in FrameContext context, ref FrameView view)
    {
        if (_site is not { } site)
        {
            view.Sky = Actual;
            return;
        }
        (double azimuth, double elevation) = SolarEphemeris.Position(_utc, site.LatitudeDeg, site.LongitudeDeg);
        (double moonAz, double moonEl, _) = LunarEphemeris.Position(_utc, site.LatitudeDeg, site.LongitudeDeg);
        (double phaseAngle, _) = LunarEphemeris.Phase(_utc);
        const double beta = SkyLightModel.DefaultTurbidity;
        SkyLight light = NightSkyModel.ComputeLight(elevation, moonEl, phaseAngle, site.AltitudeM, beta);
        NightSky night = NightSkyModel.Compute(elevation, moonEl, phaseAngle, site.AltitudeM, beta);
        view.Sky = new SkyView
        {
            Mode = 1,
            SunDirection = SkyGeometry.WorldDirection(azimuth, elevation, site.NorthBearingOfXDeg),
            SunDisc = light.SunDisc,
            SunTransmittance = light.SunTransmittanceRel,
            SkyIlluminanceRel = light.SkyIlluminanceRel,
            ExposureOffsetEv = light.ExposureOffsetEv,
            MoonDirection = SkyGeometry.WorldDirection(moonAz, moonEl, site.NorthBearingOfXDeg),
            MoonDisc = night.MoonDisc,
            MoonIlluminanceRel = night.MoonIlluminanceRel,
            MoonColor = night.MoonColor,
            StarVisibility = night.StarVisibility,
            CelestialRotation = _rotation,
            EmissiveScale = night.EmissiveScale,
            TrackLightsOn = NightSkyModel.TrackLightsOn(elevation) ? (byte)1 : (byte)0,
        };
    }

    /// <summary>Valeurs du mode Actuel : rendu d'aujourd'hui, sans soleil imposé.</summary>
    public static SkyView Actual => new()
    {
        Mode = 0,
        SunDirection = Vector3.Zero,
        SunDisc = 1f,
        SunTransmittance = Vector3.One,
        SkyIlluminanceRel = 1f,
        ExposureOffsetEv = 0f,
        MoonDirection = Vector3.Zero,
        MoonDisc = 0f,
        MoonIlluminanceRel = 0f,
        MoonColor = Vector3.Zero,
        StarVisibility = 0f,
        CelestialRotation = Quaternion.Identity,
        EmissiveScale = 1f,
        TrackLightsOn = 0,
    };
}
