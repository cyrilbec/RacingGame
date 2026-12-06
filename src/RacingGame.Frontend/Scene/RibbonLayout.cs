using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

public enum RibbonKind { Joint, Patch, Stain, Skid, Manhole, Crosswalk }

public readonly record struct Ribbon(RibbonKind Kind, Vector3[] PointsMeters, float WidthMeters, float Opacity);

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
            ribbons.Add(new Ribbon((RibbonKind)kindId, points, item.GetProperty("widthMeters").GetSingle(),
                item.TryGetProperty("opacity", out JsonElement o) ? o.GetSingle() : 1f));
        }
        return ribbons.ToArray();
    }
}
