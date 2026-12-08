using System.Text.Json;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Scene;

namespace RacingGame.Frontend.Sky;

/// <summary>Position, fuseau et orientation d'une spéciale (site.json).</summary>
public readonly record struct SiteInfo(double LatitudeDeg, double LongitudeDeg, double AltitudeM, string TimeZoneId, double NorthBearingOfXDeg);

public static class SiteData
{
    /// <summary>site.json via SceneJson.Open ; absent ou illisible : null.</summary>
    public static SiteInfo? Load(IContentStore store, string stageId)
    {
        using JsonDocument? document = SceneJson.Open(store, stageId, "site.json");
        if (document is null) return null;
        try
        {
            JsonElement root = document.RootElement;
            string? zone = root.GetProperty("timeZone").GetString();
            if (string.IsNullOrEmpty(zone)) return null;
            return new SiteInfo(root.GetProperty("latitudeDeg").GetDouble(), root.GetProperty("longitudeDeg").GetDouble(),
                root.GetProperty("altitudeM").GetDouble(), zone, root.GetProperty("northBearingOfXDeg").GetDouble());
        }
        catch (Exception e) when (e is InvalidOperationException or KeyNotFoundException or FormatException)
        {
            return null;
        }
    }
}
