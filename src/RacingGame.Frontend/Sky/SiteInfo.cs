using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Sky;

/// <summary>Position, fuseau et orientation d'une spéciale (site.json).</summary>
public readonly record struct SiteInfo(double LatitudeDeg, double LongitudeDeg, double AltitudeM, string TimeZoneId, double NorthBearingOfXDeg);

public static class SiteData
{
    /// <summary>site.json via SceneJson.Open ; absent ou illisible : null.</summary>
    public static SiteInfo? Load(IContentStore store, string stageId) => throw new NotImplementedException();
}
