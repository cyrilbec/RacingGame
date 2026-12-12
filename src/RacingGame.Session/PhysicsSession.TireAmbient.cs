using RacingGame.Physics.Contracts;

namespace RacingGame.Session;

public sealed partial class PhysicsSession
{
    private RacingGame.Physics.Weather.WeatherTimeline? _tireWeather;

    /// <summary>Lit l'air et la route de la météo pour la thermique des pneus du mode nouveau (joueur et adversaires), toutes les 64 ticks.</summary>
    public void ConfigureTireAmbient(RacingGame.Physics.Weather.WeatherTimeline weather) => _tireWeather = weather ?? throw new ArgumentNullException(nameof(weather));

    private void ApplyTireAmbient(long tick)
    {
        if (_tireWeather is not { } weather || (tick & 63) != 1) return;
        RacingGame.Physics.Weather.WeatherSample sample = weather.Evaluate(tick / (double)Rate.FrequencyHz);
        float road = RacingGame.Physics.Weather.RoadTemperature.Of(in sample);
        if (solver is ITireAmbientReceiver player) player.SetTireAmbient(sample.AirTemperatureC, road);
        for (int i = 0; i < _opponentCount; i++)
            if (_opponentSolvers[i] is ITireAmbientReceiver opponent) opponent.SetTireAmbient(sample.AirTemperatureC, road);
    }
}
