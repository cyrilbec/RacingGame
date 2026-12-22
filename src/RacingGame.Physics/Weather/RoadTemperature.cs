namespace RacingGame.Physics.Weather;

/// <summary>Température de la route pour la thermique du pneu (estimation de simulation) : l'air plus un gain solaire que les nuages et la pluie suppriment.</summary>
public static class RoadTemperature
{
    /// <summary>Gain solaire maximal de l'asphalte par ciel dégagé (°C).</summary>
    public const float SolarGainC = 12f;

    public static float Of(in WeatherSample sample)
    {
        float wet = Math.Clamp(sample.Intensity / 100f, 0f, 1f);
        return sample.AirTemperatureC + SolarGainC * (1f - Math.Clamp(sample.CloudCover01, 0f, 1f)) * (1f - wet) - 2f * wet;
    }
}

/// <summary>
/// Température de la route avec inertie thermique : premier ordre vers l'équilibre instantané de <see cref="RoadTemperature.Of"/>,
/// <c>dT/dt = (Téq − T) / τ</c>, avec τ = 45 min au soleil (30 à 60 min pour une chaussée épaisse) et 5 min sous la pluie
/// (évaporation, eau froide), interpolé par l'intensité de pluie. Estimation de simulation, non calée sur une mesure.
/// <para>Fonction pure du temps simulé : la table est intégrée une fois par chronologie, au pas fixe de 1 s de temps simulé (exponentielle exacte
/// par pas, équilibre pris au milieu du pas), puis lue par interpolation linéaire ; passé la dernière clé, la route relaxe analytiquement vers
/// l'équilibre final. Aucun état de session à sauvegarder : le joueur, ses adversaires, la copie du rejeu et le rétablissement d'une sauvegarde
/// lisent la même valeur au même instant, quelle que soit la cadence. État initial à l'équilibre : une météo constante donne
/// exactement <see cref="RoadTemperature.Of"/>.</para>
/// </summary>
public sealed class RoadTemperatureTrack
{
    /// <summary>Constante de temps de la chaussée au soleil (s).</summary>
    public const float SunTimeConstantSeconds = 2700f;

    /// <summary>Constante de temps de la chaussée sous pluie pleine (s).</summary>
    public const float RainTimeConstantSeconds = 300f;

    private const double StepSeconds = 1.0;
    private const int MaxSteps = 86400;

    private readonly float[] _table;
    private readonly float _finalEquilibrium;
    private readonly float _finalTimeConstant;

    public RoadTemperatureTrack(WeatherTimeline weather)
    {
        ArgumentNullException.ThrowIfNull(weather);
        double horizon = weather.Keys[^1].TimeSeconds / weather.TimeScale;
        int steps = horizon > 0 ? (int)Math.Min(MaxSteps, Math.Ceiling(horizon / StepSeconds)) : 0;
        _table = new float[steps + 1];
        WeatherSample start = weather.Evaluate(0);
        float temperature = RoadTemperature.Of(in start);
        _table[0] = temperature;
        for (int i = 0; i < steps; i++)
        {
            WeatherSample sample = weather.Evaluate((i + .5) * StepSeconds);
            float target = RoadTemperature.Of(in sample);
            float keep = MathF.Exp((float)(-StepSeconds) / TimeConstant(in sample));
            temperature = target + (temperature - target) * keep;
            _table[i + 1] = temperature;
        }
        WeatherSample end = weather.Evaluate(steps * StepSeconds);
        _finalEquilibrium = RoadTemperature.Of(in end);
        _finalTimeConstant = TimeConstant(in end);
    }

    /// <summary>Température de la route (°C) à l'instant simulé donné.</summary>
    public float At(double simulatedSeconds)
    {
        float[] table = _table;
        if (!(simulatedSeconds > 0)) return table[0];
        double position = simulatedSeconds / StepSeconds;
        int last = table.Length - 1;
        if (position >= last)
        {
            float elapsed = (float)((position - last) * StepSeconds);
            return _finalEquilibrium + (table[last] - _finalEquilibrium) * MathF.Exp(-elapsed / _finalTimeConstant);
        }
        int index = (int)position;
        float fraction = (float)(position - index);
        return table[index] + (table[index + 1] - table[index]) * fraction;
    }

    private static float TimeConstant(in WeatherSample sample)
    {
        float wet = Math.Clamp(sample.Intensity / 100f, 0f, 1f);
        return SunTimeConstantSeconds + (RainTimeConstantSeconds - SunTimeConstantSeconds) * wet;
    }
}
