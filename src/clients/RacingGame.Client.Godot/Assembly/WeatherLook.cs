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
    // Dry base read on the engine's own components at construction; the host publishes only factors (contrat-meteo-telemetrie.md).
    private readonly float _drySun, _dryAmbientEnergy, _dryBackground, _drySkyAffect, _dryFogDensity, _drySaturation;
    private readonly Color _dryAmbientColor, _dryFogColor, _drySunColor;
    private readonly float _dryFogLightEnergy;
    private int _skyRevision;
    private readonly bool _dryAdjustment;
    private bool _applied;
    private WeatherLookView _last;

    private static readonly Color CloudAmbientColor = new((float)PresentationConstants.CloudAmbientColorR, (float)PresentationConstants.CloudAmbientColorG,
        (float)PresentationConstants.CloudAmbientColorB);
    private static readonly Color CloudFogColor = new((float)PresentationConstants.CloudFogColorR, (float)PresentationConstants.CloudFogColorG,
        (float)PresentationConstants.CloudFogColorB);

    internal WeatherLook(global::Godot.Environment environment, DirectionalLight3D sun)
    {
        Name = "WeatherLook";
        _environment = environment; _sun = sun;
        _drySun = sun.LightEnergy;
        _drySunColor = sun.LightColor;
        _dryFogLightEnergy = environment.FogLightEnergy;
        _dryAmbientEnergy = environment.AmbientLightEnergy;
        // Bases sèches du moteur ; les facteurs du circuit (look.render) s'y multiplient à l'application, comme ceux de la météo.
        _dryBackground = environment.BackgroundEnergyMultiplier;
        _drySkyAffect = environment.FogSkyAffect;
        _dryAmbientColor = environment.AmbientLightColor;
        _dryFogColor = environment.FogLightColor;
        _dryFogDensity = environment.FogDensity;
        _drySaturation = environment.AdjustmentSaturation;
        _dryAdjustment = environment.AdjustmentEnabled;
    }

    internal global::Godot.Environment Environment => _environment;

    internal global::Godot.Environment? MirrorEnvironment { get; set; }

    internal DirectionalLight3D Sun => _sun;

    /// <summary>Seconde lumière directionnelle (lune), posée par <see cref="SkyDriver"/> ; éteinte en mode Actuel.</summary>
    internal DirectionalLight3D? Moon { get; set; }

    /// <summary>Attributs de caméra actifs (exposition, profondeur de champ), posés par le constructeur du monde ; la plage d'exposition est décalée par <see cref="SkyDriver"/>.</summary>
    internal CameraAttributesPractical? Attributes { get; set; }

    /// <summary>Réapplique la dernière météo avec les facteurs de ciel courants.</summary>
    internal void Reapply() { if (_applied) Apply(_last); }

    /// <summary>Puts back the dry look captured at construction, ground dry (verification: a state without water publishes none).</summary>
    internal void Restore() => Apply(new WeatherLookView
    {
        SunFactor = 1f, AmbientEnergyFactor = 1f, BackgroundFactor = 1f, AmbientColorWeight = 0f, CloudWeight = 0f, FogDensity = _dryFogDensity,
        AdjustmentEnabled = _dryAdjustment ? (byte)1 : (byte)0, AdjustmentSaturation = _drySaturation
    });

    internal void Apply(in WeatherLookView look)
    {
        _last = look; _applied = true;
        _skyRevision = SkyDriver.Revision;
        // Facteurs du ciel à l'heure choisie (1 et blanc en mode Actuel) : multipliés à ceux de la météo.
        _sun.LightEnergy = _drySun * StageLook.SunIntensity * look.SunFactor * SkyDriver.SunEnergyScale;
        _sun.LightColor = new Color(_drySunColor.R * SkyDriver.SunTint.R, _drySunColor.G * SkyDriver.SunTint.G, _drySunColor.B * SkyDriver.SunTint.B);
        _environment.FogLightEnergy = _dryFogLightEnergy * SkyDriver.SkyIlluminanceScale;
        if (Moon is { } moon)
        {
            // Énergie sèche du soleil × éclairement relatif de la lune ; la météo (nuages) l'atténue comme le soleil.
            moon.LightEnergy = _drySun * StageLook.SunIntensity * look.SunFactor * SkyDriver.MoonEnergyScale;
            moon.LightColor = SkyDriver.MoonTint;
            moon.Visible = SkyDriver.MoonEnergyScale > 0f;
        }
        _environment.AmbientLightColor = _dryAmbientColor.Lerp(CloudAmbientColor, look.AmbientColorWeight);
        _environment.AmbientLightEnergy = _dryAmbientEnergy * StageLook.AmbientIntensity * look.AmbientEnergyFactor;
        _environment.BackgroundEnergyMultiplier = _dryBackground * StageLook.SkyLuminance * look.BackgroundFactor;
        _environment.FogLightColor = _dryFogColor.Lerp(CloudFogColor, look.CloudWeight);
        _environment.FogSkyAffect = Mathf.Lerp(_drySkyAffect, (float)PresentationConstants.CloudSkyAffect, look.CloudWeight);
        float fogDensity = look.FogDensity * StageLook.FogDensity;
        _environment.FogDensity = fogDensity;
        // Brouillard volumétrique : suit la densité de profondeur, 0,0015 pour la météo de référence (0,00053).
        _environment.VolumetricFogDensity = 0.0015f * fogDensity / 0.00053f;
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
        if (MirrorEnvironment is { } mirror)
        {
            // Le ciel (ressource partagée), la météo et l'exposition suivent la vue principale.
            mirror.TonemapExposure = _environment.TonemapExposure;
            mirror.AmbientLightColor = _environment.AmbientLightColor;
            mirror.AmbientLightEnergy = _environment.AmbientLightEnergy;
            mirror.BackgroundEnergyMultiplier = _environment.BackgroundEnergyMultiplier;
            mirror.FogLightColor = _environment.FogLightColor;
            mirror.FogLightEnergy = _environment.FogLightEnergy;
            mirror.FogSkyAffect = _environment.FogSkyAffect;
            mirror.FogDensity = _environment.FogDensity;
            mirror.VolumetricFogDensity = _environment.VolumetricFogDensity;
            mirror.AdjustmentEnabled = _environment.AdjustmentEnabled;
            mirror.AdjustmentSaturation = _environment.AdjustmentSaturation;
        }
        OffRoadWetness = look.OffRoadWetness;
        RenderingServer.GlobalShaderParameterSet(OffRoadWetnessParameter, look.OffRoadWetness);
    }

    /// <summary>Applies the look of the frame; no effect while it has not changed.</summary>
    internal void Present(in WeatherLookView next)
    {
        if (_applied && _skyRevision == SkyDriver.Revision && Mathf.IsEqualApprox(next.SunFactor, _last.SunFactor) && Mathf.IsEqualApprox(next.FogDensity, _last.FogDensity)
            && Mathf.IsEqualApprox(next.OffRoadWetness, _last.OffRoadWetness)
            && Mathf.IsEqualApprox(next.AdjustmentSaturation, _last.AdjustmentSaturation)) return;
        Apply(in next);
    }
}
