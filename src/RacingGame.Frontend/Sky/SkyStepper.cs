namespace RacingGame.Frontend.Sky;

/// <summary>Décide quand republier le ciel (plan 90, contrat-horloge-seance.md).</summary>
public struct SkyStepper
{
    private const double AngleThresholdDeg = 0.05;
    private const double IntervalSeconds = 2.0;

    private bool _started;
    private double _az, _elev, _time;

    /// <summary>Vrai au premier appel, puis si l'écart angulaire est d'au moins 0,05° ou si 2 s se sont écoulées depuis la dernière publication.</summary>
    public bool ShouldPublish(double sunAzDeg, double sunElevDeg, double realSeconds)
    {
        if (_started)
        {
            double dAz = Math.Abs(sunAzDeg - _az) % 360.0;
            if (dAz > 180.0) dAz = 360.0 - dAz;
            double dEl = Math.Abs(sunElevDeg - _elev);
            double dt = realSeconds - _time;
            if (Math.Max(dAz, dEl) < AngleThresholdDeg && dt >= 0 && dt < IntervalSeconds) return false;
        }
        _started = true;
        _az = sunAzDeg;
        _elev = sunElevDeg;
        _time = realSeconds;
        return true;
    }
}
