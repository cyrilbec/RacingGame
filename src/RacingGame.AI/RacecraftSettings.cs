namespace RacingGame.AI;

/// <summary>Constants of <see cref="RacecraftPlanner"/> (<c>contrat-course.md</c>, plan 144). Distances in metres, speeds in m/s, times in seconds.</summary>
public sealed record RacecraftSettings
{
    /// <summary>Shortest stay in a mode, except towards the safe ones.</summary>
    public float MinModeSeconds { get; init; } = .4f;
    /// <summary>Largest shift of the line while racing another car.</summary>
    public float MaxShiftMeters { get; init; } = 5f;
    /// <summary>Clearance taken past the one of the tactics, so that the tracking error does not put the two cars back in line.</summary>
    public float ExtraClearanceMeters { get; init; } = .35f;
    /// <summary>Speed at which a shift that is no longer needed (lane of the start, return to the track) goes away.</summary>
    public float ReturnRateMps { get; init; } = 1f;
    /// <summary>Largest position uncertainty counted in a clearance: past it the position of the other car is unknown anyway.</summary>
    public float MaxSigmaMeters { get; init; } = 1f;

    /// <summary>How far ahead in time the drift of another car across the line is carried on, and the drift under which it is only the noise of a car on its line.</summary>
    public float DriftSeconds { get; init; } = 1f;
    public float DriftMinMps { get; init; } = 1f;
    /// <summary>Mean drift over which a car is taken to drive a line of its own, and the time of that mean.</summary>
    public float StrayMps { get; init; } = 1.2f;
    public float StraySeconds { get; init; } = 3f;
    /// <summary>How far ahead in time the own line is read for a car alongside that drives a line of its own.</summary>
    public float AlongsideAheadSeconds { get; init; } = 1f;
    /// <summary>Speed at which a shift is given back to an edge that comes closer.</summary>
    public float EdgeReturnMps { get; init; } = 1.2f;

    /// <summary>Share of the grip a car that moves across under the brakes or in a corner plans its speed on, until it has kept to its path, within this distance and for this time.</summary>
    public float CrossingShare { get; init; } = .92f;
    public float SettledMeters { get; init; } = .3f;
    public float SettleSeconds { get; init; } = .5f;

    public float RejoinOffLineMeters { get; init; } = 4f;
    public float RejoinSpeedShare { get; init; } = .6f;
    public float RejoinSpeedMps { get; init; } = 15f;
    public float RejoinClearSeconds { get; init; } = 3f;
    /// <summary>Longest wait beside the track: behind an endless pack the car comes back anyway, slowly.</summary>
    public float RejoinMaxWaitSeconds { get; init; } = 6f;
    public float RejoinLookBehindMeters { get; init; } = 200f;

    public float CautionSpeedShare { get; init; } = .8f;
    public float CautionGapFactor { get; init; } = 2f;
    /// <summary>Under a yellow flag, only a car slower than this share of the line may be passed.</summary>
    public float CautionObstacleShare { get; init; } = .4f;
    /// <summary>Under a yellow flag, a slow car this close behind another one is waiting for it, centre to centre.</summary>
    public float QueueMeters { get; init; } = 25f;

    public float YieldSpeedShare { get; init; } = .97f;

    public float AttackRangeSeconds { get; init; } = 1.2f;
    public float AttackGapMeters { get; init; } = 6f;
    public float AttackAggressionMeters { get; init; } = 4f;
    /// <summary>Speed advantage without which a short gap alone starts no attack.</summary>
    public float AttackMinClosingMps { get; init; } = .5f;
    public float AttackSlowerShare { get; init; } = .015f;
    public float AttackSlowerSeconds { get; init; } = 3f;
    public float AttackOutsideMps { get; init; } = 3f;
    /// <summary>Time over which the side of an attack must stay free, up to the braking point, when the target is not reached: the one a pass takes.</summary>
    public float AttackRoomSeconds { get; init; } = 3f;
    public float AttackMinSpeedMps { get; init; } = 15f;
    /// <summary>Time left before the braking point under which no attack starts: the car could not even leave the line.</summary>
    public float AttackMinSeconds { get; init; } = 1f;
    public float AttackAbortMeters { get; init; } = 15f;

    /// <summary>Closing on a slower car to pass it: share of the largest deceleration taken and time gap kept, in place of the ones of the following.
    /// Close behind, the later braking of the faster car brings it alongside.</summary>
    public float PrepareBrakeShare { get; init; } = .9f;
    public float PrepareHeadwaySeconds { get; init; } = .1f;
    /// <summary>Above <see cref="PrepareSlowMps"/> the gap grows by the whole time the car takes to answer a full braking: a car that brakes early and hard is not hit from behind.
    /// Under it, the speed left to shed is small and the short gap holds.</summary>
    public float PrepareReactionSeconds { get; init; } = .3f;
    public float PrepareSlowMps { get; init; } = 30f;
    /// <summary>Where an attack reaches the tail of its target: both cars are run on the speeds of the line with this acceleration, over this distance at most.</summary>
    public float MeetAccelerationMps2 { get; init; } = 3f;
    public float MeetMaxMeters { get; init; } = 300f;
    /// <summary>Time past that point over which the side of the attack must still be free.</summary>
    public float AttackRoomAfterSeconds { get; init; } = .5f;
    /// <summary>Longest attack without an overlap, where no braking point ends it.</summary>
    public float AttackMaxSeconds { get; init; } = 12f;
    public float AttackCooldownAtFullAggression { get; init; } = 3f;
    public float AttackCooldownAtZeroAggression { get; init; } = 6f;

    public float DefendRangeSeconds { get; init; } = .6f;
    public float DefendReleaseSeconds { get; init; } = 1.2f;
    public float DefendMinAggression { get; init; } = .3f;
    public float DefendRoomShare { get; init; } = .4f;
    public float DefendMinGapMeters { get; init; } = 8f;
    public float DefendMaxClosingMps { get; init; } = 3f;
    public float DefendMinBrakeMeters { get; init; } = 40f;
    public float DefendMaxSeconds { get; init; } = 10f;

    public float AirLoss { get; init; } = .06f;
    public float AirRangeMeters { get; init; } = 25f;
    public float AirWidthMeters { get; init; } = 1.5f;

    public float StartLaneSeconds { get; init; } = 6f;
    public float StartLaneSpeedMps { get; init; } = 25f;
    public float StartLaneMaxSeconds { get; init; } = 12f;
    /// <summary>Distance after which attacks are allowed when the course has no corner to brake for.</summary>
    public float StartMaxMeters { get; init; } = 1500f;
    /// <summary>Time given to the grid to move off: before it, a car at a standstill ahead is not an obstacle.</summary>
    public float StartGraceSeconds { get; init; } = 2.5f;

    /// <summary>Under this speed a car ahead is an obstacle to drive round, whatever the own speed.</summary>
    public float StoppedMps { get; init; } = 3f;
    /// <summary>Distance kept behind a stopped car: at walking pace a car needs about ten metres to move across by its own width, and closer it can only back out.</summary>
    public float StoppedGapMeters { get; init; } = 10f;
    /// <summary>Speed allowed to a car held at a standstill behind an obstacle, after <see cref="CrawlAfterSeconds"/>.</summary>
    public float CrawlMps { get; init; } = 3f;
    public float CrawlAfterSeconds { get; init; } = 1.5f;
    /// <summary>Distance between the sides of two cars that is enough to go by a stopped one at that speed.</summary>
    public float CrawlClearanceMeters { get; init; } = .1f;
    /// <summary>The same wait when no side is free: the first of a queue takes about fifteen seconds to go round, and the next one needs its run-up.</summary>
    public float CrawlWithoutSideSeconds { get; init; } = 30f;
    /// <summary>Time allowed to creep without moving, after which the cap goes away: the driver then finds itself stuck and backs out.</summary>
    public float ReleaseAfterSeconds { get; init; } = 3f;
}
