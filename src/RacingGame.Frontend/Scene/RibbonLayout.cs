using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

public enum RibbonKind { Joint, Patch, Stain, Skid, Manhole, Crosswalk }

public readonly record struct Ribbon(RibbonKind Kind, Vector3[] PointsMeters, float WidthMeters, float Opacity)
{
    /// <summary>
    /// Clé <c>road</c> du fichier : un couple (station, décalage latéral) en mètres par point, dans la route. Null si la clé est absente ou si
    /// son nombre de couples diffère de celui des points. Valeurs du fichier, sans changement de repère.
    /// </summary>
    public Vector2[]? Road { get; init; }
}

public static class RibbonLayout
{
    public const float CellMeters = 100f, LiftMeters = 0.002f, MinJointMeshMeters = 0.12f;

    private static readonly string[] KindNames = ["joint", "patch", "stain", "skid", "manhole", "crosswalk"];

    /// <summary>Rubans de <c>ribbons.json</c> : type connu et au moins deux points (<c>RoadRibbons.Build</c>).</summary>
    public static Ribbon[] Read(IContentStore store, string stageId)
    {
        using JsonDocument? document = SceneJson.Open(store, stageId, "ribbons.json");
        if (document is null || !document.RootElement.TryGetProperty("ribbons", out JsonElement items)) return [];
        List<Ribbon> ribbons = [];
        foreach (JsonElement item in items.EnumerateArray())
        {
            int kindId = Array.IndexOf(KindNames, item.GetProperty("kind").GetString() ?? "");
            JsonElement pointsJson = item.GetProperty("points");
            int count = pointsJson.GetArrayLength();
            if (kindId < 0 || count < 2) continue;
            Vector3[] points = new Vector3[count];
            int index = 0;
            foreach (JsonElement p in pointsJson.EnumerateArray())
                points[index++] = SceneJson.ToIso(new Vector3(p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle()));
            Vector2[]? road = null;
            if (item.TryGetProperty("road", out JsonElement roadJson) && roadJson.GetArrayLength() == count)
            {
                road = new Vector2[count];
                index = 0;
                foreach (JsonElement r in roadJson.EnumerateArray()) road[index++] = new Vector2(r[0].GetSingle(), r[1].GetSingle());
            }
            ribbons.Add(new Ribbon((RibbonKind)kindId, points, item.GetProperty("widthMeters").GetSingle(),
                item.TryGetProperty("opacity", out JsonElement o) ? o.GetSingle() : 1f) { Road = road });
        }
        return ribbons.ToArray();
    }
}
