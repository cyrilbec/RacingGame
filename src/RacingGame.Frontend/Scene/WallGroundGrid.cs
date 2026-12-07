using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>
/// Altitude de la chaussée voisine, en grille de <see cref="CellMeters"/> tirée de l'axe de la route (<c>route.json</c>), pour les traces
/// à hauteur de roue des murs (contrat-grille-murs.md, plan 83). Plan du sol des tampons (X = -y, Z = -x), rangée selon Z : <c>index = z * Width + x</c>.
/// </summary>
public sealed class WallGroundGrid
{
    public const float CellMeters = 2f, ReachMeters = 24f, UnknownMeters = -1000f;

    public required float OriginX { get; init; }
    public required float OriginZ { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required float[] AltitudesMeters { get; init; }

    /// <summary>Grille des centres de repères de route (ISO, m, dans l'ordre du fichier) ; null sans repère.</summary>
    public static WallGroundGrid? Build(ReadOnlySpan<Vector3> isoCenters)
    {
        if (isoCenters.Length == 0) return null;
        EngineCoordinates engine = new(EngineAxes.Godot);
        Vector3[] axis = new Vector3[isoCenters.Length];
        for (int i = 0; i < axis.Length; i++) axis[i] = engine.Position(isoCenters[i]);
        float minX = axis[0].X, maxX = axis[0].X, minZ = axis[0].Z, maxZ = axis[0].Z;
        foreach (Vector3 a in axis)
        {
            minX = MathF.Min(minX, a.X);
            maxX = MathF.Max(maxX, a.X);
            minZ = MathF.Min(minZ, a.Z);
            maxZ = MathF.Max(maxZ, a.Z);
        }
        minX -= ReachMeters;
        minZ -= ReachMeters;
        int width = (int)MathF.Ceiling((maxX + ReachMeters - minX) / CellMeters);
        int height = (int)MathF.Ceiling((maxZ + ReachMeters - minZ) / CellMeters);
        float[] altitude = new float[width * height], nearest = new float[width * height];
        Array.Fill(altitude, UnknownMeters);
        Array.Fill(nearest, ReachMeters * ReachMeters);
        int reach = (int)MathF.Ceiling(ReachMeters / CellMeters);
        foreach (Vector3 point in axis)
        {
            int cx = (int)((point.X - minX) / CellMeters), cz = (int)((point.Z - minZ) / CellMeters);
            for (int z = Math.Max(cz - reach, 0); z <= Math.Min(cz + reach, height - 1); z++)
                for (int x = Math.Max(cx - reach, 0); x <= Math.Min(cx + reach, width - 1); x++)
                {
                    float dx = minX + (x + 0.5f) * CellMeters - point.X, dz = minZ + (z + 0.5f) * CellMeters - point.Z;
                    float distance = dx * dx + dz * dz;
                    if (distance >= nearest[z * width + x]) continue;
                    nearest[z * width + x] = distance;
                    altitude[z * width + x] = point.Y;
                }
        }
        return new WallGroundGrid { OriginX = minX, OriginZ = minZ, Width = width, Height = height, AltitudesMeters = altitude };
    }

    /// <summary>Grille de la spéciale ; fichier de route absent ou illisible, ou sans repère : null.</summary>
    public static WallGroundGrid? Read(IContentStore store, string stageId)
    {
        try
        {
            string route = StageCatalog.ReadPackage(store, stageId).Route;
            if (!store.FileExists($"{StageCatalog.PackageDirectory(stageId)}/{route}")) return null;
            using Stream stream = StageCatalog.Open(store, stageId, route);
            using JsonDocument document = JsonDocument.Parse(stream);
            List<Vector3> centers = [];
            foreach (JsonElement frame in document.RootElement.GetProperty("frames").EnumerateArray())
            {
                JsonElement c = frame.GetProperty("center");
                centers.Add(new Vector3(c.GetProperty("x").GetSingle(), c.GetProperty("y").GetSingle(), c.GetProperty("z").GetSingle()));
            }
            return Build([.. centers]);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}
