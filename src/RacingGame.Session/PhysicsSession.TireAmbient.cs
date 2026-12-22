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
        double seconds = tick / (double)Rate.FrequencyHz;
        RacingGame.Physics.Weather.WeatherSample sample = weather.Evaluate(seconds);
        // Route à inertie thermique : fonction pure du temps simulé, rejouée à l'identique par la copie du rejeu.
        float road = weather.RoadTemperatureAt(seconds);
        if (solver is ITireAmbientReceiver player) player.SetTireAmbient(sample.AirTemperatureC, road);
        for (int i = 0; i < _world.Count; i++)
            if (_world.Solver(i) is ITireAmbientReceiver opponent) opponent.SetTireAmbient(sample.AirTemperatureC, road);
    }
}
