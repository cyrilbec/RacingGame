using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Réglage à chaud (atelier image, <c>tools/godot/look_workshop.gd</c>) : repose sur les matériaux déjà en place les valeurs d'une nouvelle description,
/// sans recharger le circuit. Ce qui change la nature d'un matériau (familles, rôles, transparence, ombres, style d'herbe) demande un rechargement.
/// </summary>
internal static partial class StageMaterials
{
    private static readonly StringName BaseTintMeta = "rg_base_tint";
    private const float DefaultPebbleMeters = 0.012f, DefaultSoilTile = 0.5f, DefaultSoilRelief = 0.03f; // défauts de SoilGround.gdshader

    private static Color Tinted(Color c, float r, float g, float b)
    {
        // AlbedoColor est en sRGB, le facteur est linéaire.
        Color linear = c.SrgbToLinear();
        return new Color(linear.R * r, linear.G * g, linear.B * b, c.A).LinearToSrgb();
    }

    /// <summary>Surfaces du décor avec leur matériau d'origine (GLB) et le matériau affiché.</summary>
    internal static IEnumerable<(MeshInstance3D Instance, int Surface, Material? Original, Material Active)> Surfaces(Node3D visual)
    {
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? original = mesh.SurfaceGetMaterial(surface);
                if ((instance.GetSurfaceOverrideMaterial(surface) ?? original) is { } active) yield return (instance, surface, original, active);
            }
        }
    }

    /// <summary>Matériaux affichés, une fois chacun, avec leur matériau d'origine : liste gardée par l'appelant, le parcours du décor coûte des dizaines de millisecondes.</summary>
    internal static List<(Material? Original, Material Active)> Distinct(Node3D visual)
    {
        HashSet<Material> seen = [];
        return [.. Surfaces(visual).Where(s => seen.Add(s.Active)).Select(s => (s.Original, s.Active))];
    }

    /// <param name="materials">Matériaux du décor (<see cref="Distinct"/>).</param>
    /// <param name="before">Description actuellement appliquée (facteurs de couleur à défaire).</param>
    /// <param name="after">Description à appliquer.</param>
    /// <param name="loaded">Description du chargement : entrées multicouches, familles et passages en place.</param>
    internal static void Relook(Node3D visual, IReadOnlyList<(Material? Original, Material Active)> materials, StageSceneInfo before, StageSceneInfo after, StageSceneInfo loaded)
    {
        Host.StageLook look = after.Look;
        SurfaceLayers layers = ReadLayers(look.Layers);
        Dictionary<string, MaterialOverride[]> entries = ByMaterial(look.Materials), oldEntries = ByMaterial(before.Look.Materials);
        Dictionary<string, System.Numerics.Vector3> oldFactors = Factors(oldEntries), newFactors = Factors(entries);
        Dictionary<string, string> multilayerJson = loaded.MultilayerMaterials.ToDictionary(m => m.Material, m => m.EntryJson);
        Dictionary<string, MaterialTuningInfo> tunings = after.Values.Multilayer.ToDictionary(t => t.Material);
        Basis grass = ToneBasis(look.Vegetation?.Grass), foliage = ToneBasis(look.Vegetation?.Foliage);
        RenderingServer.GlobalShaderParameterSet("rg_ground_tint", look.Ground?.Tint ?? 0f);

        foreach ((Material? original, Material active) in materials)
        {
            string name = active.ResourceName;
            Recolor(active, oldFactors, newFactors);
            entries.TryGetValue(name, out MaterialOverride[]? overrides);
            if (active is BaseMaterial3D standard)
            {
                // Vitrages, véhicules et coques : leur famille impose rugosité et reflets après les réglages du circuit.
                bool imposed = after.SurfaceFamilies.TryGetValue(name, out int family)
                    && (SurfaceFamily)family is SurfaceFamily.Vitrage or SurfaceFamily.Vehicule or SurfaceFamily.Coque;
                if (!imposed) Refinish(standard, overrides);
                continue;
            }
            if (active is not ShaderMaterial shader) continue;
            if (shader.Shader?.ResourcePath != WaterShaderPath && original is BaseMaterial3D standardSource && (overrides is not null || oldEntries.ContainsKey(name))) Refinish(shader, standardSource, overrides);
            switch (shader.Shader?.ResourcePath)
            {
                case MultilayerShaderPath:
                    if (multilayerJson.TryGetValue(name, out string? json))
                    {
                        MultilayerValues(shader, json);
                        if (tunings.TryGetValue(name, out MaterialTuningInfo? tuning)) Override(shader, tuning);
                    }
                    shader.SetShaderParameter("color_tone", ToneBasis(layers.RoadTone.GetValueOrDefault(name)?.Color));
                    if (shader.GetShaderParameter("grass_surface").AsBool()) shader.SetShaderParameter("grass_tone", grass);
                    SurfaceLayer? slab = shader.GetShaderParameter("replace_base").AsBool() ? null : layers.SlabTint.GetValueOrDefault(name);
                    shader.SetShaderParameter("slab_cells", slab?.Cells is { } cells ? new Vector2(cells.X, cells.Y) : Vector2.Zero);
                    shader.SetShaderParameter("slab_tint", slab?.Tint ?? 0f);
                    break;
                case RoadSurfaceShaderPath:
                    SurfaceLayer? road = layers.RoadTone.GetValueOrDefault(name);
                    shader.SetShaderParameter("color_tone", ToneBasis(road?.Color));
                    float roughness = overrides?.LastOrDefault(o => o.RoughnessFactor is not null)?.RoughnessFactor
                        ?? (original is BaseMaterial3D source && source.HasMeta(BaseRoughnessMeta) ? source.GetMeta(BaseRoughnessMeta).AsSingle()
                            : shader.GetMeta(BaseRoughnessMeta, 1f).AsSingle());
                    shader.SetShaderParameter("roughness_value", Math.Max(roughness, road?.Roughness ?? 0f));
                    break;
                case SoilShaderPath:
                    SurfaceLayer? soil = layers.SoilDetail.GetValueOrDefault(name);
                    shader.SetShaderParameter("texture_tile", soil?.Tile ?? DefaultSoilTile);
                    shader.SetShaderParameter("relief", soil?.Relief ?? DefaultSoilRelief);
                    shader.SetShaderParameter("pebble_amp", soil?.Pebble ?? (shader.GetShaderParameter("use_texture").AsBool() ? DefaultPebbleMeters : 0f));
                    shader.SetShaderParameter("tint", shader.GetMeta(BaseTintMeta, Vector3.One).AsVector3() * (soil?.TintScale ?? 1f));
                    break;
                case TrackSurfaceShaderPath or TrackSurfaceTwoSidedShaderPath:
                    shader.SetShaderParameter("family_streak", layers.Streaks.GetValueOrDefault(name)?.Strength ?? 0f);
                    // Comme au chargement : seuls les matériaux de la famille béton portent les blocs.
                    bool concrete = loaded.SurfaceFamilies.TryGetValue(name, out int wallFamily) && (SurfaceFamily)wallFamily == SurfaceFamily.Beton;
                    if (concrete && layers.WallBlocks.TryGetValue(name, out SurfaceLayer? wall)) ApplyWallValues(shader, wall);
                    else
                    {
                        shader.SetShaderParameter("wall_albedo_max", 0f);
                        shader.SetShaderParameter("wall_joint_spacing", 0f);
                    }
                    break;
                case GrassShaderPath:
                    shader.SetShaderParameter("color_tone", grass);
                    shader.SetShaderParameter("max_luma", Math.Clamp(look.Ground?.MaxLuma ?? 0f, 0f, 2f));
                    shader.SetShaderParameter("backlight_specular", Math.Clamp(look.Ground?.Backlight ?? 0f, 0f, 1f));
                    break;
                case FoliageShaderPath or FoliageTwoSidedShaderPath:
                    shader.SetShaderParameter("color_tone", foliage);
                    break;
            }
        }
        visual.GetNodeOrNull<GrassBlades>("GrassBlades")?.SetTone(grass);
        visual.GetChildren().OfType<VegetationField>().FirstOrDefault()?.Relook(look.Vegetation);
        RelookLights(visual, loaded, after);
        if (!before.Look.Emitters.SequenceEqual(look.Emitters))
        {
            if (visual.GetNodeOrNull("Fountain") is { } fountain) { visual.RemoveChild(fountain); fountain.QueueFree(); }
            AttachFountain(visual, visual.Name.ToString(), look.Emitters);
        }
    }

    private static Dictionary<string, MaterialOverride[]> ByMaterial(IReadOnlyList<MaterialOverride> overrides) =>
        overrides.SelectMany(o => o.Match.Select(name => (name, o))).GroupBy(p => p.name).ToDictionary(g => g.Key, g => g.Select(p => p.o).ToArray());

    /// <summary>Facteur de couleur total par matériau : les entrées qui le nomment se multiplient, comme au chargement.</summary>
    private static Dictionary<string, System.Numerics.Vector3> Factors(Dictionary<string, MaterialOverride[]> entries) =>
        entries.Where(p => p.Value.Any(o => o.ColorFactor is not null))
            .ToDictionary(p => p.Key, p => p.Value.Aggregate(System.Numerics.Vector3.One, (f, o) => f * (o.ColorFactor ?? System.Numerics.Vector3.One)));

    private static void Recolor(Material material, Dictionary<string, System.Numerics.Vector3> before, Dictionary<string, System.Numerics.Vector3> after)
    {
        System.Numerics.Vector3 from = before.GetValueOrDefault(material.ResourceName, System.Numerics.Vector3.One),
            to = after.GetValueOrDefault(material.ResourceName, System.Numerics.Vector3.One);
        if (from == to) return;
        System.Numerics.Vector3 k = to / from; // facteurs bornés par le cœur au-dessus de zéro
        if (material is BaseMaterial3D standard) standard.AlbedoColor = Tinted(standard.AlbedoColor, k.X, k.Y, k.Z);
        else if (material is ShaderMaterial shader)
        {
            if (shader.GetShaderParameter("albedo_color") is { VariantType: Variant.Type.Color } color)
                shader.SetShaderParameter("albedo_color", Tinted(color.AsColor(), k.X, k.Y, k.Z));
            else if (shader.HasMeta(BaseTintMeta))
            {
                Vector3 tint = shader.GetMeta(BaseTintMeta).AsVector3();
                Color c = Tinted(new Color(tint.X, tint.Y, tint.Z), k.X, k.Y, k.Z);
                shader.SetMeta(BaseTintMeta, new Vector3(c.R, c.G, c.B));
            }
            else if (shader.GetShaderParameter("tint") is { VariantType: Variant.Type.Color } groundTint)
                shader.SetShaderParameter("tint", Tinted(groundTint.AsColor(), k.X, k.Y, k.Z));
        }
    }

    /// <summary>Rugosité et reflets d'un matériau standard : valeurs du GLB, puis les réglages du circuit dans l'ordre.</summary>
    private static void Refinish(BaseMaterial3D material, MaterialOverride[]? overrides)
    {
        if (overrides is null && !material.HasMeta(BaseRoughnessMeta)) return;
        RememberBase(material);
        material.Roughness = material.GetMeta(BaseRoughnessMeta).AsSingle();
        material.MetallicSpecular = material.GetMeta(BaseSpecularMeta).AsSingle();
        material.Metallic = material.GetMeta(BaseMetallicMeta).AsSingle();
        foreach (MaterialOverride entry in overrides ?? [])
            Override(material, new MaterialOverride { RoughnessFactor = entry.RoughnessFactor, SpecularFactor = entry.SpecularFactor });
    }

    /// <summary>
    /// Même réglage sur un shader qui a repris au chargement la rugosité et les reflets du matériau standard ; les shaders sans ces paramètres
    /// (familles, sols, herbe) ont leur propre rugosité et ne changent pas, comme au chargement.
    /// </summary>
    private static void Refinish(ShaderMaterial shader, BaseMaterial3D original, MaterialOverride[]? overrides)
    {
        RememberBase(original);
        using StandardMaterial3D values = new()
        {
            Roughness = original.GetMeta(BaseRoughnessMeta).AsSingle(), MetallicSpecular = original.GetMeta(BaseSpecularMeta).AsSingle(),
            Metallic = original.GetMeta(BaseMetallicMeta).AsSingle(),
        };
        foreach (MaterialOverride entry in overrides ?? [])
            Override(values, new MaterialOverride { RoughnessFactor = entry.RoughnessFactor, SpecularFactor = entry.SpecularFactor });
        foreach ((StringName parameter, float value) in new[]
            { (RoughnessValue, values.Roughness), (SpecularValue, values.MetallicSpecular), (MetallicValue, values.Metallic) })
            if (shader.GetShaderParameter(parameter).VariantType != Variant.Type.Nil) shader.SetShaderParameter(parameter, value);
    }

    private static readonly StringName RoughnessValue = "roughness_value", SpecularValue = "specular_value", MetallicValue = "metallic_value";

    /// <summary>Lampes et ambiance des passages couverts, dans l'ordre de leur création (<see cref="WorldEnvironmentBuilder.AddUnderpasses"/>).</summary>
    private static void RelookLights(Node3D visual, StageSceneInfo loaded, StageSceneInfo after)
    {
        if (visual.GetNodeOrNull<Node3D>("Underpasses") is not { } group) return;
        OmniLight3D[] lamps = [.. group.GetChildren().OfType<OmniLight3D>()];
        MeshInstance3D[] fixtures = [.. group.GetChildren().OfType<MeshInstance3D>()];
        Dictionary<Color, StandardMaterial3D> bulbs = [];
        PunctualLight[] lights = [.. after.Look.Lights.Where(l => l.Kind == LightKind.Point)];
        for (int i = 0; i < Math.Min(lamps.Length, lights.Length); i++)
        {
            lamps[i].LightColor = new Color(lights[i].Color.X, lights[i].Color.Y, lights[i].Color.Z);
            lamps[i].LightEnergy = lights[i].Energy;
            lamps[i].OmniRange = lights[i].Range;
            // Luminaire visible : un matériau par couleur, copié de celui du chargement.
            if (i >= fixtures.Length || fixtures[i].Mesh?.SurfaceGetMaterial(0) is not StandardMaterial3D source) continue;
            if (source.AlbedoColor == lamps[i].LightColor) { fixtures[i].SetSurfaceOverrideMaterial(0, null); continue; }
            if (!bulbs.TryGetValue(lamps[i].LightColor, out StandardMaterial3D? bulb))
            {
                bulbs[lamps[i].LightColor] = bulb = (StandardMaterial3D)source.Duplicate();
                bulb.AlbedoColor = bulb.Emission = lamps[i].LightColor;
            }
            fixtures[i].SetSurfaceOverrideMaterial(0, bulb);
        }
        ReflectionProbe[] probes = [.. group.GetChildren().OfType<ReflectionProbe>()];
        // Une sonde par passage éclairé au chargement ; en éclairer un de plus demande un rechargement.
        int probe = 0;
        for (int i = 0; i < Math.Min(loaded.Underpasses.Count, WorldEnvironmentBuilder.MaxUnderpasses) && probe < probes.Length; i++)
            if (loaded.Underpasses[i].Ambient > 0f) probes[probe++].AmbientColorEnergy = i < after.Underpasses.Count ? after.Underpasses[i].Ambient : 0f;
    }
}
