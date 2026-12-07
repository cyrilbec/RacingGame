using RacingGame.Client.Godot.Assembly;
using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot;

/// <summary>
/// Sky, sun, ambient light and fog following the look the host publishes (<see cref="WeatherLookView"/>: cloud cover and rain,
/// smoothed by the host), and the global wetness of the ground beyond the band.
/// </summary>
internal sealed partial class WeatherLook : Node
{
    internal const string OffRoadWetnessParameter = "rg_offroad_wetness";

    /// <summary>Dernière humidité hors piste appliquée (0..1) : la valeur du paramètre global, relue sans interroger le rendu.</summary>
    internal static float OffRoadWetness { get; private set; }

    private readonly global::Godot.Environment _environment;
    private readonly DirectionalLight3D _sun;
    private readonly WeatherBaseCommand _dry;
    private readonly float _dryFogDensity, _drySaturation;
    private readonly bool _dryAdjustment;
    private bool _applied;
    private WeatherLookView _last;

    internal WeatherLook(global::Godot.Environment environment, DirectionalLight3D sun)
    {
        Name = "WeatherLook";
        _environment = environment; _sun = sun;
        _dry = new(sun.LightEnergy, environment.AmbientLightEnergy, environment.BackgroundEnergyMultiplier, environment.FogSkyAffect,
            ToVector4(environment.AmbientLightColor), ToVector4(environment.FogLightColor));
        _dryFogDensity = environment.FogDensity;
        _drySaturation = environment.AdjustmentSaturation;
        _dryAdjustment = environment.AdjustmentEnabled;
    }

    internal global::Godot.Environment Environment => _environment;

    internal DirectionalLight3D Sun => _sun;

    /// <summary>Dry look of the scene, sent to the host before it starts.</summary>
    internal WeatherBaseCommand Dry => _dry;

    /// <summary>Puts back the dry look captured at construction, ground dry (verification: a state without water publishes none).</summary>
    internal void Restore() => Apply(new WeatherLookView
    {
        SunEnergy = _dry.SunEnergy, AmbientColor = _dry.AmbientColor, AmbientEnergy = _dry.AmbientEnergy, BackgroundEnergy = _dry.BackgroundEnergy,
        FogColor = _dry.FogColor, FogSkyAffect = _dry.SkyAffect, FogDensity = _dryFogDensity,
        AdjustmentEnabled = _dryAdjustment ? (byte)1 : (byte)0, AdjustmentSaturation = _drySaturation
    });

    internal void Apply(in WeatherLookView look)
    {
        _last = look; _applied = true;
        _sun.LightEnergy = look.SunEnergy;
        _environment.AmbientLightColor = ToColor(look.AmbientColor);
        _environment.AmbientLightEnergy = look.AmbientEnergy;
        _environment.BackgroundEnergyMultiplier = look.BackgroundEnergy;
        _environment.FogLightColor = ToColor(look.FogColor);
        _environment.FogSkyAffect = look.FogSkyAffect;
        _environment.FogDensity = look.FogDensity;
        // Brouillard volumétrique : suit la densité de profondeur, 0,0015 pour la météo de référence (0,00053).
        _environment.VolumetricFogDensity = 0.0015f * look.FogDensity / 0.00053f;
        if (RenderQualitySettings.Has(RenderFeature.ColorGrade))
        {
            // Étalonnage : la LUT reste active au sec ; la saturation de la météo ne s'applique que si elle est réglée.
            _environment.AdjustmentEnabled = true;
            _environment.AdjustmentSaturation = look.AdjustmentEnabled != 0 ? look.AdjustmentSaturation : 1f;
        }
        else
        {
            _environment.AdjustmentEnabled = look.AdjustmentEnabled != 0;
            _environment.AdjustmentSaturation = look.AdjustmentSaturation;
        }
        OffRoadWetness = look.OffRoadWetness;
        RenderingServer.GlobalShaderParameterSet(OffRoadWetnessParameter, look.OffRoadWetness);
    }

    private static System.Numerics.Vector4 ToVector4(Color c) => new(c.R, c.G, c.B, c.A);
    private static Color ToColor(System.Numerics.Vector4 v) => new(v.X, v.Y, v.Z, v.W);

    /// <summary>Applies the look of the frame; no effect while it has not changed.</summary>
    internal void Present(in WeatherLookView next)
    {
        if (_applied && Mathf.IsEqualApprox(next.SunEnergy, _last.SunEnergy) && Mathf.IsEqualApprox(next.FogDensity, _last.FogDensity)
            && Mathf.IsEqualApprox(next.OffRoadWetness, _last.OffRoadWetness)
            && Mathf.IsEqualApprox(next.AdjustmentSaturation, _last.AdjustmentSaturation)) return;
        Apply(in next);
    }
}
