using System.Text.Json;
using Godot;
using FileAccess = Godot.FileAccess;

namespace RacingGame.Client.Track;

/// <summary>
/// Remplace, après le chargement du GLB d'un circuit, les matériaux listés dans <c>materials.json</c>
/// (écrit par tools/assetto_corsa/ac_visual.py) par les shaders Godot qui reproduisent ceux d'Assetto Corsa.
/// Sans fichier, ou pour un matériau inconnu, le matériau PBR du GLB reste en place.
/// </summary>
internal static class StageMaterials
{
    public const string FileName = "materials.json";
    private const string MultilayerShaderPath = "res://Track/AcMultilayer.gdshader";

    /// <summary>Hauteur (m) dont la couche de traces de pneus d'Imola flotte au-dessus de l'asphalte (mesurée : 0,40 à 0,51 m, médiane 0,45).</summary>
    internal const float TyreMarkLayerLowerMeters = 0.43f;

    private const string TyreMarkMaterialPrefix = "tyres_add2";

    /// <summary>
    /// Le GLB d'Imola contient une couche transparente de traces de pneus (matériau <c>tyres_add2</c>) posée environ 45 cm
    /// au-dessus de la route : les traces flottent, et projettent leurs ombres sur la voiture. On abaisse cette couche
    /// de <see cref="TyreMarkLayerLowerMeters"/> (verticale du circuit) et on l'exclut des ombres. Sans effet sur un
    /// circuit sans ce matériau.
    /// </summary>
    internal static int LowerTyreMarkLayer(Node3D visual)
    {
        int lowered = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            bool tyreMarks = false;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
                tyreMarks |= mesh.SurfaceGetMaterial(surface)?.ResourceName.StartsWith(TyreMarkMaterialPrefix, StringComparison.OrdinalIgnoreCase) == true;
            if (!tyreMarks) continue;
            Transform3D toRoot = Transform3D.Identity;
            for (Node? parent = instance.GetParent(); parent is Node3D parent3D && parent3D != visual; parent = parent.GetParent())
                toRoot = parent3D.Transform * toRoot;
            instance.Position += toRoot.Basis.Inverse() * new Vector3(0f, -TyreMarkLayerLowerMeters, 0f);
            instance.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            lowered++;
        }
        return lowered;
    }

    public static int Apply(Node3D visual, string packageDirectory)
    {
        string path = packageDirectory.PathJoin(FileName);
        if (!FileAccess.FileExists(path)) return 0;
        Dictionary<string, ShaderMaterial> materials = Read(path, packageDirectory);
        if (materials.Count == 0) return 0;
        int replaced = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                if (mesh.SurfaceGetMaterial(surface) is not { ResourceName: { Length: > 0 } name }
                    || !materials.TryGetValue(name, out ShaderMaterial? shader)) continue;
                instance.SetSurfaceOverrideMaterial(surface, shader);
                replaced++;
            }
        }
        return replaced;
    }

    /// <summary>Calque de rendu de la piste : seul calque lu par le champ de hauteur où retombent les projections (pas la voiture).</summary>
    internal const uint GroundLayer = 1u << 10;

    private const string SoilShaderPath = "res://Track/SoilGround.gdshader";
    private static readonly System.Text.RegularExpressions.Regex SoilName =
        new("sand|sabbia|gravel|ghiaia|kies", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>Ajoute le calque <see cref="GroundLayer"/> à tous les maillages de la piste.</summary>
    internal static void MarkGround(Node3D visual)
    {
        foreach (VisualInstance3D instance in Descendants(visual).OfType<VisualInstance3D>()) instance.Layers |= GroundLayer;
    }

    /// <summary>
    /// Remplace les matériaux opaques de sable et de gravier (reconnus à leur nom) par SoilGround.gdshader : relief,
    /// grains et ornières, la texture d'origine gardant la teinte du circuit. Enregistre la teinte moyenne de chaque sol
    /// dans <see cref="SoilPalette"/> pour la couleur des projections. Retourne le nombre de surfaces remplacées.
    /// </summary>
    internal static int ApplySoil(Node3D visual)
    {
        SoilPalette.Clear();
        Shader shader = GD.Load<Shader>(SoilShaderPath);
        Dictionary<Material, ShaderMaterial> converted = [];
        int replaced = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? source = instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                if (source is not BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Disabled } original
                    || !SoilName.IsMatch(original.ResourceName)) continue;
                if (!converted.TryGetValue(original, out ShaderMaterial? soil))
                    converted[original] = soil = Soil(shader, original);
                instance.SetSurfaceOverrideMaterial(surface, soil);
                replaced++;
            }
        }
        return replaced;
    }

    private static ShaderMaterial Soil(Shader shader, BaseMaterial3D original)
    {
        bool sand = original.ResourceName.Contains("sand", StringComparison.OrdinalIgnoreCase)
            || original.ResourceName.Contains("sabbia", StringComparison.OrdinalIgnoreCase);
        ShaderMaterial soil = new() { Shader = shader, ResourceName = original.ResourceName };
        Texture2D? texture = original.AlbedoTexture;
        soil.SetShaderParameter("use_texture", texture is not null);
        if (texture is not null) soil.SetShaderParameter("albedo_tex", texture);
        Color tint = original.AlbedoColor;
        soil.SetShaderParameter("tint", new Vector3(tint.R, tint.G, tint.B));
        // Texture d'origine : grain de gravier (cailloux) ; sans texture : sable procédural (ondulations).
        soil.SetShaderParameter("ripple_amp", texture is null ? 0.005f : 0f);
        soil.SetShaderParameter("pebble_amp", texture is null ? 0f : 0.012f);
        if (texture is not null && MeanColor(texture) is { } mean)
            SoilPalette.Register(sand ? Host.HostSurfaceKind.Sand : Host.HostSurfaceKind.Gravel, mean * tint);
        return soil;
    }

    /// <summary>
    /// Grillages et feuillages (matériaux <c>AlphaScissor</c>) passent en <c>AlphaHash</c> : bords lissés par le
    /// TAA/FSR au lieu du crénelage du seuil. Sans effet si <see cref="RenderFeature.AlphaHash"/> est désactivé.
    /// À appeler après <see cref="ApplyGrass"/>. Retourne le nombre de matériaux convertis.
    /// </summary>
    internal static int ApplyAlphaHash(Node3D visual)
    {
        if (!RenderQualitySettings.Has(RenderFeature.AlphaHash)) return 0;
        HashSet<BaseMaterial3D> converted = [];
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? source = instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                if (source is not BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.AlphaScissor } material) continue;
                if (converted.Add(material))
                {
                    material.Transparency = BaseMaterial3D.TransparencyEnum.AlphaHash;
                    material.AlphaHashScale = 1f;
                }
            }
        }
        return converted.Count;
    }

    private const string GrassShaderPath = "res://Track/GrassGround.gdshader";
    // « erba » seulement en début de mot : « TRUCK_TRAILERBACK » (Sebring) n'est pas de l'herbe.
    private static readonly System.Text.RegularExpressions.Regex GrassName =
        new("grass|(?<![a-z])erba", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>
    /// Herbe des matériaux reconnus à leur nom : les matériaux opaques passent à GrassGround.gdshader, ceux déjà remplacés
    /// par AcMultilayer.gdshader gardent leur shader ; tous reçoivent des brins (<see cref="GrassBlades"/>, ajouté à
    /// <paramref name="visual"/>). Enregistre la teinte moyenne de l'herbe dans <see cref="SoilPalette"/> : à appeler après
    /// <see cref="ApplySoil"/>, qui la vide. Retourne le nombre de surfaces couvertes de brins.
    /// </summary>
    internal static int ApplyGrass(Node3D visual)
    {
        Shader groundShader = GD.Load<Shader>(GrassShaderPath), bladeShader = GD.Load<Shader>(GrassBlades.ShaderPath);
        Dictionary<Material, (int Index, ShaderMaterial? Ground)> converted = [];
        List<ShaderMaterial> blades = [];
        List<(Mesh Mesh, int Surface, Transform3D ToRoot, int Material)> surfaces = [];
        bool measured = false;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? source = instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                if (source is null || !GrassName.IsMatch(source.ResourceName)) continue;
                if (!converted.TryGetValue(source, out (int Index, ShaderMaterial? Ground) grass))
                {
                    ShaderMaterial blade = new() { Shader = bladeShader, ResourceName = source.ResourceName };
                    ShaderMaterial? ground = null;
                    Texture2D? texture;
                    Color tint = Colors.White;
                    if (source is BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Disabled } original)
                    {
                        ground = new ShaderMaterial { Shader = groundShader, ResourceName = original.ResourceName };
                        texture = original.AlbedoTexture;
                        tint = original.AlbedoColor;
                        Vector2 scale = new(original.Uv1Scale.X, original.Uv1Scale.Y), offset = new(original.Uv1Offset.X, original.Uv1Offset.Y);
                        GrassLook(ground, texture, scale, offset, tint);
                        GrassLook(blade, texture, scale, offset, tint);
                    }
                    else if (source is ShaderMaterial multilayer && multilayer.Shader?.ResourcePath == MultilayerShaderPath
                        && FirstLayer(multilayer) is { } layer)
                    {
                        texture = layer.Texture;
                        GrassLook(blade, texture, Vector2.One * layer.Tile, Vector2.Zero, tint);
                    }
                    else continue;
                    // La mesure d'un matériau opaque prime sur celle d'une couche de détail.
                    if (texture is not null && (ground is not null || !measured) && MeanColor(texture) is { } mean)
                    {
                        SoilPalette.Register(Host.HostSurfaceKind.Grass, mean * tint);
                        measured = true;
                    }
                    converted[source] = grass = (blades.Count, ground);
                    blades.Add(blade);
                }
                if (grass.Ground is not null) instance.SetSurfaceOverrideMaterial(surface, grass.Ground);
                Transform3D toRoot = Transform3D.Identity;
                for (Node? node = instance; node is Node3D node3D && node3D != visual; node = node.GetParent())
                    toRoot = node3D.Transform * toRoot;
                surfaces.Add((mesh, surface, toRoot, grass.Index));
            }
        }
        if (surfaces.Count == 0) return 0;
        GrassBlades field = new(blades);
        foreach ((Mesh mesh, int surface, Transform3D toRoot, int material) in surfaces) field.AddSurface(mesh, surface, toRoot, material);
        visual.AddChild(field);
        return surfaces.Count;
    }

    public const string RoadMaterialsFileName = "road_materials.json";
    /// <summary>Métadonnée posée sur le décor quand <see cref="ApplyRoad"/> a reconnu des matériaux : la surcouche de repli devient inutile.</summary>
    public const string RoadStateMeta = "road_state_applied";
    private const string RoadSurfaceShaderPath = "res://Track/RoadSurface.gdshader";
    private const string AsphaltDirectory = "res://assets/textures/asphalt/";
    private static Texture2D? asphaltDiffuse, asphaltNormal, asphaltRoughness;

    /// <summary>Textures du détail d'asphalte (Poly Haven asphalt_02, CC0), chargées une seule fois et posées en uniformes de matériau.</summary>
    private static void SetAsphaltTextures(ShaderMaterial material)
    {
        asphaltDiffuse ??= GD.Load<Texture2D>(AsphaltDirectory + "asphalt_02_diff_2k.jpg");
        asphaltNormal ??= GD.Load<Texture2D>(AsphaltDirectory + "asphalt_02_nor_gl_2k.jpg");
        asphaltRoughness ??= GD.Load<Texture2D>(AsphaltDirectory + "asphalt_02_rough_2k.jpg");
        material.SetShaderParameter("asphalt_diff", asphaltDiffuse);
        material.SetShaderParameter("asphalt_nor", asphaltNormal);
        material.SetShaderParameter("asphalt_rough", asphaltRoughness);
    }

    /// <summary>Noms des matériaux de route et de vibreur lus dans road_materials.json (cuisson UV2 du prompt 05) et leur espèce.</summary>
    internal static Dictionary<string, bool> ReadRoadMaterials(string packageDirectory)
    {
        Dictionary<string, bool> kinds = [];
        string path = packageDirectory.PathJoin(RoadMaterialsFileName);
        if (!FileAccess.FileExists(path)) return kinds;
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        try
        {
            JsonElement root = JsonDocument.Parse(file.GetAsText()).RootElement;
            if (!root.TryGetProperty("materials", out JsonElement entries)) return kinds;
            foreach (JsonElement entry in entries.EnumerateArray())
            {
                string? name = entry.TryGetProperty("name", out JsonElement n) ? n.GetString() : null;
                string? kind = entry.TryGetProperty("kind", out JsonElement k) ? k.GetString() : null;
                if (name is not null && kind is "road" or "kerb") kinds[name] = kind == "kerb";
            }
        }
        catch (JsonException ex) { GD.PushWarning($"{path} is unreadable: {ex.Message}"); }
        return kinds;
    }

    /// <summary>
    /// Route et vibreurs cuits (<c>road_materials.json</c>) : les matériaux AcMultilayer reçoivent <c>road_state</c>, les matériaux opaques du GLB
    /// passent à RoadSurface.gdshader ; tous appliquent alors l'état de route (gomme, eau). À appeler après <see cref="ApplyGrass"/>.
    /// Retourne le nombre de surfaces reconnues ; 0 (fichier absent, aucun matériau reconnu) laisse la surcouche <see cref="RubberOverlay"/>.
    /// </summary>
    internal static int ApplyRoad(Node3D visual, string packageDirectory)
    {
        Dictionary<string, bool> kinds = ReadRoadMaterials(packageDirectory);
        if (kinds.Count == 0) return 0;
        Shader shader = GD.Load<Shader>(RoadSurfaceShaderPath);
        Dictionary<Material, ShaderMaterial> converted = [];
        int recognised = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? source = instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                if (source is null || !kinds.TryGetValue(source.ResourceName, out bool kerb)) continue;
                if (source is ShaderMaterial multilayer && multilayer.Shader?.ResourcePath == MultilayerShaderPath)
                {
                    multilayer.SetShaderParameter("road_state", true);
                    multilayer.SetShaderParameter("road_kind", kerb ? 1f : 0f);
                    SetAsphaltTextures(multilayer);
                    recognised++;
                }
                else if (source is BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Disabled } original)
                {
                    if (!converted.TryGetValue(original, out ShaderMaterial? road))
                        converted[original] = road = RoadSurface(shader, original, kerb);
                    instance.SetSurfaceOverrideMaterial(surface, road);
                    recognised++;
                }
            }
        }
        return recognised;
    }

    private static ShaderMaterial RoadSurface(Shader shader, BaseMaterial3D original, bool kerb)
    {
        ShaderMaterial road = new() { Shader = shader, ResourceName = original.ResourceName };
        if (original.AlbedoTexture is { } albedo) road.SetShaderParameter("albedo_tex", albedo);
        road.SetShaderParameter("albedo_color", original.AlbedoColor);
        road.SetShaderParameter("uv1_scale", original.Uv1Scale);
        road.SetShaderParameter("uv1_offset", original.Uv1Offset);
        bool normal = original.NormalEnabled && original.NormalTexture is not null;
        road.SetShaderParameter("use_normal", normal);
        if (normal)
        {
            road.SetShaderParameter("normal_tex", original.NormalTexture);
            road.SetShaderParameter("normal_scale", original.NormalScale);
        }
        bool roughnessTexture = original.RoughnessTexture is not null;
        road.SetShaderParameter("use_roughness_tex", roughnessTexture);
        if (roughnessTexture) road.SetShaderParameter("roughness_tex", original.RoughnessTexture);
        road.SetShaderParameter("roughness_value", original.Roughness);
        road.SetShaderParameter("metallic_value", original.Metallic);
        road.SetShaderParameter("road_kind", kerb ? 1f : 0f);
        SetAsphaltTextures(road);
        return road;
    }

    private const string TrackSurfaceShaderPath = "res://Track/TrackSurface.gdshader";
    private const string TrackSurfaceTwoSidedShaderPath = "res://Track/TrackSurfaceTwoSided.gdshader";
    private static readonly Dictionary<SurfaceFamily, (Texture2D? Diffuse, Texture2D? Normal, Texture2D? Roughness)> familyTextures = [];

    private static (Texture2D? Diffuse, Texture2D? Normal, Texture2D? Roughness) FamilyTextures(SurfaceFamilies.Definition family)
    {
        if (familyTextures.TryGetValue(family.Family, out var loaded)) return loaded;
        (Texture2D?, Texture2D?, Texture2D?) textures = family.TextureDirectory is null ? (null, null, null) :
        (
            GD.Load<Texture2D>($"{family.TextureDirectory}{family.TextureId}_diff_2k.jpg"),
            GD.Load<Texture2D>($"{family.TextureDirectory}{family.TextureId}_nor_gl_2k.jpg"),
            GD.Load<Texture2D>($"{family.TextureDirectory}{family.TextureId}_rough_2k.jpg")
        );
        return familyTextures[family.Family] = textures;
    }

    /// <summary>
    /// Familles hors route (<c>materials_look.json</c> du circuit) : les matériaux opaques du GLB reconnus à leur nom (béton, métal,
    /// pneus) passent à TrackSurface.gdshader (détail biplanaire, pluie). Sans <see cref="RenderFeature.SurfaceFamilies"/> ou
    /// sans fichier, rien ne change. À appeler après <see cref="ApplyRoad"/>. Journal : <c>FAMILLES id beton=n metal=n pneus=n</c>.
    /// </summary>
    internal static int ApplyFamilies(Node3D visual, string packageDirectory)
    {
        if (!RenderQualitySettings.Has(RenderFeature.SurfaceFamilies)) return 0;
        List<(SurfaceFamily Family, System.Text.RegularExpressions.Regex Match)> rules = SurfaceFamilies.Read(packageDirectory);
        if (rules.Count == 0) return 0;
        Shader oneSided = GD.Load<Shader>(TrackSurfaceShaderPath), twoSided = GD.Load<Shader>(TrackSurfaceTwoSidedShaderPath);
        Dictionary<(Material, SurfaceFamily), ShaderMaterial> converted = [];
        int[] counts = new int[SurfaceFamilies.All.Length];
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? source = instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                if (source is not BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Disabled } original
                    || SurfaceFamilies.Classify(rules, original.ResourceName) is not { } family) continue;
                if (!converted.TryGetValue((original, family), out ShaderMaterial? replacement))
                    converted[(original, family)] = replacement = FamilySurface(
                        original.CullMode == BaseMaterial3D.CullModeEnum.Disabled ? twoSided : oneSided, original, SurfaceFamilies.Of(family));
                instance.SetSurfaceOverrideMaterial(surface, replacement);
                counts[(int)family]++;
            }
        }
        string stage = packageDirectory.TrimEnd('/').GetFile();
        GD.Print($"FAMILLES {stage} beton={counts[(int)SurfaceFamily.Beton]} metal={counts[(int)SurfaceFamily.Metal]} pneus={counts[(int)SurfaceFamily.Pneus]}");
        return counts.Sum();
    }

    private static ShaderMaterial FamilySurface(Shader shader, BaseMaterial3D original, SurfaceFamilies.Definition family)
    {
        ShaderMaterial material = new() { Shader = shader, ResourceName = original.ResourceName };
        if (original.AlbedoTexture is { } albedo) material.SetShaderParameter("albedo_tex", albedo);
        material.SetShaderParameter("albedo_color", original.AlbedoColor);
        material.SetShaderParameter("uv1_scale", original.Uv1Scale);
        material.SetShaderParameter("uv1_offset", original.Uv1Offset);
        bool normal = original.NormalEnabled && original.NormalTexture is not null;
        material.SetShaderParameter("use_normal", normal);
        if (normal)
        {
            material.SetShaderParameter("normal_tex", original.NormalTexture);
            material.SetShaderParameter("normal_scale", original.NormalScale);
        }
        material.SetShaderParameter("metallic_value", original.Metallic);
        material.SetShaderParameter("specular_value", original.MetallicSpecular);
        material.SetShaderParameter("family", (int)family.Family);
        material.SetShaderParameter("family_tile", family.TileMeters);
        material.SetShaderParameter("family_strength", family.Strength);
        material.SetShaderParameter("family_porosity", family.Porosity);
        material.SetShaderParameter("family_rough_curve", family.RoughnessCurve);
        (Texture2D? diffuse, Texture2D? normalMap, Texture2D? roughness) = FamilyTextures(family);
        if (diffuse is not null) material.SetShaderParameter("family_diff", diffuse);
        if (normalMap is not null) material.SetShaderParameter("family_nor", normalMap);
        if (roughness is not null) material.SetShaderParameter("family_rough", roughness);
        return material;
    }

    private static void GrassLook(ShaderMaterial material, Texture2D? texture, Vector2 scale, Vector2 offset, Color tint)
    {
        material.SetShaderParameter("use_texture", texture is not null);
        if (texture is not null) material.SetShaderParameter("albedo_tex", texture);
        material.SetShaderParameter("uv_scale", scale);
        material.SetShaderParameter("uv_offset", offset);
        material.SetShaderParameter("tint", tint);
    }

    /// <summary>Première couche active d'un matériau multicouche et sa répétition par UV : la teinte des brins.</summary>
    private static (Texture2D Texture, float Tile)? FirstLayer(ShaderMaterial material)
    {
        Vector4 enabled = material.GetShaderParameter("layer_enabled").AsVector4();
        Vector4 tile = material.GetShaderParameter("layer_tile").AsVector4();
        string[] layers = ["layer_r", "layer_g", "layer_b", "layer_a"];
        for (int i = 0; i < 4; i++)
        {
            float on = i switch { 0 => enabled.X, 1 => enabled.Y, 2 => enabled.Z, _ => enabled.W };
            if (on > 0.5f && material.GetShaderParameter(layers[i]).As<Texture2D>() is { } texture)
                return (texture, i switch { 0 => tile.X, 1 => tile.Y, 2 => tile.Z, _ => tile.W });
        }
        return null;
    }

    private static Color? MeanColor(Texture2D texture)
    {
        if (texture.GetImage() is not { } image || image.IsEmpty()) return null;
        if (image.IsCompressed() && image.Decompress() != Error.Ok) return null;
        image.ClearMipmaps();
        image.Resize(8, 8, Image.Interpolation.Bilinear);
        float r = 0f, g = 0f, b = 0f;
        for (int y = 0; y < 8; y++)
        for (int x = 0; x < 8; x++)
        {
            Color c = image.GetPixel(x, y);
            r += c.R; g += c.G; b += c.B;
        }
        return new Color(r / 64f, g / 64f, b / 64f);
    }

    internal static Dictionary<string, ShaderMaterial> Read(string path, string packageDirectory)
    {
        Dictionary<string, ShaderMaterial> result = [];
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        JsonElement root;
        try { root = JsonDocument.Parse(file.GetAsText()).RootElement; }
        catch (JsonException ex)
        {
            GD.PushWarning($"{path} is unreadable: {ex.Message}");
            return result;
        }
        if (!root.TryGetProperty("materials", out JsonElement entries)) return result;
        Shader shader = GD.Load<Shader>(MultilayerShaderPath);
        foreach (JsonProperty entry in entries.EnumerateObject())
        {
            if (entry.Value.TryGetProperty("shader", out JsonElement kind) && kind.GetString() == "multilayer"
                && Multilayer(shader, entry.Value, packageDirectory) is { } material)
            {
                material.ResourceName = entry.Name;
                result[entry.Name] = material;
            }
        }
        return result;
    }

    private static ShaderMaterial? Multilayer(Shader shader, JsonElement entry, string packageDirectory)
    {
        ShaderMaterial material = new() { Shader = shader };
        if (!SetTexture(material, "mask_tex", entry, "mask", packageDirectory)) return null;
        string[] layers = ["layer_r", "layer_g", "layer_b", "layer_a"];
        if (!entry.TryGetProperty("layers", out JsonElement files) || files.GetArrayLength() != 4) return null;
        for (int i = 0; i < 4; i++)
        {
            string? file = files[i].GetString();
            if (file is null || GD.Load<Texture2D>(packageDirectory.PathJoin(file)) is not { } texture) return null;
            material.SetShaderParameter(layers[i], texture);
        }
        material.SetShaderParameter("layer_enabled", Vector4Of(entry, "layerEnabled", Vector4.One));
        material.SetShaderParameter("layer_tile", Vector4Of(entry, "layerTile", Vector4.One));
        bool hasBase = SetTexture(material, "base_tex", entry, "base", packageDirectory);
        material.SetShaderParameter("use_base", hasBase);
        material.SetShaderParameter("replace_base", !hasBase || Bool(entry, "replaceBase", true));
        material.SetShaderParameter("use_normal", SetTexture(material, "detail_normal", entry, "normal", packageDirectory));
        material.SetShaderParameter("detail_mean", Number(entry, "detailMean", .5f));
        material.SetShaderParameter("detail_strength", Number(entry, "detailStrength", .8f));
        material.SetShaderParameter("roughness_base", Number(entry, "roughness", .9f));
        material.SetShaderParameter("fresnel_c", Number(entry, "fresnelC", 0f));
        material.SetShaderParameter("fresnel_exp", Number(entry, "fresnelExp", 6f));
        return material;
    }

    private static bool SetTexture(ShaderMaterial material, string parameter, JsonElement entry, string key, string directory)
    {
        if (!entry.TryGetProperty(key, out JsonElement value) || value.ValueKind != JsonValueKind.String) return false;
        if (GD.Load<Texture2D>(directory.PathJoin(value.GetString()!)) is not { } texture) return false;
        material.SetShaderParameter(parameter, texture);
        return true;
    }

    private static float Number(JsonElement entry, string key, float fallback) =>
        entry.TryGetProperty(key, out JsonElement value) && value.TryGetSingle(out float number) ? number : fallback;

    private static bool Bool(JsonElement entry, string key, bool fallback) =>
        entry.TryGetProperty(key, out JsonElement value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean() : fallback;

    private static Vector4 Vector4Of(JsonElement entry, string key, Vector4 fallback) =>
        entry.TryGetProperty(key, out JsonElement value) && value.GetArrayLength() == 4
            ? new Vector4(value[0].GetSingle(), value[1].GetSingle(), value[2].GetSingle(), value[3].GetSingle())
            : fallback;

    private static IEnumerable<Node> Descendants(Node root)
    {
        foreach (Node child in root.GetChildren())
        {
            yield return child;
            foreach (Node nested in Descendants(child)) yield return nested;
        }
    }
}
