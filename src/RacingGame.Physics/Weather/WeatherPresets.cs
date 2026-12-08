namespace RacingGame.Physics.Weather;

public enum WeatherPreset : byte { Dry, Constant, PassingShower, SettlingRain, Drying, Random }

/// <summary>Préréglages de chronologie (temps météo). Valeurs initiales, à calibrer.</summary>
public static class WeatherPresets
{
    private const double Minute = 60.0;
    private const float DryAirC = 18f;
    private const float AirCPerIntensity = 0.06f;
    private const double RandomDurationSeconds = 2 * 3600.0;

    /// <summary>Air sec à 18 °C.</summary>
    public static WeatherTimeline Create(WeatherPreset preset, float intensity, uint seed, double timeScale)
        => Create(preset, intensity, seed, timeScale, DryAirC);

    /// <param name="intensity">Préréglage Constant (1 à 100).</param>
    /// <param name="seed">Préréglage Random : xorshift32 interne, mêmes clés sur toute plateforme.</param>
    /// <param name="dryAirC">Température de l'air sec, dans [−30, 60] (la clé est à <c>dryAirC − 0,06·intensité</c>).</param>
    public static WeatherTimeline Create(WeatherPreset preset, float intensity, uint seed, double timeScale, float dryAirC)
    {
        if (!float.IsFinite(dryAirC) || dryAirC < -30f || dryAirC > 60f) throw new ArgumentOutOfRangeException(nameof(dryAirC), "Température de l'air sec dans [-30, 60].");
        List<WeatherKey> keys = [];
        switch (preset)
        {
            case WeatherPreset.Dry:
                keys.Add(Key(dryAirC, 0, 0, 0.2f));
                break;
            case WeatherPreset.Constant:
                if (!(intensity >= 1f && intensity <= 100f)) throw new ArgumentOutOfRangeException(nameof(intensity), "Constant : intensité de 1 à 100.");
                keys.Add(Key(dryAirC, 0, intensity, 0.6f + 0.4f * intensity / 100f));
                break;
            case WeatherPreset.PassingShower:
                keys.Add(Key(dryAirC, 0, 0, 0.9f));
                keys.Add(Key(dryAirC, 5 * Minute, 0, 0.9f));
                keys.Add(Key(dryAirC, 8 * Minute, 60, 0.9f));
                keys.Add(Key(dryAirC, 16 * Minute, 60, 0.9f));
                keys.Add(Key(dryAirC, 20 * Minute, 0, 0.5f));
                break;
            case WeatherPreset.SettlingRain:
                keys.Add(Key(dryAirC, 0, 10, 0.8f));
                keys.Add(Key(dryAirC, 20 * Minute, 70, 1f));
                break;
            case WeatherPreset.Drying:
                keys.Add(Key(dryAirC, 0, 40, 0.9f));
                keys.Add(Key(dryAirC, 2 * Minute, 0, 0.84f));
                keys.Add(Key(dryAirC, 20 * Minute, 0, 0.3f));
                break;
            case WeatherPreset.Random:
                BuildRandom(keys, seed, dryAirC);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(preset));
        }
        return new WeatherTimeline(keys, timeScale);
    }

    private static WeatherKey Key(float dryAirC, double seconds, float intensity, float cloud) =>
        new(seconds, intensity, cloud, dryAirC - AirCPerIntensity * intensity);

    private static void BuildRandom(List<WeatherKey> keys, uint seed, float dryAirC)
    {
        XorShift32 rng = new(seed);
        double t = 0;
        keys.Add(Key(dryAirC, 0, 0, 0.2f));
        while (t < RandomDurationSeconds)
        {
            t += 12 * Minute * (0.5 + rng.NextDouble());        // épisode sec : moyenne 12 min
            keys.Add(Key(dryAirC, t, 0, 0.2f + 0.2f * (float)rng.NextDouble()));
            float peak = 15f + 75f * (float)rng.NextDouble();    // pic de 15 à 90
            float cloud = 0.6f + 0.4f * peak / 100f;
            t += Minute * (2 + 4 * rng.NextDouble());            // montée de 2 à 6 min
            keys.Add(Key(dryAirC, t, peak, cloud));
            t += 8 * Minute * (0.5 + rng.NextDouble());          // palier : moyenne 8 min
            keys.Add(Key(dryAirC, t, peak, cloud));
            t += Minute * (2 + 4 * rng.NextDouble());            // retour au sec de 2 à 6 min
            keys.Add(Key(dryAirC, t, 0, 0.2f + 0.2f * (float)rng.NextDouble()));
        }
    }

    /// <summary>Générateur xorshift32 : suite identique sur toute plateforme.</summary>
    private struct XorShift32
    {
        private uint _state;
        public XorShift32(uint seed) { _state = seed == 0 ? 0x9E3779B9u : seed; for (int i = 0; i < 4; i++) Next(); }
        public uint Next()
        {
            uint x = _state;
            x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            return _state = x;
        }
        /// <summary>Dans [0, 1).</summary>
        public double NextDouble() => (Next() >> 8) * (1.0 / (1 << 24));
    }
}
