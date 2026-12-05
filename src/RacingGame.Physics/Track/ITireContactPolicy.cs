namespace RacingGame.Physics.Track;

/// <summary>Contact-patch policy of a track: whether the tire patch samples follow the local slope.</summary>
public interface ITireContactPolicy
{
    bool TirePatchFollowsSlope { get; }
}
