using System.Numerics;

namespace RacingGame.Physics.Suspension;

/// <summary>
/// Pure kinematics of one double-wishbone corner (plan 08). Built once per vehicle and axle: the geometry is solved at every
/// node of a grid (travel x rack travel) and the poses, with their derivatives by implicit differentiation, are stored.
/// Reading is a bilinear interpolation without allocation. The chassis is the fixed frame; wishbones and tie rod are massless
/// rigid links with perfect joints, the upright is a rigid body (see <c>SuspensionKinematics.Solver.cs</c>).
/// </summary>
internal sealed partial class SuspensionKinematics
{
    private readonly KinematicPose[] _nodes;
    /// <summary>Anchor points of the corner at rest (left side), for drawing.</summary>
    public DoubleWishboneGeometry Geometry { get; }
    private readonly int _travelCount, _rackCount, _travelRest, _rackRest;
    private readonly float _travelStep, _rackStep, _inverseTravelStep, _inverseRackStep;

    /// <summary>Solves the rest pose and fills the tables. Throws <see cref="ArgumentException"/> on a degenerate geometry and
    /// <see cref="InvalidOperationException"/> when the linkage cannot reach a node (arm at its stop).</summary>
    public SuspensionKinematics(DoubleWishboneGeometry geometry, KinematicsGrid grid)
    {
        geometry.Validate();
        grid.Validate();
        Geometry = geometry;
        InitializeRestData(geometry);

        _travelStep = grid.TravelStepMeters;
        _rackStep = grid.RackStepMeters;
        _inverseTravelStep = 1f / _travelStep;
        _inverseRackStep = 1f / _rackStep;
        int bump = (int)MathF.Ceiling(grid.CompressionMeters / _travelStep - 1e-4f), rebound = (int)MathF.Ceiling(grid.ExtensionMeters / _travelStep - 1e-4f);
        int rack = grid.RackLimitMeters > 0f ? (int)MathF.Ceiling(grid.RackLimitMeters / _rackStep - 1e-4f) : 0;
        _travelRest = rebound;
        _travelCount = rebound + bump + 1;
        _rackRest = rack;
        _rackCount = 2 * rack + 1;
        _nodes = new KinematicPose[_travelCount * _rackCount];
        BuildTables();
    }

    public float TravelMinMeters => -_travelRest * _travelStep;
    public float TravelMaxMeters => (_travelCount - 1 - _travelRest) * _travelStep;
    public float RackLimitMeters => _rackRest * _rackStep;
    public int TravelNodes => _travelCount;
    public int RackNodes => _rackCount;

    /// <summary>Pose at (travel, rack) by bilinear interpolation; arguments outside the tables are clamped to their edge.</summary>
    public void Sample(float travelMeters, float rackMeters, out KinematicPose pose)
    {
        float ft = (Math.Clamp(travelMeters, TravelMinMeters, TravelMaxMeters) - TravelMinMeters) * _inverseTravelStep;
        int it = Math.Min((int)ft, _travelCount - 2);
        float wt = ft - it;
        int ir = 0;
        float wr = 0f;
        if (_rackCount > 1)
        {
            float fr = (Math.Clamp(rackMeters, -RackLimitMeters, RackLimitMeters) + RackLimitMeters) * _inverseRackStep;
            ir = Math.Min((int)fr, _rackCount - 2);
            wr = fr - ir;
        }
        int next = _rackCount > 1 ? 1 : 0;
        int row = it * _rackCount + ir;
        KinematicPose.Blend(in _nodes[row], in _nodes[row + next], in _nodes[row + _rackCount], in _nodes[row + _rackCount + next], wt, wr, out pose);
    }

    /// <summary>Table node (travel index, rack index), for continuity checks and drawing.</summary>
    public ref readonly KinematicPose Node(int travelIndex, int rackIndex) => ref _nodes[travelIndex * _rackCount + rackIndex];

    /// <summary>Travel of node row <paramref name="travelIndex"/>.</summary>
    public float TravelAt(int travelIndex) => (travelIndex - _travelRest) * _travelStep;

    /// <summary>Rack travel of node column <paramref name="rackIndex"/>.</summary>
    public float RackAt(int rackIndex) => (rackIndex - _rackRest) * _rackStep;

    private void BuildTables()
    {
        // Continuation from the rest pose: along the rack from the centre, then along the travel from each rack node.
        var centerRow = new State[_rackCount];
        State rest = State.Rest;
        for (int ir = _rackRest; ir < _rackCount; ir++)
        {
            State seed = ir == _rackRest ? rest : centerRow[ir - 1];
            Converge(ref seed, 0, RackAt(ir));
            centerRow[ir] = seed;
        }
        for (int ir = _rackRest - 1; ir >= 0; ir--)
        {
            State seed = centerRow[ir + 1];
            Converge(ref seed, 0, RackAt(ir));
            centerRow[ir] = seed;
        }
        for (int ir = 0; ir < _rackCount; ir++)
        {
            State state = centerRow[ir];
            for (int it = _travelRest; it < _travelCount; it++)
            {
                Converge(ref state, TravelAt(it), RackAt(ir));
                _nodes[it * _rackCount + ir] = MakePose(state, RackAt(ir));
            }
            state = centerRow[ir];
            for (int it = _travelRest - 1; it >= 0; it--)
            {
                Converge(ref state, TravelAt(it), RackAt(ir));
                _nodes[it * _rackCount + ir] = MakePose(state, RackAt(ir));
            }
        }
    }

    /// <summary>Direct solution (no table) at (travel, rack), reached from the rest pose by continuation; for verification.</summary>
    public KinematicPose Solve(float travelMeters, float rackMeters)
    {
        State state = State.Rest;
        int steps = Math.Max(1, (int)MathF.Ceiling(MathF.Max(MathF.Abs(travelMeters), MathF.Abs(rackMeters)) / 0.005f));
        for (int i = 1; i <= steps; i++)
            Converge(ref state, (double)travelMeters * i / steps, (double)rackMeters * i / steps);
        return MakePose(state, rackMeters);
    }
}
