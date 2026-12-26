using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Client.Godot.Track;
using RacingGame.Host;
using GDictionary = Godot.Collections.Dictionary;
using GArray = Godot.Collections.Array;

namespace RacingGame.Client.Godot;

// Atelier image (tools/godot/look_workshop.gd) : aperçu à chaud d'un aspect de circuit, d'une heure et d'une météo. Rien n'est actif en jeu.
public partial class RacingGameRoot
{
    /// <summary>État de l'aperçu ; null en jeu.</summary>
    private sealed class LookPreview
    {
        public required StageSceneInfo Applied;
        public required List<(Material? Original, Material Active)> Materials;
        public SkyView? Sky;
        public WeatherLookView? Weather;
        public float CloudCover01, Rain01;
        public readonly List<GeometryInstance3D> Highlighted = [];
    }

    private LookPreview? _lookPreview;

    private LookPreview Preview => _lookPreview ??= new LookPreview { Applied = _host!.Info.StageScene!, Materials = StageMaterials.Distinct(_stageVisual!) };

    /// <summary>Ciel et météo imposés par l'atelier, posés sur la vue de l'image avant sa présentation.</summary>
    private void PresentLookPreview()
    {
        if (_view.Version == 0 || _lookPreview is not { } preview) return;
        if (preview.Sky is { } sky) _view.Sky = sky;
        if (preview.Weather is not { } weather) return;
        _view.Weather.Look = weather;
        _view.Weather.CloudCover01 = _view.WeatherFx.CloudCover01 = preview.CloudCover01;
        _view.Weather.Rain01 = preview.Rain01;
    }

    /// <summary>
    /// Applique au circuit chargé l'aspect décrit par <paramref name="lookJson"/> (texte de <c>materials_look.json</c>, non écrit). Rend un message
    /// d'erreur, ou une chaîne vide.
    /// </summary>
    public string PreviewLookForVerification(string lookJson)
    {
        if (_host is not { } host || _stageVisual is not { } visual || _weatherLook is not { } weather) return "La partie n'est pas prête.";
        StageSceneInfo after;
        try
        {
            after = ClientHost.Factory.Descriptions.StageLookPreview(GodotContentStore.ContentRoot, StagePackageId, lookJson);
        }
        catch (InvalidDataException exception)
        {
            return exception.Message;
        }
        LookPreview preview = Preview;
        StageMaterials.Relook(visual, preview.Materials, preview.Applied, after, host.Info.StageScene!);
        preview.Applied = after;
        StageLook.Load(after, false);
        RenderQualitySettings.Apply(GetViewport(), weather);
        _skyDriver?.Rebase();
        weather.Reapply();
        _car?.ConfigureMirrorEnvironment(weather);
        foreach (FilmFinish finish in GetChildren().OfType<FilmFinish>()) finish.ApplyVignette();
        return "";
    }

    /// <summary>Impose l'heure locale du circuit (minutes) à une date ISO ; date vide : retour au ciel de la partie. Faux si le circuit n'a pas de site.</summary>
    public bool PreviewSkyForVerification(string isoDate, float localMinutes)
    {
        if (isoDate.Length == 0)
        {
            if (_lookPreview is { } active) active.Sky = null;
            return true;
        }
        if (!DateOnly.TryParse(isoDate, System.Globalization.CultureInfo.InvariantCulture, out DateOnly date)) return false;
        SkyView sky = ClientHost.Factory.Descriptions.SkyPreview(GodotContentStore.ContentRoot, StagePackageId, date.DayNumber, localMinutes);
        if (sky.Mode == 0) return false;
        Preview.Sky = sky;
        return true;
    }

    /// <summary>Impose une couverture nuageuse et une pluie (0 à 1) ; couverture négative : retour à la météo de la partie.</summary>
    public void PreviewWeatherForVerification(float cloudCover01, float rain01)
    {
        LookPreview preview = Preview;
        bool active = cloudCover01 >= 0f;
        preview.Weather = active ? ClientHost.Factory.Descriptions.WeatherPreview(cloudCover01, rain01) : null;
        preview.CloudCover01 = Math.Max(0f, cloudCover01);
        preview.Rain01 = rain01;
        _host?.SetRainOverride(active ? rain01 : -1f);
    }

    /// <summary>Matériaux du décor : nom, shader (nom de fichier sans extension, « Standard » sinon), famille et nombre de surfaces.</summary>
    public GArray StageMaterialsForVerification()
    {
        GArray result = [];
        if (_stageVisual is not { } visual || _host?.Info.StageScene is not { } scene) return result;
        foreach (var group in StageMaterials.Surfaces(visual).Where(s => s.Instance.IsVisibleInTree()).GroupBy(s => s.Active.ResourceName)
            .Where(g => g.Key.Length > 0).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
            result.Add(Describe(group.First().Active, scene, group.Count()));
        return result;
    }

    private static GDictionary Describe(Material material, StageSceneInfo scene, int surfaces) => new()
    {
        ["name"] = material.ResourceName,
        ["shader"] = material is ShaderMaterial { Shader: { } shader } ? shader.ResourcePath.GetFile().GetBaseName() : "Standard",
        ["family"] = scene.SurfaceFamilies.TryGetValue(material.ResourceName, out int family) ? ClientHost.Factory.Descriptions.FamilyName(family) : "",
        ["surfaces"] = surfaces,
    };

    /// <summary>Surfaces du décor traversées par un rayon, de la plus proche à la plus lointaine, un matériau une seule fois (8 au plus).</summary>
    public GArray PickStageForVerification(Vector3 origin, Vector3 direction)
    {
        GArray result = [];
        if (_stageVisual is not { } visual || _host?.Info.StageScene is not { } scene) return result;
        Dictionary<string, (float Distance, Material Material)> hits = [];
        foreach ((MeshInstance3D instance, int surface, _, Material material) in StageMaterials.Surfaces(visual))
        {
            if (material.ResourceName.Length == 0 || !instance.IsVisibleInTree()) continue;
            Transform3D toLocal = instance.GlobalTransform.AffineInverse();
            Vector3 from = toLocal * origin, along = toLocal.Basis * direction; // non normalisée : le paramètre reste en mètres du monde
            if (!CrossesBox(instance.GetAabb(), from, along)) continue;
            if (Nearest(instance.Mesh, surface, from, along) is { } distance
                && (!hits.TryGetValue(material.ResourceName, out var known) || distance < known.Distance))
                hits[material.ResourceName] = (distance, material);
        }
        foreach ((float distance, Material material) in hits.Values.OrderBy(h => h.Distance).Take(8))
        {
            GDictionary hit = Describe(material, scene, 0);
            hit["distance"] = distance;
            result.Add(hit);
        }
        return result;
    }

    private static bool CrossesBox(Aabb box, Vector3 from, Vector3 along)
    {
        float near = 0f, far = float.MaxValue;
        for (int axis = 0; axis < 3; axis++)
        {
            float low = box.Position[axis] - from[axis], high = low + box.Size[axis];
            if (Math.Abs(along[axis]) < 1e-12f)
            {
                if (low > 0f || high < 0f) return false;
                continue;
            }
            float a = low / along[axis], b = high / along[axis];
            near = Math.Max(near, Math.Min(a, b));
            far = Math.Min(far, Math.Max(a, b));
        }
        return near <= far;
    }

    /// <summary>Distance du premier triangle touché (Möller-Trumbore, deux faces) ; null sans impact.</summary>
    private static float? Nearest(Mesh mesh, int surface, Vector3 from, Vector3 along)
    {
        if (mesh is ArrayMesh array && array.SurfaceGetPrimitiveType(surface) != Mesh.PrimitiveType.Triangles) return null;
        GArray arrays = mesh.SurfaceGetArrays(surface);
        if (arrays.Count == 0) return null;
        Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        int[] indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        int count = indices.Length > 0 ? indices.Length : vertices.Length;
        float best = float.MaxValue;
        for (int i = 0; i + 2 < count; i += 3)
        {
            Vector3 a = vertices[indices.Length > 0 ? indices[i] : i], b = vertices[indices.Length > 0 ? indices[i + 1] : i + 1],
                c = vertices[indices.Length > 0 ? indices[i + 2] : i + 2];
            Vector3 ab = b - a, ac = c - a, p = along.Cross(ac);
            float determinant = ab.Dot(p);
            if (Math.Abs(determinant) < 1e-12f) continue;
            Vector3 toRay = from - a, q = toRay.Cross(ab);
            float u = toRay.Dot(p) / determinant, v = along.Dot(q) / determinant, t = ac.Dot(q) / determinant;
            if (u >= 0f && v >= 0f && u + v <= 1f && t > 0f && t < best) best = t;
        }
        return best < float.MaxValue ? best : null;
    }

    private StandardMaterial3D? _highlight;

    /// <summary>Voile coloré sur les objets qui portent ce matériau ; nom vide : retiré.</summary>
    public void HighlightStageForVerification(string material)
    {
        LookPreview preview = Preview;
        foreach (GeometryInstance3D node in preview.Highlighted) if (IsInstanceValid(node)) node.MaterialOverlay = null;
        preview.Highlighted.Clear();
        if (material.Length == 0 || _stageVisual is not { } visual) return;
        _highlight ??= new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(1f, 0.1f, 0.8f, 0.45f)
        };
        foreach ((MeshInstance3D instance, _, _, Material active) in StageMaterials.Surfaces(visual))
        {
            if (active.ResourceName != material || instance.MaterialOverlay is not null) continue;
            instance.MaterialOverlay = _highlight;
            preview.Highlighted.Add(instance);
        }
    }

    /// <summary>
    /// Valeurs numériques de tout ce que règle <c>materials_look.json</c> : « objet.paramètre » vers texte. Sert au contrôle de l'atelier : un réglage change au moins une
    /// valeur, et un aspect appliqué à chaud donne les mêmes valeurs qu'un chargement.
    /// </summary>
    public GDictionary StageLookStateForVerification()
    {
        GDictionary state = [];
        if (_stageVisual is not { } visual || _weatherLook is not { } weather) return state;
        void Set(string key, Variant value)
        {
            string text = value.VariantType switch
            {
                Variant.Type.Float => Number(value.AsSingle()),
                Variant.Type.Color => Numbers(value.AsColor().R, value.AsColor().G, value.AsColor().B, value.AsColor().A),
                Variant.Type.Vector2 => Numbers(value.AsVector2().X, value.AsVector2().Y),
                Variant.Type.Vector3 => Numbers(value.AsVector3().X, value.AsVector3().Y, value.AsVector3().Z),
                Variant.Type.Vector4 => Numbers(value.AsVector4().X, value.AsVector4().Y, value.AsVector4().Z, value.AsVector4().W),
                Variant.Type.Basis => string.Join(' ', new[] { value.AsBasis().Row0, value.AsBasis().Row1, value.AsBasis().Row2 }.Select(r => Numbers(r.X, r.Y, r.Z))),
                Variant.Type.Bool or Variant.Type.Int => value.ToString(),
                _ => "",
            };
            if (text.Length > 0) state[key] = text;
        }

        HashSet<Material> seen = [];
        Dictionary<string, int> names = [];
        IEnumerable<Material?> all = StageMaterials.Surfaces(visual).Select(s => (Material?)s.Active)
            .Concat(visual.FindChildren("*", "MultiMeshInstance3D", true, false).OfType<MultiMeshInstance3D>().SelectMany(MaterialsOf));
        foreach (Material? material in all)
        {
            if (material is null || !seen.Add(material)) continue;
            string shaderName = material is ShaderMaterial { Shader: { } used } ? used.ResourcePath.GetFile() : "Standard";
            string name = $"{material.ResourceName}/{shaderName}";
            names[name] = names.GetValueOrDefault(name) + 1;
            name += $"#{names[name]}.";
            if (material is BaseMaterial3D standard)
            {
                Set(name + "albedo", standard.AlbedoColor);
                Set(name + "roughness", standard.Roughness);
                Set(name + "specular", standard.MetallicSpecular);
                Set(name + "metallic", standard.Metallic);
            }
            else if (material is ShaderMaterial { Shader: { } shader } values)
                foreach ((StringName uniform, string label, Variant fallback) in UniformsOf(shader))
                {
                    Variant value = values.GetShaderParameter(uniform);
                    Set(name + label, value.VariantType == Variant.Type.Nil ? fallback : value);
                }
        }

        global::Godot.Environment env = weather.Environment;
        foreach (string property in new[] { "tonemap_exposure", "ssao_intensity", "ssao_radius", "ssao_power", "ssao_detail", "ssao_light_affect", "glow_intensity",
            "ambient_light_energy", "background_energy_multiplier", "fog_density", "volumetric_fog_density" })
            Set("environnement." + property, env.Get(property));
        Set("soleil.energie", weather.Sun.LightEnergy);
        ColorGrade.Parameters tones = StageLook.ToneShift();
        Set("tons", new Vector4(tones.Contrast, tones.Saturation, tones.Toe, tones.ShadowContrast));
        Set("chaleur", tones.Warmth);
        Set("vignettage", StageLook.Vignette ?? -1f);
        Set("sol.teinte", (_lookPreview?.Applied ?? _host!.Info.StageScene!).Look.Ground?.Tint ?? 0f);
        int index = 0, jets = 0;
        foreach (Node node in visual.FindChildren("*", "OmniLight3D", true, false).Concat(visual.FindChildren("*", "ReflectionProbe", true, false)))
        {
            index++;
            if (node is OmniLight3D lamp)
            {
                Set($"lampe{index}.couleur", lamp.LightColor);
                Set($"lampe{index}.energie", lamp.LightEnergy);
                Set($"lampe{index}.portee", lamp.OmniRange);
            }
            else if (node is ReflectionProbe probe) Set($"passage{index}.ambiance", probe.AmbientColorEnergy);
        }
        if (visual.GetNodeOrNull("Fountain") is { } fountain)
            foreach (GpuParticles3D jet in fountain.FindChildren("*", "GPUParticles3D", true, false).OfType<GpuParticles3D>())
                if (jet.ProcessMaterial is ParticleProcessMaterial process)
                {
                    jets++;
                    Set($"jet{jets}.vitesse", process.InitialVelocityMax);
                    Set($"jet{jets}.direction", process.Direction);
                }
        return state;
    }

    private readonly Dictionary<Shader, (StringName Uniform, string Label, Variant Default)[]> _uniforms = [];

    /// <summary>Paramètres numériques d'un shader avec leur valeur par défaut (les textures sont ignorées).</summary>
    private (StringName Uniform, string Label, Variant Default)[] UniformsOf(Shader shader)
    {
        if (_uniforms.TryGetValue(shader, out var known)) return known;
        return _uniforms[shader] = [.. shader.GetShaderUniformList().Select(u => u.AsGodotDictionary())
            .Where(u => u["type"].As<Variant.Type>() is not (Variant.Type.Object or Variant.Type.Nil))
            .Select(u => (u["name"].AsStringName(), u["name"].AsString(), RenderingServer.ShaderGetParameterDefault(shader.GetRid(), u["name"].AsStringName())))];
    }

    private static string Number(float value) => value.ToString("G4", System.Globalization.CultureInfo.InvariantCulture);

    private static string Numbers(params float[] values) => string.Join(' ', values.Select(Number));

    private static IEnumerable<Material?> MaterialsOf(MultiMeshInstance3D node)
    {
        yield return node.MaterialOverride;
        if (node.Multimesh?.Mesh is not { } mesh) yield break;
        for (int s = 0; s < mesh.GetSurfaceCount(); s++) yield return mesh.SurfaceGetMaterial(s);
    }
}
