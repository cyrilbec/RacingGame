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
        RenderingServer.GlobalShaderParameterSet(WindParameter, new Vector4(Direction.X, Direction.Y, SpeedMps, MeanMps));
        RenderingServer.GlobalShaderParameterSet(ScrollParameter, new Vector2(weather.WindScrollMeters.X, weather.WindScrollMeters.Z));
    }
}
