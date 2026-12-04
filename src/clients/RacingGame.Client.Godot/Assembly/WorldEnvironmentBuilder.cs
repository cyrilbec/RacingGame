using Godot;

namespace RacingGame.Client.Godot;

/// <summary>Sky, ambient light, post-processing and sun of the driving scene.</summary>
internal static class WorldEnvironmentBuilder
{
    internal static WeatherLook Add(Node3D root)
    {
        const string skyPath = "res://assets/sky/kloofendal_48d_partly_cloudy_puresky_4k.hdr";
        Texture2D? panorama = ResourceLoader.Exists(skyPath) ? ResourceLoader.Load<Texture2D>(skyPath) : null;
        Material skyMaterial = panorama is not null
            ? new PanoramaSkyMaterial { Panorama = panorama }
            : new ProceduralSkyMaterial
            {
                SkyTopColor = new Color(0.19f, 0.33f, 0.51f),
                SkyHorizonColor = new Color(0.79f, 0.73f, 0.68f),
                GroundBottomColor = new Color(0.12f, 0.14f, 0.12f),
                GroundHorizonColor = new Color(0.46f, 0.43f, 0.37f),
                SunAngleMax = 16f,
                UseDebanding = true
            };
        _hdriMaterial = skyMaterial;
        global::Godot.Environment environment = new()
        {
            BackgroundMode = global::Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = skyMaterial },
            AmbientLightSource = global::Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 0.55f,
            AmbientLightColor = new Color(0.78f, 0.79f, 0.75f),
            AmbientLightEnergy = 0.94f,
            FogEnabled = true,
            FogLightColor = new Color(0.55f, 0.66f, 0.80f),
            FogDensity = 0.00053f,
            FogSunScatter = 0.12f,
            FogAerialPerspective = 0.33f,
            FogSkyAffect = 0.22f,
            TonemapMode = global::Godot.Environment.ToneMapper.Agx,
            TonemapExposure = 1.3f,
            // Étalonnage (prompt 22) : LUT posée ici, activée par WeatherLook.Apply.
            AdjustmentColorCorrection = RenderQualitySettings.Has(RenderFeature.ColorGrade) ? ColorGrade.Lut : null,
            SsaoEnabled = true,
            SsaoRadius = 1.0f,
            SsaoIntensity = 0.85f,
            GlowEnabled = true,
            GlowIntensity = 0.35f,
            GlowBloom = 0f,
            GlowHdrThreshold = 1.2f,
            SsrEnabled = true,
            SsrMaxSteps = 64,
            SsrFadeIn = 0.15f,
            SsrFadeOut = 2.0f,
            SsilEnabled = true,
            SsilIntensity = 0.6f,
            SsaoPower = 1.0f,
            SsaoLightAffect = 0.08f,
            // SDFGI et brouillard volumétrique (prompt 12) : rebond sous les ponts, rayons dans la brume.
            SdfgiEnabled = RenderQualitySettings.Has(RenderFeature.Sdfgi),
            SdfgiCascades = 6,
            SdfgiMinCellSize = 0.25f,
            SdfgiYScale = global::Godot.Environment.SdfgiyScale.Scale75Percent,
            SdfgiUseOcclusion = true,
            SdfgiBounceFeedback = 0.5f,
            SdfgiEnergy = 1f,
            VolumetricFogEnabled = RenderQualitySettings.Has(RenderFeature.VolumetricFog),
            VolumetricFogDensity = 0.0015f,
            VolumetricFogAnisotropy = 0.6f,
            VolumetricFogLength = 250f,
            VolumetricFogGIInject = 1f,
            VolumetricFogSkyAffect = 0.3f,
            VolumetricFogTemporalReprojectionEnabled = true
        };
        // Exposition automatique (prompt 03) : éclaircit le dessous des ponts sans délaver le ciel. Réglée sur la vue pont.
        CameraAttributesPractical exposure = new()
        {
            AutoExposureEnabled = RenderQualitySettings.Has(RenderFeature.AutoExposure),
            AutoExposureScale = 0.4f,
            AutoExposureSpeed = 0.5f,
            AutoExposureMinSensitivity = 100f,
            AutoExposureMaxSensitivity = 400f
        };
        WorldEnvironment world = new() { Name = "WorldEnvironment", Environment = environment, CameraAttributes = exposure };
        root.AddChild(world);

        DirectionalLight3D sun = new()
        {
            Name = "Sun",
            Rotation = new Vector3(Mathf.DegToRad(-18f), Mathf.DegToRad(68f), 0f),
            LightColor = new Color(1f, 0.86f, 0.68f),
            LightEnergy = 1.4f,
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
            DirectionalShadowMaxDistance = 325f,
            DirectionalShadowSplit1 = 0.06f,
            DirectionalShadowSplit2 = 0.2f,
            DirectionalShadowSplit3 = 0.5f,
            ShadowBlur = 0.8f,
            LightAngularDistance = 0.5f
        };
        if (panorama is not null)
        {
            // Aligne la lumière sur le soleil du panorama (u = fraction horizontale, élévation en degrés).
            float azimuth = (SkySunU - 0.5f) * Mathf.Tau;
            float elevation = Mathf.DegToRad(SkySunElevationDegrees);
            Vector3 towardSun = new(
                Mathf.Sin(azimuth) * Mathf.Cos(elevation),
                Mathf.Sin(elevation),
                -Mathf.Cos(azimuth) * Mathf.Cos(elevation));
            sun.Basis = Basis.LookingAt(-towardSun, Vector3.Up);
        }
        root.AddChild(sun);
        return new WeatherLook(environment, sun);
    }

    private static Material? _hdriMaterial;
    private static ShaderMaterial? _skyShaderMaterial;

    /// <summary>
    /// Ciel du préréglage (ligne « Ciel » de contrat-qualite.md) : panorama en Bas, SkyShader sans nuages en Moyen, avec nuages volumétriques
    /// (32 pas, 6 de lumière) en Haut et (64, 8) en Ultra. Appelé par <see cref="RenderQualitySettings.Apply"/>.
    /// </summary>
    internal static void ApplySky(global::Godot.Environment environment)
    {
        Sky sky = environment.Sky;
        if (RenderQualitySettings.Current == RenderQuality.Bas || ResourceLoader.Load<Shader>(SkyShaderPath) is not { } shader)
        {
            if (_hdriMaterial is not null) sky.SkyMaterial = _hdriMaterial;
            sky.ProcessMode = Sky.ProcessModeEnum.Automatic;
            return;
        }
        _skyShaderMaterial ??= new ShaderMaterial { Shader = shader };
        _skyShaderMaterial.SetShaderParameter("cloud_steps", RenderQualitySettings.CloudSteps);
        _skyShaderMaterial.SetShaderParameter("light_steps", RenderQualitySettings.CloudLightSteps);
        sky.SkyMaterial = _skyShaderMaterial;
        sky.ProcessMode = Sky.ProcessModeEnum.Incremental;
        sky.RadianceSize = Sky.RadianceSizeEnum.Size256;
    }

    private const string SkyShaderPath = "res://Assembly/SkyShader.gdshader";

    // Soleil du panorama kloofendal_48d (CC0, Poly Haven) : position mesurée sur l'image.
    private const float SkySunU = 0.595f;
    private const float SkySunElevationDegrees = 48f;
}
