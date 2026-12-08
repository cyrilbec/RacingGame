using System.Numerics;
using RacingGame.Frontend.Sky;

namespace RacingGame.Host;

/// <summary>
/// Soleil et ciel publiés dans <see cref="FrameView.Sky"/> (version 17). Mode Date seulement si le réglage le demande et que le site
/// existe ; sinon mode Actuel (valeurs « mode 0 »). L'instant UTC est calculé une fois à la séance.
/// </summary>
internal sealed class SkyPublisher : IFramePublisher
{
    private SiteInfo? _site;
    private DateTime _utc;

    /// <summary>Réglage lu au départ de la séance : site (absent : mode Actuel) et instant choisi.</summary>
    public void Configure(SiteInfo? site, TimeSettings time)
    {
        _site = time.Mode == HostTimeMode.Date ? site : null;
        if (_site is not { } s) return;
        _utc = SiteClock.LocalToUtc(DateOnly.FromDayNumber(time.DayNumber), time.LocalMinutes, SiteClock.Zone(s.TimeZoneId), out _, out _);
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
        SkyLight light = SkyLightModel.Compute(elevation, site.AltitudeM);
        view.Sky = new SkyView
        {
            Mode = 1,
            SunDirection = SkyGeometry.WorldDirection(azimuth, elevation, site.NorthBearingOfXDeg),
            SunDisc = light.SunDisc,
            SunTransmittance = light.SunTransmittanceRel,
            SkyIlluminanceRel = light.SkyIlluminanceRel,
            ExposureOffsetEv = light.ExposureOffsetEv,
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
    };
}
