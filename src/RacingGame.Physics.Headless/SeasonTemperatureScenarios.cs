using RacingGame.Host;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Température saisonnière dans la physique (<c>docs/plans/91-saisons-road-atlanta/contrat-temperature-physique.md</c>) : clés des préréglages,
/// évaporation du bas-côté (calculée à la main) et durée de séchage de la chaussée selon la température.
/// </summary>
internal static class SeasonTemperatureScenarios
{
    private const float Tolerance = 1e-4f;
    private const float HalfWidth = TrackWaterScenarios.HalfWidth, CrossSlope = TrackWaterScenarios.CrossSlope;

    public static void Verify()
    {
        Keys();
        Evaporation();
        FilmDryingTimes();
    }

    private static void Keys()
    {
        HostConditions constant = new(HostWeatherPreset.Constant, 50, 0, 1, HostInitialWater.FromWeather, null);
        float warm = (constant with { AirTemperatureC = 30 }).ToReplay().Weather.Evaluate(0).AirTemperatureC;
        Require(MathF.Abs(warm - 27f) <= Tolerance, $"Constant 50 à 30 °C : clé à {warm} (attendu 27)");
        float none = constant.ToReplay().Weather.Evaluate(0).AirTemperatureC;
        Require(MathF.Abs(none - 15f) <= Tolerance, $"Constant 50 sans température : clé à {none} (attendu 15)");

        Require(ReferenceEquals(HostConditions.Dry.ToReplay().Weather, WeatherTimeline.Dry), "Dry sans température : WeatherTimeline.Dry (20 °C)");
        float cold = (HostConditions.Dry with { AirTemperatureC = -5 }).ToReplay().Weather.Evaluate(0).AirTemperatureC;
        Require(MathF.Abs(cold - -5f) <= Tolerance, $"Dry à −5 °C : {cold} (attendu −5)");

        HostConditions shower = new(HostWeatherPreset.PassingShower, 0, 0, 1, HostInitialWater.FromWeather, null) { AirTemperatureC = 10 };
        float rain = shower.ToReplay().Weather.Evaluate(600).AirTemperatureC;
        Require(MathF.Abs(rain - 6.4f) <= Tolerance, $"PassingShower à 10 °C, t = 600 s (intensité 60) : {rain} (attendu 6,4)");

        foreach (WeatherPreset preset in new[] { WeatherPreset.Constant, WeatherPreset.PassingShower, WeatherPreset.SettlingRain, WeatherPreset.Drying, WeatherPreset.Random })
        {
            IReadOnlyList<WeatherKey> four = WeatherPresets.Create(preset, 50, 42, 1).Keys, five = WeatherPresets.Create(preset, 50, 42, 1, 18f).Keys;
            Require(four.SequenceEqual(five), $"{preset} : clés de Create(..., 1) et Create(..., 1, 18) différentes");
        }

        foreach (float bad in new[] { float.NaN, 61f, -31f })
        {
            bool refused = false;
            try { _ = WeatherPresets.Create(WeatherPreset.Constant, 50, 0, 1, bad); } catch (ArgumentOutOfRangeException) { refused = true; }
            Require(refused, $"dryAirC {bad} : ArgumentOutOfRangeException attendue");
        }
    }

    /// <summary>E(T) = 1,05·2^((T − 20)/10) mm/h ; bas-côté final 1,5 − (E + 3)/12 mm après 300 s de météo (15 s simulées au facteur 20).</summary>
    private static void Evaporation()
    {
        (float T, float E, float Depth)[] cases = [(-5f, 0.18562f, 1.2345f), (18f, 0.91408f, 1.1738f), (20f, 1.05f, 1.1625f), (45f, 5.93970f, 0.7550f)];
        foreach ((float t, float e, float depth) in cases)
        {
            TrackWaterState state = Create(new WeatherTimeline([new WeatherKey(0, 0, 0.5f, t)], 20));
            state.Reset(InitialTrackWater.Soaked);
            TrackWaterScenarios.Advance(state, 0, 15);
            float millimeters = state.OffRoadDepthMeters * 1000f;
            Console.WriteLine($"  température : {t:F0} °C, E = {e:F5} mm/h, bas-côté {millimeters:F4} mm après 300 s (attendu {depth:F4})");
            Require(MathF.Abs(millimeters - depth) <= .001f, $"bas-côté à {t:F0} °C : {millimeters:F4} mm après 300 s (attendu {depth:F4} ± 0,001, E = {e:F5} mm/h)");
        }
    }

    /// <summary>Réglage du séchage de <c>TrackWaterScenarios.Drying</c> (I 50 pendant 900 s puis 0, nuages 0,5), facteur de temps 10, au plus 180 min de météo.</summary>
    private static void FilmDryingTimes()
    {
        float[] temperatures = [0f, 18f, 35f];
        double[] minutes = new double[temperatures.Length];
        for (int i = 0; i < temperatures.Length; i++)
        {
            float t = temperatures[i];
            TrackWaterState state = Create(new WeatherTimeline([new WeatherKey(0, 50, .5f, t), new WeatherKey(900, 50, .5f, t), new WeatherKey(901, 0, .5f, t)], 10));
            double now = TrackWaterScenarios.Advance(state, 0, 90.1);
            minutes[i] = -1;
            for (int second = 1; second <= 1080 && minutes[i] < 0; second++)
            {
                now = TrackWaterScenarios.Advance(state, now, 1);
                if (state.DepthMeters(500f, 5f) * 1000f < .05f) minutes[i] = now * 10 / 60;
            }
            Require(minutes[i] > 0, $"film à {t:F0} °C : pas sous 0,05 mm en 180 min de météo");
        }
        Console.WriteLine($"  température : film sous 0,05 mm après {minutes[0]:F1} min à 0 °C, {minutes[1]:F1} min à 18 °C, {minutes[2]:F1} min à 35 °C (temps de météo)");
        Require(minutes[0] > minutes[1] && minutes[1] > minutes[2], $"durées de séchage strictement décroissantes avec la température : {minutes[0]:F1} / {minutes[1]:F1} / {minutes[2]:F1} min");
    }

    private static TrackWaterState Create(WeatherTimeline weather)
        => new(TrackWaterScenarios.StraightRoad(1000f), TrackDrainageMap.Uniform(TrackDrainageMap.CreateLayout(1000f, HalfWidth), CrossSlope), new TrackWaterSettings(), weather);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Température saisonnière : {message}");
    }
}
