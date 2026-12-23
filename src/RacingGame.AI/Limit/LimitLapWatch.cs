using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.AI.Limit;

/// <summary>
/// What a stint of the driver at the limit looks like zone by zone (evenly spaced along the corridor): time spent, and faults of the driving, in seconds
/// of penalty: a wall touched or grazed, the four wheels past the track limits (the rule the game applies to the player), a car far from its line.
/// </summary>
public sealed class LimitLapWatch(VehicleSpecs specs, StageSetup stage, LimitControl control, AiDriver driver, int zones, float wallMargin = .15f) : IPresentationFreeObserver
{
    /// <summary>Time with the four wheels off that the game sanctions, in seconds.</summary>
    public const double OffenceSeconds = .2;
    private const float FreeOffLine = 1.5f;
    private readonly List<double[]> _times = [], _faults = [];
    private double _last = -1, _offSince = -1;
    private int _steps;
    private bool _touching;

    /// <summary>Time in each zone, lap by lap (the first lap starts from the grid).</summary>
    public IReadOnlyList<double[]> Times => _times;
    public IReadOnlyList<double[]> Faults => _faults;
    public int Contacts { get; private set; }
    public int Offences { get; private set; }

    public int Zone => Math.Min(zones - 1, (int)(control.Path.NodeAt[control.Station] * zones / control.Path.Corridor.Count));

    public void See(PublishedStep step)
    {
        int lap = driver.LoopsCompleted;
        while (_times.Count <= lap) { _times.Add(new double[zones]); _faults.Add(new double[zones]); }
        double now = step.SimulationTimeSeconds, dt = _last < 0 ? 0 : now - _last;
        _last = now;
        int zone = Zone;
        double[] faults = _faults[lap];
        _times[lap][zone] += dt;
        if (step.Telemetry is not { } t) return;
        if (Off(t.FrontLeft) && Off(t.FrontRight) && Off(t.RearLeft) && Off(t.RearRight))
        {
            if (_offSince < 0) _offSince = now;
            faults[zone] += 5 * dt;
        }
        else
        {
            if (_offSince >= 0 && now - _offSince >= OffenceSeconds) { Offences++; faults[zone] += 2; }
            _offSince = -1;
        }
        faults[zone] += .3 * dt * MathF.Max(0f, MathF.Abs(control.LeftOfLineMeters) - FreeOffLine);
        if (t.ChassisContactCount == 0 && ++_steps % 8 != 0) return;
        bool near = Near(step.Vehicle.State, wallMargin);
        if (!near) { _touching = false; return; }
        faults[zone] += 5 * dt;
        if (_touching || t.ChassisContactCount == 0 || !Near(step.Vehicle.State, .05f)) return;
        _touching = true;
        Contacts++;
        faults[zone] += 2;
    }

    /// <summary>A sphere of the body is within a margin of an obstacle (wall, bollard, tyre stack), not of the ground.</summary>
    private bool Near(in VehicleState state, float margin)
    {
        foreach (ChassisCollisionSphere sphere in specs.ChassisCollisionSpheres ?? [])
            if (stage.Terrain.TryQueryCollision(state.PositionMeters + Vector3.Transform(sphere.CenterMeters, state.Orientation), sphere.RadiusMeters + margin, out _)) return true;
        return false;
    }

    private static bool Off(in WheelTelemetry w) => w.HasContact && w.Surface is SurfaceType.Grass or SurfaceType.Gravel or SurfaceType.Sand or SurfaceType.Dirt;
}
