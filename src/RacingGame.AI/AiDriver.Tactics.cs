using RacingGame.Session.Race;

namespace RacingGame.AI;

public sealed partial class AiDriver
{
    /// <summary>Follows and avoids the cars around; null (default): the driver ignores them and stays the same to the bit.</summary>
    public TacticalPlanner? Tactics { get; init; }

    /// <summary>Races them as well (overtaking, defence, flags); needs <see cref="Tactics"/>. Null: follow and avoid only.</summary>
    public RacecraftPlanner? Racecraft { get; init; }

    private RaceView? _view;
    private int _viewId;

    public bool UsesRaceView => Tactics is not null;

    public void BindRaceView(RaceView? view, int participantId) => (_view, _viewId) = (view, participantId);

    /// <summary>Shift of the line applied at the last command, positive to the left; zero without a plan.</summary>
    public float LateralShiftMeters { get; private set; }

    /// <summary>Cap on the speed applied at the last command; +∞ without a plan.</summary>
    public float SpeedCapMps { get; private set; } = float.PositiveInfinity;

    /// <summary>What the race driver was doing at its last decision.</summary>
    public RacecraftMode RaceMode { get; private set; }
}
