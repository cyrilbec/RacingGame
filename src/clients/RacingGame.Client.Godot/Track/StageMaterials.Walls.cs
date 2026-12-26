using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Murs béton : calques <c>WallBlocks</c> de la description. Leurs matériaux de la famille béton reçoivent blocs, joints, éclats et
/// traces (TrackSurface.gdshader). Aucun calque : rien ne change.
/// </summary>
internal static partial class StageMaterials
{
    private sealed record WallLook(IReadOnlyDictionary<string, SurfaceLayer> Match, ImageTexture? Ground, Vector4 GroundRect);

    /// <summary>Murs de la description (calque par nom de matériau) ; sans calque, null.</summary>
    private static WallLook? ReadWalls(WallGroundInfo? grid, IReadOnlyDictionary<string, SurfaceLayer> walls)
    {
        if (walls.Count == 0) return null;
        (ImageTexture? ground, Vector4 rect) = WallGround(grid);
        return new WallLook(walls, ground, rect);
    }

    /// <summary>
    /// Altitude de la chaussée voisine : grille publiée par l'hôte (<see cref="WallGroundInfo"/>, calculée une fois par le cœur).
    /// Sans grille : pas de traces à hauteur de roue.
    /// </summary>
    private static (ImageTexture? Texture, Vector4 Rect) WallGround(WallGroundInfo? grid)
    {
        if (grid is null) return (null, Vector4.Zero);
        byte[] data = new byte[grid.AltitudesMeters.Length * sizeof(float)];
        Buffer.BlockCopy(grid.AltitudesMeters, 0, data, 0, data.Length);
        ImageTexture texture = ImageTexture.CreateFromImage(Image.CreateFromData(grid.Width, grid.Height, false, Image.Format.Rf, data));
        return (texture, new Vector4(grid.OriginX, grid.OriginZ, 1f / (grid.Width * grid.CellMeters), 1f / (grid.Height * grid.CellMeters)));
    }

    private static void ApplyWallLook(ShaderMaterial material, WallLook walls, SurfaceLayer layer)
    {
        ApplyWallValues(material, layer);
        if (walls.Ground is null) return;
        material.SetShaderParameter("wall_ground", walls.Ground);
        material.SetShaderParameter("wall_ground_rect", walls.GroundRect);
    }

    private static void ApplyWallValues(ShaderMaterial material, SurfaceLayer layer)
    {
        material.SetShaderParameter("wall_albedo_max", layer.AlbedoMax!.Value);
        material.SetShaderParameter("wall_joint_spacing", layer.JointSpacing!.Value);
        material.SetShaderParameter("wall_top", layer.Top!.Value);
        material.SetShaderParameter("wall_wear", layer.Wear!.Value);
    }
}
