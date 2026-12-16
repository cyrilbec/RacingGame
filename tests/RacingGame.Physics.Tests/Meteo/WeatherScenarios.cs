using RacingGame.Physics.Weather;

internal static class WeatherScenarios
{
    public static void Verify()
    {
        Intensity();
        Interpolation();
        Random();
        PassingShower();
        Validation();
        ZeroAllocation();
    }

    private static void Intensity()
    {
        Require(RainIntensity.ToMillimetersPerHour(0) == 0f, "intensité 0 : 0 mm/h");
        float one = RainIntensity.ToMillimetersPerHour(1);
        Require(MathF.Abs(one - 0.2f * 1.01f) < 0.01f, $"intensité 1 : 0,2 à 1 % ({one})");
        Require(MathF.Abs(RainIntensity.ToMillimetersPerHour(50) - 20.15f) < 1e-3f, "intensité 50 : 20,15 mm/h");
        Require(MathF.Abs(RainIntensity.ToMillimetersPerHour(100) - 80f) < 1e-3f, "intensité 100 : 80 mm/h");
        float previous = 0f;
        for (int i = 1; i <= 100; i++)
        {
            float rate = RainIntensity.ToMillimetersPerHour(i);
            Require(rate > previous, $"strictement croissante en {i}");
            previous = rate;
        }
    }

    private static void Interpolation()
    {
        WeatherKey[] keys = [new(100, 10, 0.2f, 20), new(200, 50, 0.6f, 10)];
        WeatherTimeline timeline = new(keys);
        WeatherSample mid = timeline.Evaluate(150);
        Require(MathF.Abs(mid.Intensity - 30f) < 1e-4f && MathF.Abs(mid.CloudCover01 - 0.4f) < 1e-6f && MathF.Abs(mid.AirTemperatureC - 15f) < 1e-4f,
            "milieu entre deux clés = moyenne");
        Require(MathF.Abs(mid.RainRateMmPerH - RainIntensity.ToMillimetersPerHour(30)) < 1e-4f, "débit du milieu cohérent avec l'échelle");
        Require(timeline.Evaluate(-50).Intensity == 10f && timeline.Evaluate(0).Intensity == 10f && timeline.Evaluate(200).Intensity == 50f && timeline.Evaluate(1e6).Intensity == 50f,
            "constante hors bornes");
        WeatherTimeline fast = new(keys, 20);
        Require(MathF.Abs(fast.Evaluate(7.5).Intensity - timeline.Evaluate(150).Intensity) < 1e-4f, "TimeScale 20 : même valeur 20 fois plus tôt");
        Require(WeatherTimeline.Dry.IsDry && WeatherTimeline.Dry.Evaluate(1234).RainRateMmPerH == 0f && !timeline.IsDry, "Dry et IsDry");
    }

    private static void Random()
    {
        WeatherTimeline a = WeatherPresets.Create(WeatherPreset.Random, 0, 42, 1);
        WeatherTimeline b = WeatherPresets.Create(WeatherPreset.Random, 0, 42, 1);
        Require(a.Keys.Count == b.Keys.Count && a.Keys.Zip(b.Keys).All(p => p.First == p.Second), "même graine : mêmes clés");
        WeatherTimeline c = WeatherPresets.Create(WeatherPreset.Random, 0, 43, 1);
        Require(a.Keys.Count != c.Keys.Count || !a.Keys.Zip(c.Keys).All(p => p.First == p.Second), "graines différentes : chronologies différentes");
        Require(a.Keys[^1].TimeSeconds >= 7200, "au moins 2 h de chronologie");
        double rainy = 0; int samples = 0;
        for (uint seed = 1; seed <= 100; seed++)
        {
            WeatherTimeline timeline = WeatherPresets.Create(WeatherPreset.Random, 0, seed, 1);
            for (double t = 0; t < 7200; t += 10, samples++)
                if (timeline.Evaluate(t).Intensity >= 5f) rainy++;
        }
        double share = rainy / samples;
        Console.WriteLine($"  météo Random : part de temps pluvieux (intensité >= 5) = {share:P1} sur 100 graines");
        Require(share >= 0.25 && share <= 0.55, $"part de temps pluvieux entre 25 % et 55 % ({share:P1})");
    }

    private static void PassingShower()
    {
        WeatherTimeline timeline = WeatherPresets.Create(WeatherPreset.PassingShower, 0, 0, 1);
        float peak = 0f; double peakTime = 0;
        for (double t = 0; t < 1800; t += 1)
        {
            float intensity = timeline.Evaluate(t).Intensity;
            if (intensity > peak) { peak = intensity; peakTime = t; }
        }
        Require(MathF.Abs(peak - 60f) < 1e-3f && peakTime >= 8 * 60 && peakTime <= 16 * 60, $"averse : pic {peak} à {peakTime / 60:F1} min");
        Require(timeline.Evaluate(20 * 60 + 1).Intensity == 0f && timeline.Evaluate(3600).Intensity == 0f, "averse : 0 après 20 min");
        Require(timeline.Evaluate(60).Intensity == 0f, "averse : sec les 5 premières minutes");
        WeatherTimeline settling = WeatherPresets.Create(WeatherPreset.SettlingRain, 0, 0, 1);
        Require(settling.Evaluate(0).Intensity == 10f && settling.Evaluate(1200).Intensity == 70f, "pluie qui s'installe : 10 puis 70");
        WeatherTimeline drying = WeatherPresets.Create(WeatherPreset.Drying, 0, 0, 1);
        Require(drying.Evaluate(0).Intensity == 40f && drying.Evaluate(120).Intensity == 0f, "séchage : 40 puis 0 en 2 min");
        WeatherTimeline constant = WeatherPresets.Create(WeatherPreset.Constant, 30, 0, 5);
        WeatherSample sample = constant.Evaluate(1000);
        Require(sample.Intensity == 30f && MathF.Abs(sample.CloudCover01 - 0.72f) < 1e-5f && MathF.Abs(sample.AirTemperatureC - 16.2f) < 1e-4f && constant.TimeScale == 5, "Constant : nuages et température");
    }

    private static void Validation()
    {
        ExpectInvalid(() => new WeatherTimeline([]), "aucune clé");
        ExpectInvalid(() => new WeatherTimeline([new WeatherKey(0, 101, 0, 20)]), "intensité > 100");
        ExpectInvalid(() => new WeatherTimeline([new WeatherKey(0, -1, 0, 20)]), "intensité < 0");
        ExpectInvalid(() => new WeatherTimeline([new WeatherKey(0, 0, 1.1f, 20)]), "nuages > 1");
        ExpectInvalid(() => new WeatherTimeline([new WeatherKey(0, 0, -0.1f, 20)]), "nuages < 0");
        ExpectInvalid(() => new WeatherTimeline([new WeatherKey(5, 0, 0, 20), new WeatherKey(5, 0, 0, 20)]), "temps non croissants");
        ExpectInvalid(() => new WeatherTimeline([new WeatherKey(5, 0, 0, 20), new WeatherKey(1, 0, 0, 20)]), "temps décroissants");
        ExpectInvalid(() => new WeatherTimeline([new WeatherKey(0, 0, 0, 20)], 0), "timeScale nul");
        ExpectInvalid(() => new WeatherTimeline([new WeatherKey(0, 0, 0, 20)], -1), "timeScale négatif");
    }

    private static void ZeroAllocation()
    {
        WeatherTimeline timeline = WeatherPresets.Create(WeatherPreset.Random, 0, 7, 5);
        float sink = 0f;
        for (int i = 0; i < 2000; i++) sink += timeline.Evaluate(i * 0.37).Intensity; // échauffement
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100_000; i++) sink += timeline.Evaluate(i * 0.07).RainRateMmPerH;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0 && !float.IsNaN(sink), $"Evaluate : 0 octet alloué ({allocated})");
    }

    private static void ExpectInvalid(Action action, string label)
    {
        try { action(); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException($"Météo : {label} aurait dû être refusé.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Météo : {message}");
    }
}
