using System.Text.Json;
using Godot;
using FileAccess = global::Godot.FileAccess;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Remplace, après le chargement du GLB d'un circuit, les matériaux listés dans <c>materials.json</c>
/// (écrit par tools/content/assetto_corsa/ac_visual.py) par les shaders Godot qui reproduisent ceux d'Assetto Corsa.
/// Sans fichier, ou pour un matériau inconnu, le matériau PBR du GLB reste en place.
/// </summary>
internal static partial class StageMaterials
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

    /// <summary>
    /// Passe en filtrage anisotrope les matériaux standard du décor filtrés avec mipmaps : l'import glTF n'en pose pas, si
    /// bien que le niveau du projet (rendering/textures/default_filters/anisotropic_filtering_level) ne s'y appliquait pas
    /// et que la route s'estompait en angle rasant. Les shaders du projet déclarent déjà leur filtre. Retourne le nombre de
    /// matériaux modifiés.
    /// </summary>
    internal static int ApplyAnisotropicFiltering(Node3D visual)
    {
        HashSet<BaseMaterial3D> seen = [];
        int changed = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
                changed += Anisotropic(instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface), seen);
            changed += Anisotropic(instance.MaterialOverride, seen);
        }
        return changed;
    }

    private static int Anisotropic(Material? material, HashSet<BaseMaterial3D> seen)
    {
        int changed = 0;
        for (; material is BaseMaterial3D standard && seen.Add(standard); material = standard.NextPass)
        {
            BaseMaterial3D.TextureFilterEnum filter = standard.TextureFilter switch
            {
                BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps => BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
                BaseMaterial3D.TextureFilterEnum.NearestWithMipmaps => BaseMaterial3D.TextureFilterEnum.NearestWithMipmapsAnisotropic,
                var unchanged => unchanged,
            };
            if (filter == standard.TextureFilter) continue;
            standard.TextureFilter = filter;
            changed++;
        }
        return changed;
    }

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

    private static ShaderMaterial Soil(Shader shader, BaseMaterial3D original, bool register = true)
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
        if (register && texture is not null && MeanColor(texture) is { } mean)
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
    // Panneaux posés dans l'herbe et nommés d'après elle : « grass_ad_boards » (Road Atlanta).
    private static readonly System.Text.RegularExpressions.Regex PanelName =
        new("board|banner|sponsor", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>
    /// Herbe des matériaux reconnus à leur nom ou à leur première couche (<see cref="IsGrass"/>) : les matériaux opaques passent à GrassGround.gdshader, ceux déjà remplacés
    /// par AcMultilayer.gdshader gardent leur shader ; tous reçoivent des brins (<see cref="GrassBlades"/>, ajouté à
    /// <paramref name="visual"/>). Enregistre la teinte moyenne de l'herbe dans <see cref="SoilPalette"/> : à appeler après
    /// <see cref="ApplySoil"/>, qui la vide. Les vibreurs de <c>road_materials.json</c> écartent les brins qu'ils recouvrent.
    /// Retourne le nombre de surfaces couvertes de brins.
    /// </summary>
    internal static int ApplyGrass(Node3D visual, string packageDirectory)
    {
        Shader groundShader = GD.Load<Shader>(GrassShaderPath), bladeShader = GD.Load<Shader>(GrassBlades.ShaderPath);
        int style = ReadGrassStyle(packageDirectory);
        ApplySoilLook(visual, packageDirectory);
        ApplyMatte(visual, packageDirectory);
        float maxLuma = ReadGrassValue(packageDirectory, "maxLuma"), backlight = ReadGrassValue(packageDirectory, "backlight");
        RenderingServer.GlobalShaderParameterSet("rg_ground_tint", ReadGrassTint(packageDirectory));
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
                if (source is null || !IsGrass(source)) continue;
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
                        ground.SetShaderParameter("max_luma", Math.Clamp(maxLuma, 0f, 2f));
                        ground.SetShaderParameter("backlight_specular", Math.Clamp(backlight, 0f, 1f));
                    }
                    else if (source is ShaderMaterial multilayer && multilayer.Shader?.ResourcePath == MultilayerShaderPath
                        && FirstLayer(multilayer) is { } layer)
                    {
                        texture = layer.Texture;
                        GrassLook(blade, texture, Vector2.One * layer.Tile, Vector2.Zero, tint);
                        if (style >= 2) multilayer.SetShaderParameter("grass_ground", true);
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
                surfaces.Add((mesh, surface, ToRoot(instance, visual), grass.Index));
            }
        }
        if (surfaces.Count == 0) return 0;
        GrassBlades field = new(blades, style);
        foreach ((Mesh mesh, int surface, Transform3D toRoot, int material) in surfaces) field.AddSurface(mesh, surface, toRoot, material);
        AddKerbCovers(field, visual, packageDirectory);
        visual.AddChild(field);
        return surfaces.Count;
    }

    private static void AddKerbCovers(GrassBlades field, Node3D visual, string packageDirectory)
    {
        Dictionary<string, bool> kinds = ReadRoadMaterials(packageDirectory);
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (!instance.Visible || instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                if (mesh.SurfaceGetMaterial(surface) is not { } source || !kinds.TryGetValue(source.ResourceName, out bool kerb)) continue;
                // Sol teinté ou herbe (classés route par la cuisson, matériau posé sur l'instance) : jamais du bitume.
                Material shown = instance.GetSurfaceOverrideMaterial(surface) ?? source;
                if (IsGrass(shown) || shown is ShaderMaterial { } soil && soil.Shader?.ResourcePath == MultilayerShaderPath
                    && soil.GetShaderParameter("replace_base").AsBool()) continue;
                if (!kerb) field.AddRoad(mesh, surface, ToRoot(instance, visual));
                else
                {
                    field.AddCover(mesh, surface, ToRoot(instance, visual));
                    field.AddRoad(mesh, surface, ToRoot(instance, visual));
                }
            }
        }
    }

    /// <summary>Valeur numérique d'une clé de l'objet <c>grass</c> de <c>materials_look.json</c> (<c>maxLuma</c>, <c>backlight</c>). Absente : 0 (rien ne change).</summary>
    private static float ReadGrassValue(string packageDirectory, string key) =>
        ReadLookObject(packageDirectory, "grass") is { } grass && grass.TryGetProperty(key, out JsonElement value)
            && value.ValueKind == JsonValueKind.Number ? value.GetSingle() : 0f;

    private static JsonElement? ReadLookObject(string packageDirectory, string name)
    {
        string path = packageDirectory.PathJoin(SurfaceFamilies.FileName);
        if (!FileAccess.FileExists(path)) return null;
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        try
        {
            JsonElement root = JsonDocument.Parse(file.GetAsText()).RootElement;
            return root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Object ? value.Clone() : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            GD.PushWarning($"{path}: {name} is unreadable: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Clé facultative <c>soil</c> de <c>materials_look.json</c>, après <see cref="ApplySoil"/> : <c>match</c> (regex) passe à SoilGround.gdshader des
    /// matériaux opaques que le nom n'a pas reconnus (terre <c>RATL_DIRT</c> de Road Atlanta, sans palette de projection) ;
    /// <c>overrides</c> règle par nom de matériau <c>tile</c> (répétitions/m), <c>relief</c>, <c>pebble</c> (m) et <c>tintScale</c>
    /// (multiplicateur de la teinte). Sans clé, rien ne change.
    /// </summary>
    private static void ApplySoilLook(Node3D visual, string packageDirectory)
    {
        if (ReadLookObject(packageDirectory, "soil") is not { } soil) return;
        System.Text.RegularExpressions.Regex? match = soil.TryGetProperty("match", out JsonElement m) && m.GetString() is { Length: > 0 } pattern
            ? new(pattern) : null;
        Shader shader = GD.Load<Shader>(SoilShaderPath);
        Dictionary<Material, ShaderMaterial> converted = [];
        HashSet<ShaderMaterial> tuned = [];
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? source = instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                ShaderMaterial? ground = source as ShaderMaterial;
                if (source is BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Disabled } original && match?.IsMatch(original.ResourceName) == true)
                {
                    if (!converted.TryGetValue(original, out ground)) converted[original] = ground = Soil(shader, original, register: false);
                    instance.SetSurfaceOverrideMaterial(surface, ground);
                }
                if (ground?.Shader?.ResourcePath != SoilShaderPath || !tuned.Add(ground)) continue;
                if (!soil.TryGetProperty("overrides", out JsonElement overrides) || !overrides.TryGetProperty(ground.ResourceName, out JsonElement values)) continue;
                if (values.TryGetProperty("tile", out JsonElement tile)) ground.SetShaderParameter("texture_tile", Math.Clamp(tile.GetSingle(), 0.05f, 8f));
                if (values.TryGetProperty("relief", out JsonElement relief)) ground.SetShaderParameter("relief", Math.Clamp(relief.GetSingle(), 0f, 0.15f));
                if (values.TryGetProperty("pebble", out JsonElement pebble)) ground.SetShaderParameter("pebble_amp", Math.Clamp(pebble.GetSingle(), 0f, 0.08f));
                if (values.TryGetProperty("tintScale", out JsonElement scale) && ground.GetShaderParameter("tint").AsVector3() is var tint)
                    ground.SetShaderParameter("tint", tint * Math.Clamp(scale.GetSingle(), 0.2f, 2f));
            }
        }
    }

    /// <summary>
    /// Clé facultative <c>grass.matte</c> (regex) : matériaux standard opaques ou mélangés (photo satellite lointaine, décalques d'herbe abîmée) sans
    /// reflet (rugosité 1, spéculaire 0), qui les délave à contre-jour. Sans clé, rien ne change.
    /// </summary>
    private static void ApplyMatte(Node3D visual, string packageDirectory)
    {
        if (ReadLookObject(packageDirectory, "grass") is not { } grass || !grass.TryGetProperty("matte", out JsonElement m)
            || m.GetString() is not { Length: > 0 } pattern) return;
        System.Text.RegularExpressions.Regex match = new(pattern);
        HashSet<BaseMaterial3D> seen = [];
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                if ((instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface)) is not BaseMaterial3D material
                    || !match.IsMatch(material.ResourceName) || !seen.Add(material)) continue;
                material.Roughness = 1f;
                material.MetallicSpecular = 0f;
                material.Metallic = 0f;
            }
        }
    }

    /// <summary>Clé <c>grass.tint</c> de <c>materials_look.json</c> : amplitude des plages de teinte du sol, 0 à 0,5. Absente : 0 (rien ne change).</summary>
    private static float ReadGrassTint(string packageDirectory)
    {
        string path = packageDirectory.PathJoin(SurfaceFamilies.FileName);
        if (!FileAccess.FileExists(path)) return 0f;
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        try
        {
            JsonElement root = JsonDocument.Parse(file.GetAsText()).RootElement;
            return root.TryGetProperty("grass", out JsonElement grass) && grass.TryGetProperty("tint", out JsonElement tint)
                ? Math.Clamp(tint.GetSingle(), 0f, 0.5f) : 0f;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            GD.PushWarning($"{path}: grass tint is unreadable: {ex.Message}");
            return 0f;
        }
    }

    /// <summary>Clé <c>grass.style</c> de <c>materials_look.json</c> : 2 = nouvelle herbe et bordure de terre. Absente : 0 (rien ne change).</summary>
    private static int ReadGrassStyle(string packageDirectory)
    {
        string path = packageDirectory.PathJoin(SurfaceFamilies.FileName);
        if (!FileAccess.FileExists(path)) return 0;
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        try
        {
            JsonElement root = JsonDocument.Parse(file.GetAsText()).RootElement;
            return root.TryGetProperty("grass", out JsonElement grass) && grass.TryGetProperty("style", out JsonElement style) ? style.GetInt32() : 0;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            GD.PushWarning($"{path}: grass is unreadable: {ex.Message}");
            return 0;
        }
    }

    private static Transform3D ToRoot(Node3D instance, Node3D root)
    {
        Transform3D toRoot = Transform3D.Identity;
        for (Node? node = instance; node is Node3D node3D && node3D != root; node = node.GetParent())
            toRoot = node3D.Transform * toRoot;
        return toRoot;
    }

    /// <summary>
    /// Herbe : nom du matériau, ou, pour un multicouche AC aux noms génériques (<c>ac_ml_8</c> à Sebring), nom du fichier
    /// de sa première couche active (<c>Grass_Bermuda.jpg</c>). Un nom de panneau (<c>PanelName</c>) n'est jamais de l'herbe.
    /// </summary>
    private static bool IsGrass(Material material) =>
        !PanelName.IsMatch(material.ResourceName)
        && (GrassName.IsMatch(material.ResourceName)
            || material is ShaderMaterial multilayer && multilayer.Shader?.ResourcePath == MultilayerShaderPath
                && FirstLayer(multilayer) is { } layer && GrassName.IsMatch(layer.Texture.ResourcePath.GetFile()));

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
        Dictionary<string, JsonElement> overrides = ReadMultilayerOverrides(packageDirectory);
        foreach (JsonProperty entry in entries.EnumerateObject())
        {
            if (entry.Value.TryGetProperty("shader", out JsonElement kind) && kind.GetString() == "multilayer"
                && Multilayer(shader, entry.Value, packageDirectory) is { } material)
            {
                material.ResourceName = entry.Name;
                if (overrides.TryGetValue(entry.Name, out JsonElement look)) Override(material, look);
                result[entry.Name] = material;
            }
        }
        return result;
    }

    /// <summary>Clé <c>multilayer</c> de <c>materials_look.json</c> : par nom de matériau, <c>replaceBase</c>, <c>layerTile</c>,
    /// <c>detailStrength</c> ou <c>roughness</c> qui priment sur <c>materials.json</c> (écrit par l'import). Absente : rien ne change.</summary>
    private static Dictionary<string, JsonElement> ReadMultilayerOverrides(string packageDirectory)
    {
        string path = packageDirectory.PathJoin(SurfaceFamilies.FileName);
        if (!FileAccess.FileExists(path)) return [];
        try
        {
            using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
            using JsonDocument document = JsonDocument.Parse(file.GetAsText());
            return document.RootElement.TryGetProperty("multilayer", out JsonElement entries)
                ? entries.EnumerateObject().ToDictionary(e => e.Name, e => e.Value.Clone()) : [];
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            GD.PushWarning($"{path}: multilayer is unreadable: {ex.Message}");
            return [];
        }
    }

    private static void Override(ShaderMaterial material, JsonElement look)
    {
        if (look.TryGetProperty("replaceBase", out _)) material.SetShaderParameter("replace_base", Bool(look, "replaceBase", true));
        if (look.TryGetProperty("layerTile", out _)) material.SetShaderParameter("layer_tile", Vector4Of(look, "layerTile", Vector4.One));
        if (look.TryGetProperty("detailStrength", out _)) material.SetShaderParameter("detail_strength", Number(look, "detailStrength", .8f));
        if (look.TryGetProperty("roughness", out _)) material.SetShaderParameter("roughness_base", Number(look, "roughness", .9f));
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
