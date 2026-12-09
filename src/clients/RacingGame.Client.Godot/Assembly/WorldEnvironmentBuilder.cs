using System.Text.Json;
using Godot;
using RacingGame.Host;
using RacingGame.Client.Godot.Assembly;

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
            AmbientLightSkyContribution = 0.8f,
            AmbientLightColor = new Color(0.78f, 0.79f, 0.75f),
            AmbientLightEnergy = 1.3f,
            FogEnabled = true,
            FogLightColor = new Color(0.55f, 0.66f, 0.80f),
            FogDensity = 0.00053f,
            FogSunScatter = 0.12f,
            FogAerialPerspective = 0.33f,
            FogSkyAffect = 0.22f,
            TonemapMode = global::Godot.Environment.ToneMapper.Agx,
            TonemapExposure = 1.3f,
            // Étalonnage : LUT posée ici, activée par WeatherLook.Apply.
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
            // SDFGI et brouillard volumétrique : rebond sous les ponts, rayons dans la brume.
            // Coupé par défaut : il créait des plaques de luminosité et du scintillement sur la route (Sebring) ; l'ambiance plus forte compense. Réglage explicite « illumination globale » : voir RenderSettingsApply.
            SdfgiEnabled = false,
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
        // Exposition automatique : éclaircit le dessous des ponts sans délaver le ciel. Réglée sur la vue pont.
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
        return new WeatherLook(environment, sun) { Attributes = exposure };
    }

    /// <summary>
    /// Passage sous un ouvrage (clé <c>underpasses</c> de <c>materials_look.json</c>), repère Godot : centre sur l'axe de la route, direction
    /// horizontale, longueur le long de la route, largeur couverte, hauteur de la sous-face au-dessus de l'axe, biais de l'ouvrage (m le long
    /// de la route par m vers la gauche) et énergie d'ambiance sous le toit (0 : pas de sonde intérieure).
    /// </summary>
    internal sealed record Underpass(float Station, Vector3 Center, Vector3 Forward, float Length, float Width, float Ceiling, float Skew, float Ambient);

    /// <summary>Taille du tableau de volumes abrités du shader de pluie.</summary>
    internal const int MaxUnderpasses = SceneConstants.MaxUnderpasses;
    private const float ProbeMargin = 3f, ProbeBlend = 4f, ProbeDepth = 4f, ProbeHeadroom = 1.5f, FixtureDrop = 0.3f;

    /// <summary>Passages du circuit chargé (vide sans la clé) ; posés par <see cref="AddUnderpasses"/>.</summary>
    internal static IReadOnlyList<Underpass> Underpasses { get; private set; } = [];

    /// <summary>
    /// Passages sous les ponts et le tunnel, selon la description de scène du circuit : sondes de reflet intérieures (ambiance assombrie en
    /// fondu, dès Moyen), luminaires visibles avec leur lumière (<c>Look.Lights</c> : position, couleur, portée, énergie, ombres)
    /// et ombres des matériaux nommés (<see cref="MaterialOverride.Shadows"/> : double face des ouvrages contre les fuites de soleil).
    /// Dossier null ou rien de publié : rien ne change. À appeler à chaque chargement de circuit.
    /// </summary>
    internal static void AddUnderpasses(Node3D visual, string? packageDirectory, IReadOnlyList<UnderpassInfo> description,
        IReadOnlyList<MaterialOverride> overrides, IReadOnlyList<PunctualLight> lamps)
    {
        Underpasses = [];
        if (packageDirectory is null) return;
        // Passages : description du cœur (repère ISO, converti ici) ; lampes et ombres viennent de la même description.
        List<Underpass> passes = [.. description.Take(MaxUnderpasses).Select(u => new Underpass(u.Station, CoordinateConverter.ToGodotPosition(u.CenterMeters),
            CoordinateConverter.ToGodotPosition(u.Forward).Normalized(),
            u.LengthMeters, u.WidthMeters, u.CeilingMeters, u.SkewMeters, u.Ambient))];
        List<(Vector3 Position, Color Color, float Range, float Energy, bool Shadows)> lights = [];
        foreach (PunctualLight lamp in lamps)
            switch (lamp.Kind)
            {
                case LightKind.Point:
                    lights.Add((CoordinateConverter.ToGodotPosition(lamp.Position), new Color(lamp.Color.X, lamp.Color.Y, lamp.Color.Z),
                        lamp.Range, lamp.Energy, lamp.CastsShadows));
                    break;
            }
        Dictionary<string, GeometryInstance3D.ShadowCastingSetting> casters = ShadowCasters(overrides);
        if (passes.Count == 0 && lights.Count == 0 && casters.Count == 0) return;
        Underpasses = passes;
        int changed = casters.Count == 0 ? 0 : ApplyShadows(visual, casters);
        Node3D group = new() { Name = "Underpasses" };
        visual.AddChild(group);
        int probes = 0;
        if (RenderQualitySettings.Current >= RenderQuality.Moyen)
            foreach (Underpass pass in passes.Where(p => p.Ambient > 0f))
            {
                float bottom = pass.Center.Y - ProbeDepth, top = pass.Center.Y + pass.Ceiling + ProbeHeadroom;
                Vector3 middle = new(pass.Center.X, 0.5f * (bottom + top), pass.Center.Z);
                // Un ouvrage biais s'étend le long de la route sur la largeur de la chaussée.
                float length = pass.Length + 2f * ProbeMargin + MathF.Abs(pass.Skew) * 10f;
                ReflectionProbe probe = Track.RoadReflectionProbes.CreateInterior(new Vector3(pass.Width, top - bottom, length),
                    pass.Center.Y + 2f - middle.Y, ProbeBlend, pass.Ambient);
                probe.Name = $"UnderpassProbe{probes++}";
                probe.Transform = new Transform3D(Basis.LookingAt(pass.Forward, Vector3.Up), middle);
                group.AddChild(probe);
            }
        Dictionary<Color, BoxMesh> fixtures = [];
        foreach ((Vector3 position, Color color, float range, float energy, bool shadows) in lights)
        {
            if (!fixtures.TryGetValue(color, out BoxMesh? fixture))
                fixtures[color] = fixture = new BoxMesh
                {
                    Size = new Vector3(0.35f, 0.08f, 1.4f),
                    Material = new StandardMaterial3D
                    {
                        AlbedoColor = color, EmissionEnabled = true, Emission = color, EmissionEnergyMultiplier = 3.5f
                    }
                };
            // Le luminaire suit le passage le plus proche.
            Underpass? near = passes.MinBy(p => p.Center.DistanceSquaredTo(position));
            Basis basis = near is null ? Basis.Identity : Basis.LookingAt(near.Forward, Vector3.Up);
            group.AddChild(new MeshInstance3D
            {
                Mesh = fixture, Transform = new Transform3D(basis, position), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            group.AddChild(new OmniLight3D
            {
                Position = position + Vector3.Down * FixtureDrop,
                LightColor = color, LightEnergy = energy, OmniRange = range, OmniAttenuation = 1.2f, LightSpecular = 0.4f,
                ShadowEnabled = shadows, LightIndirectEnergy = 0.3f, LightVolumetricFogEnergy = 0f,
                DistanceFadeEnabled = true, DistanceFadeBegin = 150f, DistanceFadeLength = 40f
            });
        }
        GD.Print($"PASSAGES {packageDirectory.TrimEnd('/').GetFile()} passages={passes.Count} sondes={probes} lampes={lights.Count} ombres={changed}");
    }

    private static Dictionary<string, GeometryInstance3D.ShadowCastingSetting> ShadowCasters(IReadOnlyList<MaterialOverride> overrides)
    {
        Dictionary<string, GeometryInstance3D.ShadowCastingSetting> casters = [];
        foreach (MaterialOverride entry in overrides)
        {
            if (entry.Shadows is not { } mode) continue;
            GeometryInstance3D.ShadowCastingSetting? setting = null;
            switch (mode)
            {
                case ShadowMode.Default:
                    break;
                case ShadowMode.TwoSided:
                    setting = GeometryInstance3D.ShadowCastingSetting.DoubleSided;
                    break;
                case ShadowMode.Off:
                    setting = GeometryInstance3D.ShadowCastingSetting.Off;
                    break;
            }
            if (setting is { } value)
                foreach (string name in entry.Match) casters[name] = value;
        }
        return casters;
    }

    private static int ApplyShadows(Node node, Dictionary<string, GeometryInstance3D.ShadowCastingSetting> casters)
    {
        int count = 0;
        if (node is MeshInstance3D { Mesh: { } mesh } instance && instance.CastShadow == GeometryInstance3D.ShadowCastingSetting.On)
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                if (instance.GetActiveMaterial(surface) is not { } material || !casters.TryGetValue(material.ResourceName, out var setting)) continue;
                instance.CastShadow = setting;
                count++;
                break;
            }
        foreach (Node child in node.GetChildren()) count += ApplyShadows(child, casters);
        return count;
    }

    private static Material? _hdriMaterial;
    private static ShaderMaterial? _skyShaderMaterial;

    /// <summary>
    /// Ciel du préréglage : panorama en Bas, SkyShader sans nuages en Moyen, avec nuages volumétriques
    /// (32 pas, 6 de lumière) en Haut et (64, 8) en Ultra. Appelé par <see cref="RenderQualitySettings.Apply"/>.
    /// </summary>
    internal static void ApplySky(global::Godot.Environment environment)
    {
        Sky sky = environment.Sky;
        // Mode date et heure : Bas prend le ciel procédural sans nuages (le panorama a son soleil figé).
        bool panorama = RenderQualitySettings.Current == RenderQuality.Bas && !SkyDriver.DateMode;
        if (panorama || ResourceLoader.Load<Shader>(SkyShaderPath) is not { } shader)
        {
            if (_hdriMaterial is not null) sky.SkyMaterial = _hdriMaterial;
            sky.ProcessMode = Sky.ProcessModeEnum.Automatic;
            return;
        }
        _skyShaderMaterial ??= new ShaderMaterial { Shader = shader };
        bool noClouds = RenderQualitySettings.Current == RenderQuality.Bas;
        _skyShaderMaterial.SetShaderParameter("cloud_steps", noClouds ? 0 : RenderQualitySettings.CloudSteps);
        _skyShaderMaterial.SetShaderParameter("light_steps", noClouds ? 0 : RenderQualitySettings.CloudLightSteps);
        if (SkyTexture("stars_equatorial.exr") is { } stars) _skyShaderMaterial.SetShaderParameter("stars_tex", stars);
        if (SkyTexture("moon_albedo.png") is { } moon) _skyShaderMaterial.SetShaderParameter("moon_tex", moon);
        sky.SkyMaterial = _skyShaderMaterial;
        // Radiance recalculée en continu (« Ciel en temps réel » actif, ou ciel sans date) ; sinon une capture, relancée toutes les 30 s par SkyDriver.
        bool realtime = !SkyDriver.DateMode || RenderSettingsApply.Value(HostRenderSetting.SkyRealtime) != 0;
        sky.ProcessMode = realtime ? Sky.ProcessModeEnum.Incremental : Sky.ProcessModeEnum.Quality;
        sky.RadianceSize = Sky.RadianceSizeEnum.Size256;
    }

    /// <summary>Force une nouvelle capture de la radiance du ciel (mode Quality : un changement de mode la redemande).</summary>
    internal static void RecaptureSky(global::Godot.Environment environment)
    {
        Sky sky = environment.Sky;
        if (sky.ProcessMode != Sky.ProcessModeEnum.Quality) return;
        sky.ProcessMode = Sky.ProcessModeEnum.Incremental;
        sky.ProcessMode = Sky.ProcessModeEnum.Quality;
    }

    /// <summary>Texture de <c>content/sky</c> (jonction <c>res://sky</c>) ; absente ou non importée : null, ni étoiles ni lune.</summary>
    private static Texture2D? SkyTexture(string file) => ResourceLoader.Exists("res://sky/" + file) ? ResourceLoader.Load<Texture2D>("res://sky/" + file) : null;

    private const string SkyShaderPath = "res://Assembly/SkyShader.gdshader";

    // Soleil du panorama kloofendal_48d (CC0, Poly Haven) : position mesurée sur l'image.
    private const float SkySunU = 0.595f;
    private const float SkySunElevationDegrees = 48f;
}
