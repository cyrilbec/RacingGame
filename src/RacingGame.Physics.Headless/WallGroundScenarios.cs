using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Scene;
using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Plan 83, prompt 01 : grille d'altitude des murs calculée par le cœur (<see cref="WallGroundGrid"/>), publiée par la description
/// (<c>StageSceneInfo.WallGround</c>, clé <c>wallGround</c> du JSON). Cas 1 et 2 : valeurs du contrat ; cas 3 : égalité au bit avec l'ancien algorithme de Godot.
/// </summary>
internal static class WallGroundScenarios
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void RequireCell(WallGroundGrid grid, int x, int z, float expected, string name) =>
        Require(BitConverter.SingleToInt32Bits(grid.AltitudesMeters[z * grid.Width + x]) == BitConverter.SingleToInt32Bits(expected),
            $"{name} : cellule ({x}, {z}) = {grid.AltitudesMeters[z * grid.Width + x]}, attendu {expected}");

    public static void Verify()
    {
        // Cas 1 : un repère ISO (0, 0, 5).
        WallGroundGrid one = WallGroundGrid.Build([new Vector3(0f, 0f, 5f)]) ?? throw new InvalidOperationException("cas 1 : grille nulle");
        Require(one.OriginX == -24f && one.OriginZ == -24f && one.Width == 24 && one.Height == 24, $"cas 1 : {one.OriginX}, {one.OriginZ}, {one.Width} x {one.Height}");
        Require(1f / (one.Width * WallGroundGrid.CellMeters) == 1f / 48f, "cas 1 : rectangle");
        RequireCell(one, 12, 12, 5f, "cas 1");
        RequireCell(one, 0, 12, 5f, "cas 1");
        RequireCell(one, 0, 0, -1000f, "cas 1");

        // Cas 2 : (0, 0, 5) puis (0, -10, 7) ; plan : X 0 puis X 10.
        WallGroundGrid two = WallGroundGrid.Build([new Vector3(0f, 0f, 5f), new Vector3(0f, -10f, 7f)]) ?? throw new InvalidOperationException("cas 2 : grille nulle");
        Require(two.Width == 29 && two.Height == 24, $"cas 2 : {two.Width} x {two.Height}");
        RequireCell(two, 16, 12, 7f, "cas 2");
        RequireCell(two, 14, 12, 5f, "cas 2");
        RequireCell(two, 13, 12, 5f, "cas 2");

        Require(WallGroundGrid.Build([]) is null, "aucun repère : grille nulle attendue");

        // Cas 3 : long_beach, égal au bit à l'ancien algorithme de Godot.
        IContentStore store = new DirectoryContentStore(GameHostScenarios.FindClientRoot());
        WallGroundGrid grid = WallGroundGrid.Read(store, "long_beach") ?? throw new InvalidOperationException("cas 3 : grille nulle");
        (float originX, float originZ, int width, int height, float[] altitude) = GodotReference(store);
        Require(grid.Width == width && grid.Height == height, $"cas 3 : {grid.Width} x {grid.Height}, ancien {width} x {height}");
        Require(BitConverter.SingleToInt32Bits(grid.OriginX) == BitConverter.SingleToInt32Bits(originX) && BitConverter.SingleToInt32Bits(grid.OriginZ) == BitConverter.SingleToInt32Bits(originZ), "cas 3 : origine");
        for (int i = 0; i < altitude.Length; i++)
            Require(BitConverter.SingleToInt32Bits(grid.AltitudesMeters[i]) == BitConverter.SingleToInt32Bits(altitude[i]), $"cas 3 : cellule {i} = {grid.AltitudesMeters[i]}, ancien {altitude[i]}");

        // JSON de rg_content_describe_stage : wallGround décodé = grille du contrat.
        HostContent content = new DirectoryHostContent(GameHostScenarios.FindClientRoot(), Path.GetTempPath());
        StageSceneInfo scene = HostSceneDescriptions.Stage(content, "long_beach");
        byte[] json = SceneDescriptionJson.Stage(scene, HostSceneDescriptions.FamilyName);
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement g = document.RootElement.GetProperty("wallGround");
        Require(g.GetProperty("frame").GetString() == "sol-tampons", "JSON : frame");
        Require(g.GetProperty("cellMeters").GetSingle() == 2f && g.GetProperty("unknownMeters").GetSingle() == -1000f, "JSON : cellMeters, unknownMeters");
        Require(g.GetProperty("width").GetInt32() == width && g.GetProperty("height").GetInt32() == height, "JSON : taille");
        Require(BitConverter.SingleToInt32Bits(g.GetProperty("originX").GetSingle()) == BitConverter.SingleToInt32Bits(originX)
            && BitConverter.SingleToInt32Bits(g.GetProperty("originZ").GetSingle()) == BitConverter.SingleToInt32Bits(originZ), "JSON : origine");
        byte[] bytes = Convert.FromBase64String(g.GetProperty("altitudes").GetString()!);
        Require(bytes.Length == altitude.Length * sizeof(float), $"JSON : {bytes.Length} octets, attendu {altitude.Length * sizeof(float)}");
        for (int i = 0; i < altitude.Length; i++)
            Require(BitConverter.ToInt32(bytes, i * sizeof(float)) == BitConverter.SingleToInt32Bits(altitude[i]), $"JSON : altitude {i}");
        Console.WriteLine($"    long_beach : grille {width} x {height}, JSON {json.Length} octets");
    }

    /// <summary>Copie de test de l'ancien <c>StageMaterials.WallGround</c> de Godot (mêmes opérations flottantes).</summary>
    private static (float OriginX, float OriginZ, int Width, int Height, float[] Altitude) GodotReference(IContentStore store)
    {
        const float cell = 2f, reachMeters = 24f, unknown = -1000f;
        using Stream stream = store.OpenRead(StageCatalog.PackageDirectory("long_beach") + "/route.json");
        using JsonDocument document = JsonDocument.Parse(stream);
        List<Vector3> axis = [];
        foreach (JsonElement frame in document.RootElement.GetProperty("frames").EnumerateArray())
        {
            JsonElement c = frame.GetProperty("center");
            axis.Add(new Vector3(-c.GetProperty("y").GetSingle(), c.GetProperty("z").GetSingle(), -c.GetProperty("x").GetSingle()));
        }
        float minX = axis.Min(a => a.X) - reachMeters, minZ = axis.Min(a => a.Z) - reachMeters;
        int width = (int)MathF.Ceiling((axis.Max(a => a.X) + reachMeters - minX) / cell);
        int height = (int)MathF.Ceiling((axis.Max(a => a.Z) + reachMeters - minZ) / cell);
        float[] altitude = new float[width * height], nearest = new float[width * height];
        Array.Fill(altitude, unknown);
        Array.Fill(nearest, reachMeters * reachMeters);
        int reach = (int)MathF.Ceiling(reachMeters / cell);
        foreach (Vector3 point in axis)
        {
            int cx = (int)((point.X - minX) / cell), cz = (int)((point.Z - minZ) / cell);
            for (int z = Math.Max(cz - reach, 0); z <= Math.Min(cz + reach, height - 1); z++)
                for (int x = Math.Max(cx - reach, 0); x <= Math.Min(cx + reach, width - 1); x++)
                {
                    float dx = minX + (x + 0.5f) * cell - point.X, dz = minZ + (z + 0.5f) * cell - point.Z;
                    float distance = dx * dx + dz * dz;
                    if (distance >= nearest[z * width + x]) continue;
                    nearest[z * width + x] = distance;
                    altitude[z * width + x] = point.Y;
                }
        }
        return (minX, minZ, width, height, altitude);
    }
}
