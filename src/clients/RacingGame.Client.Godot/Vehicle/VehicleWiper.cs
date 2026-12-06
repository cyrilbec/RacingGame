using Godot;
using RacingGame.Host;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>
/// Moves the windscreen wipers of the model (1 to 4 blades, <c>visual.wipers</c>). The physics session owns the motion
/// (the host's wiper system: motor, linkage, lift, yaw); this class only reads the published, interpolated
/// <see cref="WipersView"/> and turns each blade about its pivot. The `WiperPivot` marker of a blade gives the glass
/// frame of the physics (+Y normal to the glass, +Z along the parked arm, +X to the right) and the arm pivot; the blade node and the marker
/// share the same parent. The driven angle and the yaw both turn the arm about its spindle: +Y of the optional
/// <see cref="AxisMarkerName"/> child of the marker (a pivot on a curved glass, where the spindle leans away from the mean normal),
/// else the glass normal. The lift opens the arm about its hinge, which lies in the glass across the modelled arm.
/// </summary>
internal sealed class VehicleWiper : IVehicleVisualExtension
{
    /// <summary>Optional child of a pivot marker: its +Y is the spindle the arm turns about.</summary>
    private const string AxisMarkerName = "Axis";

    private sealed class Blade(Node3D node, Transform3D rest, Transform3D pivot, Basis glassToModel, Transform3D pivotInModel, float armAngleRad)
    {
        public readonly Transform3D PivotInModel = pivotInModel;
        public readonly Node3D Node = node;
        public readonly Transform3D Rest = rest;
        public readonly Transform3D Pivot = pivot;
        public readonly Transform3D PivotInverse = pivot.AffineInverse();
        public readonly Basis GlassToModel = glassToModel;
        public readonly float ArmAngleRad = armAngleRad;
        public readonly Basis Hinge = new(Vector3.Up, armAngleRad);
    }

    private readonly Blade[] _blades;
    private readonly float[] _displayAngles;
    private readonly WipersInfo _configuration;
    private readonly Func<WiperGeometry, IWiperRehearsal?>? _rehearsal;
    private readonly Node3D? _motorMarker;
    private readonly Node3D _model;

    private VehicleWiper(Node3D model, WipersInfo configuration, Blade[] blades, Node3D? motorMarker, Func<WiperGeometry, IWiperRehearsal?>? rehearsal)
    {
        _rehearsal = rehearsal;
        _model = model;
        _configuration = configuration;
        _blades = blades;
        _motorMarker = motorMarker;
        _displayAngles = new float[blades.Length];
    }

    public int BladeCount => _blades.Length;

    /// <summary>Displayed angle of each blade about the glass normal (rad), as last applied: what <see cref="RacingGame.Host.Presentation.WindscreenWater"/> reads.</summary>
    internal ReadOnlySpan<float> DisplayAnglesRad => _displayAngles;

    /// <summary>Range swept by all the blades (rad): from the parked angle to the end of the sweep, widened over the blades.</summary>
    internal (float Min, float Max) SweepRangeRad()
    {
        float lo = float.MaxValue, hi = float.MinValue;
        foreach (WiperBladeInfo blade in _configuration.Blades)
        {
            float a = blade.RestAngleDeg * MathF.PI / 180f, b = (blade.RestAngleDeg + blade.SweepAngleDeg) * MathF.PI / 180f;
            lo = MathF.Min(lo, MathF.Min(a, b));
            hi = MathF.Max(hi, MathF.Max(a, b));
        }
        return (lo, hi);
    }

    /// <summary>Effective radius of the blade (m).</summary>
    internal float RadiusMeters(int blade) => _configuration.Blades[blade].RadiusMeters;

    /// <summary>Spindle frame of the blade in the model frame: origin at the pivot, +Y along the spindle.</summary>
    internal Transform3D PivotInModel(int blade) => _blades[blade].PivotInModel;

    /// <summary>
    /// Direction of the arm in the model frame when the blade is displayed at <paramref name="angleRad"/> (as in <see cref="DisplayAnglesRad"/>).
    /// Angle 0 is the modelled pose, read on the mesh, so a wiped zone follows the blade whatever the marker's +Z.
    /// </summary>
    internal Vector3 ArmDirection(int blade, float angleRad)
    {
        (float sin, float cos) = MathF.SinCos(_blades[blade].ArmAngleRad + angleRad);
        return _blades[blade].PivotInModel.Basis * new Vector3(sin, 0f, cos);
    }

    /// <summary>Null when <paramref name="configuration"/> is absent or a blade does not find its node and marker in the model.</summary>
    public static VehicleWiper? Create(Node3D model, WipersInfo? configuration, Func<WiperGeometry, IWiperRehearsal?>? rehearsal = null)
    {
        if (configuration is null) return null;
        List<Blade> blades = [];
        foreach (WiperBladeInfo declared in configuration.Blades)
        {
            if (model.FindChild(declared.PivotMarker, true, false) is not Node3D marker ||
                model.GetNodeOrNull<Node3D>(declared.Node) is not { } node || node.GetParent() is not Node3D parent)
            {
                GD.PushWarning($"visual.wipers : balai '{declared.Node}' introuvable (nœud ou marqueur '{declared.PivotMarker}'), essuie-glaces désactivés.");
                return null;
            }
            Transform3D toParent = parent.GlobalTransform.AffineInverse(), toModel = model.GlobalTransform.AffineInverse();
            Transform3D pivot = toParent * marker.GlobalTransform;
            Basis glass = pivot.Basis.Orthonormalized();
            Node3D axis = marker.GetNodeOrNull<Node3D>(AxisMarkerName) ?? marker;
            Transform3D spindle = new((toParent * axis.GlobalTransform).Basis.Orthonormalized(), pivot.Origin);
            blades.Add(new Blade(node, node.Transform, spindle, glass,
                new Transform3D((toModel * axis.GlobalTransform).Basis.Orthonormalized(), (toModel * marker.GlobalTransform).Origin),
                ArmAngle(node, spindle.AffineInverse() * toParent)));
        }
        Node3D? motor = configuration.MotorMarker is { } name ? model.FindChild(name, true, false) as Node3D : null;
        return new VehicleWiper(model, configuration, [.. blades], motor, rehearsal);
    }

    /// <summary>Vertices of the meshes of <paramref name="node"/> (itself and its descendants), taken from world space through <paramref name="fromWorld"/>.</summary>
    private static IEnumerable<Vector3> Vertices(Node3D node, Transform3D fromWorld)
    {
        foreach (MeshInstance3D mesh in node.FindChildren("*", nameof(MeshInstance3D), owned: false).Prepend(node).OfType<MeshInstance3D>())
        {
            if (mesh.Mesh is null) continue;
            Transform3D transform = fromWorld * mesh.GlobalTransform;
            foreach (Vector3 vertex in mesh.Mesh.GetFaces()) yield return transform * vertex;
        }
    }

    /// <summary>
    /// Angle of the modelled arm about the spindle, from +Z toward +X (rad): the direction of the centroid of the node's vertices.
    /// 0 (arm along +Z, the marker contract) when the node holds no mesh or its centroid sits on the pivot.
    /// </summary>
    private static float ArmAngle(Node3D node, Transform3D spindleFromWorld)
    {
        Vector3 sum = Vector3.Zero;
        int count = 0;
        foreach (Vector3 vertex in Vertices(node, spindleFromWorld))
        {
            sum += vertex;
            count++;
        }
        return count == 0 || new Vector2(sum.X, sum.Z).Length() < 0.01f * count ? 0f : MathF.Atan2(sum.X, sum.Z);
    }

    /// <summary>
    /// The glass frame and the position of each blade and of the motor, taken from the model; the host completes them with the physical values.
    /// Body frame: ISO (X forward, Y left, Z up); model axes: X right, Y up, Z back.
    /// </summary>
    public WiperGeometry ResolveGeometry(Vector3 axleMidpointModel)
    {
        List<WiperBladeGeometry> resolved = [];
        // Columns are the images of the body axes X, Y, Z in the model axes.
        Basis bodyToModel = CoordinateConverter.IsoAxesInGodot;
        for (int i = 0; i < _blades.Length; i++)
        {
            Blade blade = _blades[i];
            // glass = glassToModelᵀ · model, and model = (-y, z, -x) of the body.
            Quaternion q = (blade.GlassToModel.Transposed() * bodyToModel).GetRotationQuaternion();
            resolved.Add(new WiperBladeGeometry(new NQuaternion(q.X, q.Y, q.Z, q.W),
                CoordinateConverter.ToIsoPosition(blade.Pivot.Origin - axleMidpointModel)));
        }
        NVector3 motor = _motorMarker is not null
            ? CoordinateConverter.ToIsoPosition(_model.GlobalTransform.AffineInverse() * _motorMarker.GlobalPosition - axleMidpointModel)
            : resolved[0].PivotBodyMeters;
        return new WiperGeometry(resolved, motor);
    }

    /// <summary>A wiper system of the host on the geometry of the model (verification tools); null when the host has none.</summary>
    public IWiperRehearsal? CreateRehearsal() => _rehearsal?.Invoke(ResolveGeometry(Vector3.Zero));

    public void Reset() => ApplyView(default);

    void IVehicleVisualExtension.Present(in VehiclePresentContext context) =>
        ApplyView(in context.View.Wipers);

    internal void Apply(WipersView wipers) => ApplyView(in wipers);

    private void ApplyView(in WipersView wipers)
    {
        for (int i = 0; i < _blades.Length; i++)
        {
            // The parked blade sits at its configured rest angle, so a sweep may be centred on the modelled pose.
            float rest = _configuration.Blades[i].RestAngleDeg * MathF.PI / 180f;
            float yaw = rest + (i < wipers.BladeCount ? wipers.YawRad[i] + wipers.DriveAnglesRad[i] : 0f);
            float lift = i < wipers.BladeCount ? wipers.LiftRad[i] : 0f;
            _displayAngles[i] = yaw;
            _blades[i].Node.Transform = Pose(_blades[i], yaw, lift);
        }
    }

    /// <summary>Transform of the blade node turned by <paramref name="yaw"/> about its spindle and opened by <paramref name="lift"/>.</summary>
    private static Transform3D Pose(Blade blade, float yaw, float lift)
    {
        // Lift turns the tip toward +Y about the hinge (a negative rotation about +X for an arm along +Z), then the arm yaws.
        Basis motion = new Basis(Vector3.Up, yaw) * blade.Hinge * new Basis(Vector3.Right, -lift) * blade.Hinge.Inverse();
        return blade.Pivot * new Transform3D(motion, Vector3.Zero) * blade.PivotInverse * blade.Rest;
    }

    // A point 0.8 m up the arm, in the blade's own frame: the tip, to measure the visible motion.
    private static Vector3 TipOffset(Blade blade) => (blade.Rest.AffineInverse() * blade.Pivot) * new Vector3(0f, 0f, 0.8f);

    /// <summary>
    /// Diagnostics: how well each blade follows the glass over its sweep. <c>Drift</c> is the largest change (m) of the median gap between the
    /// blade (the vertices of its node beyond 40 % of the tip radius) and the glass, from the modelled pose, over the poses of the sweep where the
    /// blade is over the glass (97 % of these points face it: a blade that sweeps past the edge of the glass is not judged there); the gap is
    /// measured along the glass normal of the marker. -1 when fewer than three poses can be judged. <c>Reach</c> is the distance (m) from the
    /// spindle to the farthest vertex and <c>Tip</c> that vertex in the modelled pose, in the model frame.
    /// </summary>
    internal (float Drift, float Reach, Vector3 Tip)[] GlassFit(Node3D windshield)
    {
        const int Poses = 16, MaxPoints = 96;
        Transform3D toModel = _model.GlobalTransform.AffineInverse();
        Vector3[] glass = [.. Vertices(windshield, toModel)];
        (float, float, Vector3)[] fit = new (float, float, Vector3)[_blades.Length];
        List<float> gaps = [];
        for (int i = 0; i < _blades.Length; i++)
        {
            Blade blade = _blades[i];
            Transform3D fromParent = toModel * ((Node3D)blade.Node.GetParent()).GlobalTransform, toSpindle = blade.PivotInverse * blade.Rest;
            List<Vector3> local = [.. Vertices(blade.Node, blade.Node.GlobalTransform.AffineInverse())];
            float reach = 0f;
            Vector3 tip = default;
            foreach (Vector3 vertex in local)
            {
                Vector3 inSpindle = toSpindle * vertex;
                float radius = new Vector2(inSpindle.X, inSpindle.Z).Length();
                if (radius <= reach) continue;
                reach = radius;
                tip = vertex;
            }
            local.RemoveAll(vertex => { Vector3 p = toSpindle * vertex; return new Vector2(p.X, p.Z).Length() < 0.4f * reach; });
            int stride = Math.Max(1, local.Count / MaxPoints);
            List<Vector3> points = [.. local.Where((_, index) => index % stride == 0)];
            Vector3 normal = (fromParent.Basis * blade.GlassToModel.Y).Normalized();
            (float reference, float facing) = MedianGap(glass, points, fromParent * Pose(blade, 0f, 0f), normal, gaps);
            float drift = 0f;
            int judged = 0;
            WiperBladeInfo declared = _configuration.Blades[i];
            for (int pose = 0; facing >= 0.5f && pose <= Poses; pose++)
            {
                float yaw = (declared.RestAngleDeg + declared.SweepAngleDeg * pose / Poses) * MathF.PI / 180f;
                (float median, float over) = MedianGap(glass, points, fromParent * Pose(blade, yaw, 0f), normal, gaps);
                if (over < 0.97f) continue;
                drift = MathF.Max(drift, MathF.Abs(median - reference));
                judged++;
            }
            fit[i] = (judged >= 3 ? drift : -1f, reach, fromParent * blade.Rest * tip);
        }
        return fit;
    }

    /// <summary>
    /// Median, over <paramref name="points"/> placed by <paramref name="toModel"/>, of the signed distance from the glass triangles to the point
    /// along <paramref name="normal"/> (positive outside), and the share of the points whose normal line meets the glass.
    /// </summary>
    private static (float Median, float Facing) MedianGap(Vector3[] glass, List<Vector3> points, Transform3D toModel, Vector3 normal, List<float> gaps)
    {
        gaps.Clear();
        foreach (Vector3 local in points)
        {
            Vector3 point = toModel * local;
            float nearest = float.NaN;
            for (int t = 0; t + 2 < glass.Length; t += 3)
            {
                Vector3 a = glass[t], e1 = glass[t + 1] - a, e2 = glass[t + 2] - a, h = normal.Cross(e2);
                float det = e1.Dot(h);
                if (MathF.Abs(det) < 1e-12f) continue;
                Vector3 s = point - a;
                float u = s.Dot(h) / det;
                if (u < 0f || u > 1f) continue;
                Vector3 q = s.Cross(e1);
                float v = normal.Dot(q) / det;
                if (v < 0f || u + v > 1f) continue;
                float along = e2.Dot(q) / det;
                if (float.IsNaN(nearest) || MathF.Abs(along) < MathF.Abs(nearest)) nearest = along;
            }
            if (!float.IsNaN(nearest)) gaps.Add(-nearest);
        }
        if (gaps.Count == 0) return (0f, 0f);
        gaps.Sort();
        return (gaps[gaps.Count / 2], (float)gaps.Count / points.Count);
    }

    /// <summary>Diagnostics: runs the passive dynamics of the first blade under constant glass-frame inputs, as if the vehicle had been driven so.</summary>
    public (float YawRad, float LiftRad, float TipDisplacementMeters) Force(Vector3 air, Vector3 specificForce, float seconds)
    {
        if (CreateRehearsal() is not { } rehearsal) return (0f, 0f, 0f);
        Blade blade = _blades[0];
        Apply(default);
        Vector3 before = blade.Node.Transform * TipOffset(blade);
        WipersView settled = rehearsal.Settle(new NVector3(air.X, air.Y, air.Z), new NVector3(specificForce.X, specificForce.Y, specificForce.Z), seconds);
        Apply(settled);
        float tip = (blade.Node.Transform * TipOffset(blade) - before).Length();
        Apply(default);
        return (settled.YawRad.X, settled.LiftRad.X, tip);
    }

    /// <summary>
    /// Diagnostics: runs a wiper system of the host built from the resolved specs at 400 Hz in the given mode for
    /// <paramref name="seconds"/> (with an optional one-shot sweep), then in Off for <paramref name="settleSeconds"/>, and reports, per blade, the range of driven
    /// angle covered (parked angle included), the final driven angle relative to the parked one and the largest displacement of its tip from the parked pose.
    /// The parked driven angle is not zero when <c>phaseDeg</c> parks the crank mid-stroke (the rest angle then brings the blade back to the modelled pose).
    /// </summary>
    public global::Godot.Collections.Dictionary Simulate(int mode, double seconds, bool sweepFirst, double settleSeconds)
    {
        if (CreateRehearsal() is not { } system) return [];
        Apply(system.View());
        double[] park = [.. Enumerable.Range(0, _blades.Length).Select(i => (double)system.DriveAngleRad(i))];
        double[] lowest = [.. park], highest = [.. park];
        Vector3[] before = [.. _blades.Select(blade => blade.Node.Transform * TipOffset(blade))];
        double[] peakTip = new double[_blades.Length];
        NVector3 gravity = new(0f, 0f, 9.80665f);
        int steps = (int)((seconds + settleSeconds) * 400d), driven = (int)(seconds * 400d);
        for (int step = 0; step < steps; step++)
        {
            system.Step(1f / 400f, step < driven ? mode : 0, sweepFirst && step == 0, NVector3.Zero, gravity);
            Apply(system.View());
            for (int i = 0; i < _blades.Length; i++)
            {
                double angle = system.DriveAngleRad(i);
                lowest[i] = Math.Min(lowest[i], angle);
                highest[i] = Math.Max(highest[i], angle);
                peakTip[i] = Math.Max(peakTip[i], (_blades[i].Node.Transform * TipOffset(_blades[i]) - before[i]).Length());
            }
        }
        global::Godot.Collections.Array<double> maxAngle = [], finalAngle = [], maxTip = [], limit = [];
        for (int i = 0; i < _blades.Length; i++)
        {
            maxAngle.Add(highest[i] - lowest[i]);
            finalAngle.Add(system.DriveAngleRad(i) - park[i]);
            maxTip.Add(peakTip[i]);
            limit.Add(Math.Abs(_configuration.Blades[i].SweepAngleDeg) * Math.PI / 180d);
        }
        Apply(default);
        return new global::Godot.Collections.Dictionary
        {
            ["max_angle"] = maxAngle, ["final_angle"] = finalAngle, ["max_tip"] = maxTip, ["limit"] = limit,
            ["parked"] = system.IsParked
        };
    }
}
