using RacingGame.Host.Features;
using System.Numerics;
using RacingGame.Frontend.Sky;

namespace RacingGame.Host;

/// <summary>
/// Soleil et ciel publiés dans <see cref="FrameView.Sky"/> (version 19). Mode Date seulement si le réglage le demande et que le site
/// existe ; sinon mode Actuel (valeurs « mode 0 »). L'instant UTC vient de l'horloge de séance et du temps simulé de la vue.
/// </summary>
internal sealed class SkyPublisher : IHostFeature, IResettableFeature
{
    public string Name => "sky";

    private SiteInfo? _site;
    private SessionClock? _clock;
    private SkyStepper _stepper;
    private SkyView _published = Actual;
    private double _realSeconds;
    private double _beta = SkyLightModel.DefaultTurbidity;
    private bool _fogDay;
    private double _sunriseHour = 6;
    private int _sunriseDay = int.MinValue;

    /// <summary>Multiplicateur climatique de la densité du brouillard : sqrt(β/0,08) · (1 + 9F) ; 1 hors mode Date ou sans climat.</summary>
    public float FogScale { get; private set; } = 1f;

    /// <summary>Facteur solaire du mirage, SunDisc · clamp(sin e / 0,5, 0, 1) ; 1 hors mode Date.</summary>
    public float SunHaze { get; private set; } = 1f;

    /// <summary>Numéro de jour (<c>DateOnly.DayNumber</c>) de l'heure locale du circuit, à chaque image ; hôte seul, non publié dans la trame.</summary>
    public int LocalDayNumber { get; private set; }

    /// <summary>Réglage lu au départ de la séance : site (absent : mode Actuel), instant choisi et multiplicateur du temps qui avance.</summary>
    public void Configure(SiteInfo? site, TimeSettings time, int rate = 1, ClimateInfo? climate = null, string stageId = "", uint weatherSeed = 0)
    {
        _site = time.Mode == HostTimeMode.Date ? site : null;
        _clock = null;
        _stepper = default;
        _published = Actual;
        _realSeconds = 0;
        _beta = SkyLightModel.DefaultTurbidity;
        _fogDay = false;
        _sunriseDay = int.MinValue;
        FogScale = 1f;
        SunHaze = 1f;
        if (_site is not { } s) return;
        if (climate is not null)
        {
            DateOnly date = DateOnly.FromDayNumber(time.DayNumber);
            _beta = ClimateModel.Monthly(climate.TurbidityBeta, Math.Min(date.DayOfYear, 365));
            _fogDay = ClimateModel.IsFogDay(climate.FogDays[date.Month - 1], DateTime.DaysInMonth(date.Year, date.Month),
                ClimateModel.Draw(stageId, time.DayNumber, weatherSeed).U2);
        }
        TimeZoneInfo zone = SiteClock.Zone(s.TimeZoneId);
        DateTime start = SiteClock.LocalToUtc(DateOnly.FromDayNumber(time.DayNumber), time.LocalMinutes, zone, out _, out _);
        _clock = new SessionClock(start, rate, zone);
    }

    public void Reset()
    {
        _stepper = default;
        _realSeconds = 0;
    }

    public void Publish(in FrameContext context, ref FrameView view)
    {
        if (_site is not { } site || _clock is null)
        {
            FogScale = 1f;
            SunHaze = 1f;
            view.Sky = Actual;
            return;
        }
        _realSeconds += context.DeltaSeconds;
        DateTime utc = _clock.UtcAt(view.SimulatedSeconds);
        (double azimuth, double elevation) = SolarEphemeris.Position(utc, site.LatitudeDeg, site.LongitudeDeg);
        // Heure locale et indicateur du temps qui avance : publiés à chaque image, même sans republication du ciel.
        (int localDay, float localMinutes, _, _) = _clock.LocalAt(view.SimulatedSeconds);
        LocalDayNumber = localDay;
        if (_sunriseDay != localDay) { _sunriseHour = SunriseHour(site, DateOnly.FromDayNumber(localDay)); _sunriseDay = localDay; }
        FogScale = (float)ClimateModel.FogScale(_beta, _fogDay ? ClimateModel.MorningFogFactor(localMinutes / 60.0, _sunriseHour) : 0);
        SunHaze = _published.SunDisc * (float)Math.Clamp(Math.Sin(elevation * Math.PI / 180) / 0.5, 0, 1);
        if (!_stepper.ShouldPublish(azimuth, elevation, _realSeconds))
        {
            _published.LocalMinutes = localMinutes;
            view.Sky = _published;
            return;
        }
        _published = At(site, utc, _beta, azimuth, elevation, localMinutes);
        view.Sky = _published;
    }

    /// <summary>Ciel du site à une date et une heure locale, sans séance ni brume matinale tirée au sort (aperçu des outils).</summary>
    internal static SkyView At(SiteInfo site, ClimateInfo? climate, int dayNumber, float localMinutes)
    {
        DateOnly date = DateOnly.FromDayNumber(dayNumber);
        DateTime utc = SiteClock.LocalToUtc(date, (int)localMinutes, SiteClock.Zone(site.TimeZoneId), out _, out _);
        (double azimuth, double elevation) = SolarEphemeris.Position(utc, site.LatitudeDeg, site.LongitudeDeg);
        double beta = climate is null ? SkyLightModel.DefaultTurbidity : ClimateModel.Monthly(climate.TurbidityBeta, Math.Min(date.DayOfYear, 365));
        return At(site, utc, beta, azimuth, elevation, localMinutes);
    }

    private static SkyView At(SiteInfo site, DateTime utc, double beta, double azimuth, double elevation, float localMinutes)
    {
        (double moonAz, double moonEl, _) = LunarEphemeris.Position(utc, site.LatitudeDeg, site.LongitudeDeg);
        (double phaseAngle, _) = LunarEphemeris.Phase(utc);
        SkyLight light = NightSkyModel.ComputeLight(elevation, moonEl, phaseAngle, site.AltitudeM, beta);
        NightSky night = NightSkyModel.Compute(elevation, moonEl, phaseAngle, site.AltitudeM, beta);
        Vector3 sunDirection = SkyGeometry.WorldDirection(azimuth, elevation, site.NorthBearingOfXDeg);
        Vector3 moonDirection = SkyGeometry.WorldDirection(moonAz, moonEl, site.NorthBearingOfXDeg);
        return new SkyView
        {
            Mode = 1,
            SunDirection = sunDirection,
            SunDisc = light.SunDisc,
            SunTransmittance = light.SunTransmittanceRel,
            SkyIlluminanceRel = light.SkyIlluminanceRel,
            ExposureOffsetEv = light.ExposureOffsetEv,
            MoonDirection = moonDirection,
            MoonDisc = night.MoonDisc,
            MoonIlluminanceRel = night.MoonIlluminanceRel,
            MoonSurfaceRel = NightSkyModel.MoonSurfaceRel(sunDirection, moonDirection, night.MoonDisc, night.MoonIlluminanceRel),
            MoonColor = night.MoonColor,
            StarVisibility = night.StarVisibility,
            CelestialRotation = NightSkyModel.CelestialRotation(utc, site.LatitudeDeg, site.LongitudeDeg, site.NorthBearingOfXDeg),
            EmissiveScale = night.EmissiveScale,
            TrackLightsOn = NightSkyModel.TrackLightsOn(elevation) ? (byte)1 : (byte)0,
            LocalMinutes = localMinutes,
        };
    }

    /// <summary>Heure locale décimale du lever (élévation de −0,833°), 6 sans lever ce jour-là.</summary>
    private static double SunriseHour(SiteInfo site, DateOnly date)
    {
        try
        {
            TimeZoneInfo zone = SiteClock.Zone(site.TimeZoneId);
            bool below = false;
            for (int minutes = 0; minutes < 24 * 60; minutes += 10)
            {
                DateTime utc = SiteClock.LocalToUtc(date, minutes, zone, out _, out _);
                double e = SolarEphemeris.Position(utc, site.LatitudeDeg, site.LongitudeDeg).ElevationDeg;
                if (e < -0.833) below = true;
                else if (below) return minutes / 60.0;
            }
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentOutOfRangeException) { }
        return 6;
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
        MoonSurfaceRel = 0f,
        MoonColor = Vector3.Zero,
        StarVisibility = 0f,
        CelestialRotation = Quaternion.Identity,
        EmissiveScale = 1f,
        TrackLightsOn = 0,
    };
}
