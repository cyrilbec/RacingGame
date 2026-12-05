using System.Text.Json;
using System.Text.RegularExpressions;
using Godot;
using FileAccess = global::Godot.FileAccess;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Murs béton : clé facultative <c>walls</c> de <c>materials_look.json</c>
/// (<c>{"match":"expression","posters":"expression","albedoMax":0.48,"jointSpacing":3.0,"top":1.05,"wear":1.0}</c>).
/// <c>match</c> : matériaux de la famille béton qui reçoivent blocs, joints, éclats et traces (TrackSurface.gdshader) ;
/// <c>posters</c> : matériaux d'affiches, texture inchangée mais filtrée en anisotropie. Absente ou invalide : rien ne change.
/// </summary>
internal static partial class StageMaterials
{
    private const float WallGroundCellMeters = 2f;
    private const float WallGroundReachMeters = 24f;
    private const float WallGroundUnknown = -1000f;

    private sealed record WallLook(Regex Match, Regex? Posters, float AlbedoMax, float JointSpacing, float Top, float Wear,
        ImageTexture? Ground, Vector4 GroundRect);

    private static WallLook? ReadWalls(string packageDirectory)
    {
        string path = packageDirectory.PathJoin(SurfaceFamilies.FileName);
        if (!FileAccess.FileExists(path)) return null;
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        try
        {
            JsonElement root = JsonDocument.Parse(file.GetAsText()).RootElement;
            if (!root.TryGetProperty("walls", out JsonElement walls) || !walls.TryGetProperty("match", out JsonElement match)
                || match.GetString() is not { Length: > 0 } pattern) return null;
            float Read(string name, float fallback) => walls.TryGetProperty(name, out JsonElement v) ? v.GetSingle() : fallback;
            Regex? posters = walls.TryGetProperty("posters", out JsonElement p) && p.GetString() is { Length: > 0 } expression
                ? new Regex(expression, RegexOptions.CultureInvariant) : null;
            (ImageTexture? ground, Vector4 rect) = WallGround(packageDirectory);
            return new WallLook(new Regex(pattern, RegexOptions.CultureInvariant), posters,
                Read("albedoMax", 0f), Read("jointSpacing", 3f), Read("top", 1.05f), Read("wear", 1f), ground, rect);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException or FormatException)
        {
            GD.PushWarning($"{path}: walls is unreadable: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Altitude de la chaussée voisine, en grille de <see cref="WallGroundCellMeters"/> tirée de l'axe de <c>route.json</c>
    /// (repère physique : X monde = -y, Z monde = -x, altitude = z). Fichier absent ou illisible : pas de traces à hauteur de roue.
    /// </summary>
    private static (ImageTexture? Texture, Vector4 Rect) WallGround(string packageDirectory)
    {
        string path = packageDirectory.PathJoin("route.json");
        if (!FileAccess.FileExists(path)) return (null, Vector4.Zero);
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        List<Vector3> axis = [];
        try
        {
            foreach (JsonElement frame in JsonDocument.Parse(file.GetAsText()).RootElement.GetProperty("frames").EnumerateArray())
            {
                JsonElement c = frame.GetProperty("center");
                axis.Add(new Vector3(-c.GetProperty("y").GetSingle(), c.GetProperty("z").GetSingle(), -c.GetProperty("x").GetSingle()));
            }
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            GD.PushWarning($"{path} is unreadable: {ex.Message}");
            return (null, Vector4.Zero);
        }
        if (axis.Count == 0) return (null, Vector4.Zero);
        float minX = axis.Min(a => a.X) - WallGroundReachMeters, minZ = axis.Min(a => a.Z) - WallGroundReachMeters;
        int width = Mathf.CeilToInt((axis.Max(a => a.X) + WallGroundReachMeters - minX) / WallGroundCellMeters);
        int height = Mathf.CeilToInt((axis.Max(a => a.Z) + WallGroundReachMeters - minZ) / WallGroundCellMeters);
        float[] altitude = new float[width * height], nearest = new float[width * height];
        Array.Fill(altitude, WallGroundUnknown);
        Array.Fill(nearest, WallGroundReachMeters * WallGroundReachMeters);
        int reach = Mathf.CeilToInt(WallGroundReachMeters / WallGroundCellMeters);
        foreach (Vector3 point in axis)
        {
            int cx = (int)((point.X - minX) / WallGroundCellMeters), cz = (int)((point.Z - minZ) / WallGroundCellMeters);
            for (int z = Math.Max(cz - reach, 0); z <= Math.Min(cz + reach, height - 1); z++)
                for (int x = Math.Max(cx - reach, 0); x <= Math.Min(cx + reach, width - 1); x++)
                {
                    float dx = minX + (x + 0.5f) * WallGroundCellMeters - point.X, dz = minZ + (z + 0.5f) * WallGroundCellMeters - point.Z;
                    float distance = dx * dx + dz * dz;
                    if (distance >= nearest[z * width + x]) continue;
                    nearest[z * width + x] = distance;
                    altitude[z * width + x] = point.Y;
                }
        }
        byte[] data = new byte[altitude.Length * sizeof(float)];
        Buffer.BlockCopy(altitude, 0, data, 0, data.Length);
        ImageTexture texture = ImageTexture.CreateFromImage(Image.CreateFromData(width, height, false, Image.Format.Rf, data));
        return (texture, new Vector4(minX, minZ, 1f / (width * WallGroundCellMeters), 1f / (height * WallGroundCellMeters)));
    }

    private static void ApplyWallLook(ShaderMaterial material, WallLook walls)
    {
        material.SetShaderParameter("wall_albedo_max", walls.AlbedoMax);
        material.SetShaderParameter("wall_joint_spacing", walls.JointSpacing);
        material.SetShaderParameter("wall_top", walls.Top);
        material.SetShaderParameter("wall_wear", walls.Wear);
        if (walls.Ground is null) return;
        material.SetShaderParameter("wall_ground", walls.Ground);
        material.SetShaderParameter("wall_ground_rect", walls.GroundRect);
    }

    /// <summary>Affiches des murs : le matériau du GLB garde sa texture, filtrée en anisotropie (nette en vue rasante).</summary>
    private static void SharpenPosters(Node3D visual, WallLook walls)
    {
        if (walls.Posters is not { } match) return;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
                if ((instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface)) is BaseMaterial3D material
                    && match.IsMatch(material.ResourceName))
                    material.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
        }
    }
}
