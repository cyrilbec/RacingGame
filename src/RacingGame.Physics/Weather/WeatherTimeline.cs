namespace RacingGame.Physics.Weather;

/// <summary>Clé de chronologie, en temps météo (s). Intensity : 0 (sec) à 100.</summary>
public readonly record struct WeatherKey(double TimeSeconds, float Intensity, float CloudCover01, float AirTemperatureC);

public readonly record struct WeatherSample(float Intensity, float RainRateMmPerH, float CloudCover01, float AirTemperatureC);

/// <summary>Chronologie météo déterministe : lissage smoothstep entre clés, constante hors bornes.</summary>
public sealed class WeatherTimeline
{
    private readonly WeatherKey[] _keys;
    private readonly Lazy<RoadTemperatureTrack> _roadTemperature;

    public WeatherTimeline(IReadOnlyList<WeatherKey> keys, double timeScale = 1)
    {
        if (keys is null || keys.Count == 0) throw new ArgumentException("Au moins une clé est requise.", nameof(keys));
        if (!(timeScale > 0) || double.IsInfinity(timeScale)) throw new ArgumentException("timeScale doit être > 0.", nameof(timeScale));
        _keys = new WeatherKey[keys.Count];
        bool dry = true;
        for (int i = 0; i < _keys.Length; i++)
        {
            WeatherKey key = keys[i];
            if (!double.IsFinite(key.TimeSeconds) || !float.IsFinite(key.AirTemperatureC)) throw new ArgumentException($"Clé {i} non finie.", nameof(keys));
            if (!(key.Intensity >= 0f && key.Intensity <= 100f)) throw new ArgumentException($"Clé {i} : intensité hors de [0, 100].", nameof(keys));
            if (!(key.CloudCover01 >= 0f && key.CloudCover01 <= 1f)) throw new ArgumentException($"Clé {i} : nuages hors de [0, 1].", nameof(keys));
            if (i > 0 && !(key.TimeSeconds > _keys[i - 1].TimeSeconds)) throw new ArgumentException($"Clé {i} : temps non croissant.", nameof(keys));
            if (key.Intensity > 0f) dry = false;
            _keys[i] = key;
        }
        TimeScale = timeScale;
        IsDry = dry;
        _roadTemperature = new(() => new RoadTemperatureTrack(this), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public static WeatherTimeline Dry { get; } = new([new WeatherKey(0, 0, 0.2f, 20f)]);

    public IReadOnlyList<WeatherKey> Keys => _keys;

    /// <summary>Temps météo = temps simulé × TimeScale.</summary>
    public double TimeScale { get; }

    public bool IsDry { get; }

    /// <summary>Température de la route (°C) à l'instant simulé donné, avec l'inertie thermique de <see cref="RoadTemperatureTrack"/>.
    /// Fonction pure du temps : sûre entre fils, sans état à sauvegarder. Sans allocation après la première lecture.</summary>
    public float RoadTemperatureAt(double simulatedSeconds) => _roadTemperature.Value.At(simulatedSeconds);

    /// <summary>Sans allocation : smoothstep entre deux clés, constante avant la première et après la dernière.</summary>
    public WeatherSample Evaluate(double simulatedSeconds)
    {
        WeatherKey[] keys = _keys;
        double t = simulatedSeconds * TimeScale;
        if (!(t > keys[0].TimeSeconds)) return Sample(keys[0].Intensity, keys[0].CloudCover01, keys[0].AirTemperatureC);
        int last = keys.Length - 1;
        if (t >= keys[last].TimeSeconds) return Sample(keys[last].Intensity, keys[last].CloudCover01, keys[last].AirTemperatureC);
        int low = 0, high = last; // keys[low].Time <= t < keys[high].Time
        while (high - low > 1)
        {
            int mid = (low + high) >> 1;
            if (keys[mid].TimeSeconds <= t) low = mid; else high = mid;
        }
        WeatherKey a = keys[low], b = keys[high];
        float u = (float)((t - a.TimeSeconds) / (b.TimeSeconds - a.TimeSeconds));
        float s = u * u * (3f - 2f * u);
        return Sample(a.Intensity + (b.Intensity - a.Intensity) * s,
            a.CloudCover01 + (b.CloudCover01 - a.CloudCover01) * s,
            a.AirTemperatureC + (b.AirTemperatureC - a.AirTemperatureC) * s);
    }

    private static WeatherSample Sample(float intensity, float cloud, float temperature) =>
        new(intensity, RainIntensity.ToMillimetersPerHour(intensity), cloud, temperature);
}
