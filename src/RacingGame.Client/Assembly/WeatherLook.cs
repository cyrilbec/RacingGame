using Godot;
using RacingGame.Frontend.Weather;
using RacingGame.Physics.Track;

namespace RacingGame.Client;

/// <summary>
/// Sky, sun, ambient light and fog following the weather published with the water snapshot (cloud cover, intensity), and the
/// global wetness of the ground beyond the band. Every change is smoothed over <see cref="SmoothingSeconds"/>. Without a water
/// state the scene keeps the dry look set by <see cref="WorldEnvironmentBuilder"/> and nothing is written.
/// </summary>
internal sealed partial class WeatherLook : Node
{
    internal const double SmoothingSeconds = WeatherLookModel.SmoothingSeconds;
    internal const string OffRoadWetnessParameter = "rg_offroad_wetness";

    private readonly Godot.Environment _environment;
    private readonly DirectionalLight3D _sun;
    private readonly WeatherLookBase _dry;
    private TrackWaterState? _water;
    private float _clouds, _rain, _ground;

    internal WeatherLook(Godot.Environment environment, DirectionalLight3D sun)
    {
        Name = "WeatherLook";
        _environment = environment; _sun = sun;
        _dry = new(sun.LightEnergy, environment.AmbientLightEnergy, environment.BackgroundEnergyMultiplier, environment.FogSkyAffect,
            ToVector4(environment.AmbientLightColor), ToVector4(environment.FogLightColor));
    }

    /// <summary>Smoothed rain intensity, 0 to 1 (what the sky shows): the rain particles and the windscreen follow it.</summary>
    internal float Rain01 => _rain;

    internal void Bind(TrackWaterState? water)
    {
        _water = water;
        SetProcess(water is not null);
    }

    /// <summary>Le lissage vient de l'hôte (<see cref="Present"/>) : le nœud ne lit plus l'état de l'eau lui-même.</summary>
    internal void UseHostWeather() => SetProcess(false);

    /// <summary>Weather state (cloud excess 0..1, rain 0..1, ground wetness 0..1) turned into the scene look.</summary>
    internal void Apply(float clouds, float rain, float ground)
    {
        _clouds = clouds; _rain = rain; _ground = ground;
        WeatherLookState look = WeatherLookModel.Compute(in _dry, new WeatherInputs(clouds, rain, ground));
        _sun.LightEnergy = look.SunEnergy;
        _environment.AmbientLightColor = ToColor(look.AmbientColor);
        _environment.AmbientLightEnergy = look.AmbientEnergy;
        _environment.BackgroundEnergyMultiplier = look.BackgroundEnergy;
        _environment.FogLightColor = ToColor(look.FogColor);
        _environment.FogSkyAffect = look.FogSkyAffect;
        _environment.FogDensity = look.FogDensity;
        _environment.AdjustmentEnabled = look.AdjustmentEnabled;
        _environment.AdjustmentSaturation = look.AdjustmentSaturation;
        RenderingServer.GlobalShaderParameterSet(OffRoadWetnessParameter, look.OffRoadWetness);
    }

    private static System.Numerics.Vector4 ToVector4(Color c) => new(c.R, c.G, c.B, c.A);
    private static Color ToColor(System.Numerics.Vector4 v) => new(v.X, v.Y, v.Z, v.W);

    public override void _Process(double delta)
    {
        WaterSnapshot? snapshot = _water?.Latest;
        WeatherInputs target = WeatherLookModel.Target(snapshot is not null, snapshot?.CloudCover01 ?? 0f, snapshot?.Intensity ?? 0f,
            snapshot?.OffRoadDepthMeters ?? 0f);
        Present(WeatherLookModel.Smooth(new(_clouds, _rain, _ground), target, delta));
    }

    /// <summary>Applique la météo déjà lissée par l'hôte (<c>GameHost.Weather</c>) ; sans effet si elle n'a pas changé.</summary>
    internal void Present(in WeatherInputs next)
    {
        if (Mathf.IsEqualApprox(next.Clouds, _clouds) && Mathf.IsEqualApprox(next.Rain, _rain) && Mathf.IsEqualApprox(next.Ground, _ground)) return;
        Apply(next.Clouds, next.Rain, next.Ground);
    }
}
