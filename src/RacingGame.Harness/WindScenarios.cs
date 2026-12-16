using RacingGame.Physics;
using System.Numerics;
using RacingGame.Physics.Weather;

namespace RacingGame.Harness;

/// <summary>Modèle de vent : moyennes du contrat, direction, bornes des rafales, calme, reproductibilité au bit, 0 allocation.</summary>
public static partial class WindScenarios
{
    public static void VerifyModel()
    {
        WindSettings fromWeather = new(WindMode.FromWeather, 0f, 0u, true);
        RequireNear(Mean(WeatherTimeline.Dry, fromWeather), 2f, "sec");
        RequireNear(Mean(Timeline(30, 0.2f), fromWeather), 6f, "intensité 30");
        RequireNear(Mean(Timeline(60, 0.2f), fromWeather), 10f, "intensité 60");
        RequireNear(Mean(Timeline(80, 0.2f), fromWeather), 13.5f, "intensité 80");
        RequireNear(Mean(Timeline(100, 0.2f), fromWeather), 17f, "intensité 100");

        WindSample east = new WindModel(WeatherTimeline.Dry, fromWeather with { AzimuthDegrees = 90f }).Evaluate(0);
        Require(MathF.Abs(east.VelocityMps.X) < 1e-4f && MathF.Abs(east.VelocityMps.Y + 2f) < 1e-4f && east.VelocityMps.Z == 0f, $"azimut 90 : {east.VelocityMps}");

        WindModel calm = new(Timeline(80, 0.9f), new(WindMode.Calm, 45f, 7u, true));
        WindModel storm = new(Timeline(80, 0.9f), new(WindMode.Storm, 45f, 7u, true));
        WindModel gusty = new(Timeline(70, 0.6f), new(WindMode.FromWeather, 200f, 123u, true));
        for (int i = 0; i < 20000; i++)
        {
            double t = i * 0.05;
            Require(calm.Evaluate(t).VelocityMps == Vector3.Zero, "calme non nul");
            Bound(storm, t, 80);
            Bound(gusty, t, 70);
        }

        WindModel a = new(Timeline(50, 0.5f), new(WindMode.FromWeather, 30f, 99u, true));
        WindModel b = new(Timeline(50, 0.5f), new(WindMode.FromWeather, 30f, 99u, true));
        for (int i = 0; i < 10000; i++)
        {
            double t = i * 0.037;
            WindSample x = a.Evaluate(t), y = b.Evaluate(t);
            Require(BitConverter.SingleToInt32Bits(x.VelocityMps.X) == BitConverter.SingleToInt32Bits(y.VelocityMps.X)
                && BitConverter.SingleToInt32Bits(x.VelocityMps.Y) == BitConverter.SingleToInt32Bits(y.VelocityMps.Y)
                && x.SpeedMps == y.SpeedMps && x.MeanMps == y.MeanMps && x.AzimuthDegrees == y.AzimuthDegrees, "non reproductible");
        }

        float sink = 0;
        for (int i = 0; i < 100; i++) sink += a.Evaluate(i).SpeedMps;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10000; i++) sink += a.Evaluate(i * 0.01).SpeedMps;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(bytes == 0, $"allocations : {bytes} octets sur 10 000 évaluations (somme {sink})");
    }

    private static WeatherTimeline Timeline(float intensity, float cloud) => new([new WeatherKey(0, intensity, cloud, 15f)]);

    private static float Mean(WeatherTimeline timeline, WindSettings settings)
    {
        WindSample s = new WindModel(timeline, settings).Evaluate(0);
        Require(MathF.Abs(s.SpeedMps - s.MeanMps) < 1e-4f, "t = 0 : U différent de Um");
        return s.SpeedMps;
    }

    private static void Bound(WindModel model, double t, float intensity)
    {
        WindSample s = model.Evaluate(t);
        float limit = (0.15f + 0.2f * intensity / 100f) * s.MeanMps + 1e-4f;
        Require(MathF.Abs(s.SpeedMps - s.MeanMps) <= limit, $"rafale hors borne à t = {t}");
    }

    private static void RequireNear(float actual, float expected, string label) =>
        Require(MathF.Abs(actual - expected) <= 1e-4f, $"{label} : {actual} au lieu de {expected}");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

