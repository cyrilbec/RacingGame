using System.Text.Json;
using Godot;
using RacingGame.Host;
using FileAccess = global::Godot.FileAccess;

namespace RacingGame.Client.Godot.Track;

/// <summary>Herbe, sol et clés de <c>materials_look.json</c> associées de <see cref="StageMaterials"/>.</summary>
internal static partial class StageMaterials
{
    private const string GrassShaderPath = "res://Track/GrassGround.gdshader";
    // « erba » seulement en début de mot : « TRUCK_TRAILERBACK » (Sebring) n'est pas de l'herbe.
    private static readonly System.Text.RegularExpressions.Regex GrassName =
        new("grass|(?<![a-z])erba", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    // Clé facultative `grass.names` (regex de noms de matériaux d'herbe sans « grass » dans leur nom) : relue à chaque ApplyGrass, absente = null.
    private static System.Text.RegularExpressions.Regex? GrassNames;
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
    internal static int ApplyGrass(Node3D visual, string packageDirectory, GrassInfo grassInfo)
    {
        Shader groundShader = GD.Load<Shader>(GrassShaderPath), bladeShader = GD.Load<Shader>(GrassBlades.ShaderPath);
        GrassNames = ReadGrassNames(packageDirectory);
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
        GrassBlades field = new(blades, grassInfo, style);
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

    /// <summary>Clé <c>grass.names</c> (regex) de <c>materials_look.json</c> : matériaux d'herbe dont le nom ne contient pas « grass ». Absente ou invalide : null.</summary>
    private static System.Text.RegularExpressions.Regex? ReadGrassNames(string packageDirectory)
    {
        if (ReadLookObject(packageDirectory, "grass") is not { } grass || !grass.TryGetProperty("names", out JsonElement n)
            || n.ValueKind != JsonValueKind.String || n.GetString() is not { Length: > 0 } pattern) return null;
        try { return new System.Text.RegularExpressions.Regex(pattern); }
        catch (ArgumentException) { GD.PushWarning($"grass.names invalide : {pattern}"); return null; }
    }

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
        && (GrassName.IsMatch(material.ResourceName) || GrassNames?.IsMatch(material.ResourceName) == true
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
}
