using Godot;
using RacingGame.Physics.Track;

namespace RacingGame.Client;

/// <summary>
/// Sky, sun, ambient light and fog following the weather published with the water snapshot (cloud cover, intensity), and the
/// global wetness of the ground beyond the band. Every change is smoothed over <see cref="SmoothingSeconds"/>. Without a water
/// state the scene keeps the dry look set by <see cref="WorldEnvironmentBuilder"/> and nothing is written.
/// </summary>
internal sealed partial class WeatherLook : Node
{
    internal const double SmoothingSeconds = 2.0;
    internal const string OffRoadWetnessParameter = "rg_offroad_wetness";
    // Cloud cover of the dry preset: the look of the dry scene (sun, sky) is the reference, only clouds above it darken.
    private const float DryCloudCover = 0.2f, DryVisibilityMeters = 2000f, RainVisibilityMeters = 300f, FogDensityPerVisibility = 1.06f;
    private const float OffRoadFullWetnessMeters = 0.001f;

    private readonly Godot.Environment _environment;
    private readonly DirectionalLight3D _sun;
    private readonly float _sunEnergy, _ambientEnergy, _backgroundEnergy, _skyAffect;
    private readonly Color _ambientColor, _fogColor;
    private TrackWaterState? _water;
    private float _clouds, _rain, _ground;

    internal WeatherLook(Godot.Environment environment, DirectionalLight3D sun)
    {
        Name = "WeatherLook";
        _environment = environment; _sun = sun;
        _sunEnergy = sun.LightEnergy; _ambientEnergy = environment.AmbientLightEnergy; _backgroundEnergy = environment.BackgroundEnergyMultiplier;
        _skyAffect = environment.FogSkyAffect; _ambientColor = environment.AmbientLightColor; _fogColor = environment.FogLightColor;
    }

    /// <summary>Smoothed rain intensity, 0 to 1 (what the sky shows): the rain particles and the windscreen follow it.</summary>
    internal float Rain01 => _rain;

    internal void Bind(TrackWaterState? water)
    {
        _water = water;
        SetProcess(water is not null);
    }

    /// <summary>Weather state (cloud excess 0..1, rain 0..1, ground wetness 0..1) turned into the scene look.</summary>
    internal void Apply(float clouds, float rain, float ground)
    {
        _clouds = clouds; _rain = rain; _ground = ground;
        float grey = clouds;
        _sun.LightEnergy = _sunEnergy * (1f - 0.8f * clouds);
        _environment.AmbientLightColor = _ambientColor.Lerp(new Color(0.62f, 0.69f, 0.78f), 0.55f * grey);
        _environment.AmbientLightEnergy = _ambientEnergy * (1f - 0.12f * grey);
        _environment.BackgroundEnergyMultiplier = _backgroundEnergy * (1f - 0.45f * grey);
        _environment.FogLightColor = _fogColor.Lerp(new Color(0.50f, 0.53f, 0.57f), grey);
        _environment.FogSkyAffect = Mathf.Lerp(_skyAffect, 0.9f, grey);
        float visibility = Mathf.Lerp(DryVisibilityMeters, RainVisibilityMeters, rain);
        _environment.FogDensity = FogDensityPerVisibility / visibility;
        _environment.AdjustmentEnabled = grey > 0.001f;
        _environment.AdjustmentSaturation = 1f - 0.35f * grey;
        RenderingServer.GlobalShaderParameterSet(OffRoadWetnessParameter, ground);
    }

    public override void _Process(double delta)
    {
        WaterSnapshot? snapshot = _water?.Latest;
        float clouds = snapshot is null ? 0f : Mathf.Clamp((snapshot.CloudCover01 - DryCloudCover) / (1f - DryCloudCover), 0f, 1f);
        float rain = snapshot is null ? 0f : Mathf.Clamp(snapshot.Intensity / 100f, 0f, 1f);
        float ground = snapshot is null ? 0f : Mathf.Clamp(snapshot.OffRoadDepthMeters / OffRoadFullWetnessMeters, 0f, 1f);
        float k = 1f - Mathf.Exp((float)(-delta / (SmoothingSeconds / 3.0)));
        float c = Mathf.Lerp(_clouds, clouds, k), r = Mathf.Lerp(_rain, rain, k), g = Mathf.Lerp(_ground, ground, k);
        if (Mathf.IsEqualApprox(c, _clouds) && Mathf.IsEqualApprox(r, _rain) && Mathf.IsEqualApprox(g, _ground)) return;
        Apply(c, r, g);
    }
}
