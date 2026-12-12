using System.Numerics;

namespace RacingGame.Physics.Weather;

public enum WindMode : byte { FromWeather, Calm, Light, Strong, Storm }

public readonly record struct WindSettings(WindMode Mode, float AzimuthDegrees, uint Seed, bool ActsOnCar);

/// <summary>Vent à l'instant t : moyenne, vitesse avec rafales, direction (vers laquelle il souffle) et vecteur ISO 8855.</summary>
public readonly record struct WindSample(float MeanMps, float SpeedMps, float AzimuthDegrees, Vector3 VelocityMps);

/// <summary>Vent déterministe piloté par la météo : moyenne selon l'intensité, rafales sinusoïdales, direction oscillante. Sans allocation.</summary>
public sealed class WindModel
{
    private const double Golden = 0.6180339887;
    private readonly WeatherTimeline _timeline;
    private readonly WindSettings _settings;
    private readonly double _p0, _p1, _p2, _p3;

    public WindModel(WeatherTimeline timeline, WindSettings settings)
    {
        _timeline = timeline ?? throw new ArgumentNullException(nameof(timeline));
        _settings = settings;
        _p0 = Phase(settings.Seed, 0);
        _p1 = Phase(settings.Seed, 1);
        _p2 = Phase(settings.Seed, 2);
        _p3 = Phase(settings.Seed, 3);
    }

    public WindSettings Settings => _settings;

    public WindSample Evaluate(double simulatedSeconds)
    {
        WeatherSample w = _timeline.Evaluate(simulatedSeconds);
        double intensity = w.Intensity;
        double c = Math.Clamp((w.CloudCover01 - 0.2) / 0.8, 0, 1);
        double u0 = 2 + 3 * c;
        double mean = _settings.Mode switch
        {
            WindMode.Calm => 0,
            WindMode.Light => 3,
            WindMode.Strong => 10,
            WindMode.Storm => 18,
            _ => intensity <= 60 ? u0 + (10 - u0) * intensity / 60 : 10 + 7 * (intensity - 60) / 40,
        };
        double t = simulatedSeconds;
        double g = 0.5 * Math.Sin(2 * Math.PI * t / 23 + _p0)
                 + 0.3 * Math.Sin(2 * Math.PI * t / 7.3 + _p1)
                 + 0.2 * Math.Sin(2 * Math.PI * t / 3.1 + _p2);
        double speed = Math.Max(0, mean * (1 + (0.15 + 0.20 * intensity / 100) * g));
        double theta = _settings.AzimuthDegrees + 20 * Math.Sin(2 * Math.PI * t / 420 + _p3);
        double rad = theta * Math.PI / 180;
        Vector3 velocity = new((float)(speed * Math.Cos(rad)), (float)(-speed * Math.Sin(rad)), 0f);
        return new WindSample((float)mean, (float)speed, (float)theta, velocity);
    }

    /// <summary>Vent au point donné : le champ est advecté par le vent moyen, soit Evaluate(t − (p·ĥ)/max(U, 1)). Calme : Evaluate(t).</summary>
    public WindSample EvaluateAt(double simulatedSeconds, Vector3 positionMeters)
    {
        WindSample now = Evaluate(simulatedSeconds);
        if (now.MeanMps <= 0f) return now;
        double rad = _settings.AzimuthDegrees * Math.PI / 180;
        double along = positionMeters.X * Math.Cos(rad) - positionMeters.Y * Math.Sin(rad);
        if (along == 0) return now;
        return Evaluate(simulatedSeconds - along / Math.Max(now.MeanMps, 1.0));
    }

    private static double Phase(uint seed, int i)
    {
        double x = seed * Golden * (i + 1);
        return 2 * Math.PI * (x - Math.Floor(x));
    }
}
