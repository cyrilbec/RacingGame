using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

public enum RibbonKind { Joint, Patch, Stain, Skid, Manhole, Crosswalk, WallFoot, WallBase }

public readonly record struct Ribbon(RibbonKind Kind, Vector3[] PointsMeters, float WidthMeters, float Opacity)
{
    /// <summary>Lignes de la bande (repère ISO, mètres), toutes de même longueur ; <c>PointsMeters</c> en est la première. Null hors <c>wallfoot.json</c>.</summary>
    public Vector3[][]? RowsMeters { get; init; }

    /// <summary>Teinte de la bande, de 0 (gris) à 1 (sable ocre) ; 0 hors <c>wallfoot.json</c>.</summary>
    public float Tone { get; init; }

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

    /// <summary>Types de <c>wallfoot.json</c>, à la suite de <see cref="KindNames"/> (indices 6 et 7 de <see cref="RibbonKind"/>).</summary>
    private static readonly string[] WallKindNames = ["wallfoot", "wallbase"];

    /// <summary>Rubans de <c>ribbons.json</c> puis de <c>wallfoot.json</c> : type connu et lignes cohérentes (<c>RoadRibbons.Build</c>).</summary>
    public static Ribbon[] Read(IContentStore store, string stageId)
    {
        List<Ribbon> ribbons = [];
        ReadRibbons(store, stageId, ribbons);
        ReadWallFoot(store, stageId, ribbons);
        return ribbons.ToArray();
    }

    private static void ReadRibbons(IContentStore store, string stageId, List<Ribbon> ribbons)
    {
        using JsonDocument? document = SceneJson.Open(store, stageId, "ribbons.json");
        if (document is null || !document.RootElement.TryGetProperty("ribbons", out JsonElement items)) return;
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
    }

    /// <summary>Bandes de <c>wallfoot.json</c> : au moins deux lignes de même longueur (au moins deux points) ; sinon l'élément est ignoré.</summary>
    private static void ReadWallFoot(IContentStore store, string stageId, List<Ribbon> ribbons)
    {
        using JsonDocument? document = SceneJson.Open(store, stageId, "wallfoot.json");
        if (document is null || !document.RootElement.TryGetProperty("ribbons", out JsonElement items)) return;
        foreach (JsonElement item in items.EnumerateArray())
        {
            int kindIndex = Array.IndexOf(WallKindNames, item.GetProperty("kind").GetString() ?? "");
            JsonElement rowsJson = item.GetProperty("rows");
            int rowCount = rowsJson.GetArrayLength();
            if (kindIndex < 0 || rowCount < 2) continue;
            int length = rowsJson[0].GetArrayLength();
            if (length < 2) continue;
            bool same = true;
            foreach (JsonElement row in rowsJson.EnumerateArray()) same &= row.GetArrayLength() == length;
            if (!same) continue;
            Vector3[][] rows = new Vector3[rowCount][];
            int r = 0;
            foreach (JsonElement row in rowsJson.EnumerateArray())
            {
                rows[r] = new Vector3[length];
                int index = 0;
                foreach (JsonElement p in row.EnumerateArray())
                    rows[r][index++] = SceneJson.ToIso(new Vector3(p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle()));
                r++;
            }
            ribbons.Add(new Ribbon((RibbonKind)(KindNames.Length + kindIndex), rows[0], item.GetProperty("widthMeters").GetSingle(),
                item.TryGetProperty("opacity", out JsonElement o) ? o.GetSingle() : 1f)
            {
                RowsMeters = rows,
                Tone = item.TryGetProperty("tone", out JsonElement t) ? t.GetSingle() : 0f,
            });
        }
    }
}
