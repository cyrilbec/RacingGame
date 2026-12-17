using Godot;

namespace RacingGame.Client.Godot;

/// <summary>
/// Vent publié par l'hôte (<c>WeatherView.WindVelocity</c>, <c>WindMeanMps</c>, <c>WindScrollMeters</c>), écrit une fois par image dans les
/// globales <c>rg_wind</c> (direction x, z, U, Um) et <c>rg_wind_scroll</c> (m) lues par Wind.gdshaderinc. Sans vent : direction de repli
/// (45°, celle des nuages), vitesses nulles.
/// </summary>
internal sealed class WindField
{
    internal const string WindParameter = "rg_wind";
    internal const string ScrollParameter = "rg_wind_scroll";

    private static readonly StringName WindName = WindParameter, ScrollName = ScrollParameter;

    private Vector4 _publishedWind = new(float.NaN, 0f, 0f, 0f);
    private Vector2 _publishedScroll = new(float.NaN, 0f);

    /// <summary>Direction horizontale unitaire (x, z) ; repli 45° sans vent.</summary>
    internal Vector2 Direction { get; private set; } = CloudField.WindDirection;

    /// <summary>Vitesse moyenne (m/s).</summary>
    internal float MeanMps { get; private set; }

    /// <summary>Vitesse avec rafales (m/s).</summary>
    internal float SpeedMps { get; private set; }

    internal void Present(in RacingGame.Host.WeatherView weather)
    {
        Vector2 horizontal = new(weather.WindVelocity.X, weather.WindVelocity.Z);
        float speed = horizontal.Length();
        if (speed > 1e-4f) Direction = horizontal / speed;
        SpeedMps = speed;
        MeanMps = weather.WindMeanMps;
        // Noms en StringName conservés, valeurs écrites au changement seulement : aucune allocation par image.
        Vector4 wind = new(Direction.X, Direction.Y, SpeedMps, MeanMps);
        if (wind != _publishedWind)
        {
            _publishedWind = wind;
            RenderingServer.GlobalShaderParameterSet(WindName, wind);
        }
        Vector2 scroll = new(weather.WindScrollMeters.X, weather.WindScrollMeters.Z);
        if (scroll != _publishedScroll)
        {
            _publishedScroll = scroll;
            RenderingServer.GlobalShaderParameterSet(ScrollName, scroll);
        }
    }
}
