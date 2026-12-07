using System.Text.Json;
using Godot;
using RacingGame.Host;
using FileAccess = global::Godot.FileAccess;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Murs béton : calques <c>WallBlocks</c> de la description. Leurs matériaux de la famille béton reçoivent blocs, joints, éclats et
/// traces (TrackSurface.gdshader). Aucun calque : rien ne change.
/// </summary>
internal static partial class StageMaterials
{
    private const float WallGroundCellMeters = 2f;
    private const float WallGroundReachMeters = 24f;
    private const float WallGroundUnknown = -1000f;

    private sealed record WallLook(IReadOnlyDictionary<string, SurfaceLayer> Match, ImageTexture? Ground, Vector4 GroundRect);

    /// <summary>Murs de la description (calque par nom de matériau) ; sans calque, null.</summary>
    private static WallLook? ReadWalls(string packageDirectory, IReadOnlyDictionary<string, SurfaceLayer> walls)
    {
        if (walls.Count == 0) return null;
        (ImageTexture? ground, Vector4 rect) = WallGround(packageDirectory);
        return new WallLook(walls, ground, rect);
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

    private static void ApplyWallLook(ShaderMaterial material, WallLook walls, SurfaceLayer layer)
    {
        material.SetShaderParameter("wall_albedo_max", layer.AlbedoMax!.Value);
        material.SetShaderParameter("wall_joint_spacing", layer.JointSpacing!.Value);
        material.SetShaderParameter("wall_top", layer.Top!.Value);
        material.SetShaderParameter("wall_wear", layer.Wear!.Value);
        if (walls.Ground is null) return;
        material.SetShaderParameter("wall_ground", walls.Ground);
        material.SetShaderParameter("wall_ground_rect", walls.GroundRect);
    }
}
