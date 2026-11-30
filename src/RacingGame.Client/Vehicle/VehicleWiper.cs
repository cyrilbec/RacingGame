using Godot;
using RacingGame.Host;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Presentation;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Vehicle;

/// <summary>
/// Moves the windscreen wipers of the model (1 to 4 blades, <c>visual.wipers</c>). The physics session owns the motion
/// (<see cref="WiperSystem"/>: motor, linkage, lift, yaw); this class only reads the published, interpolated
/// <see cref="WiperPresentation"/> and turns each blade about its pivot. The `WiperPivot` marker of a blade gives the glass
/// frame (+Y normal to the glass, +Z along the parked arm, +X to the right) and the arm pivot; the blade node and the marker
/// share the same parent. The driven angle and the yaw both turn the arm about the glass normal; the lift opens it.
/// </summary>
internal sealed class VehicleWiper : IVehicleVisualExtension
{
    private sealed class Blade(Node3D node, Transform3D rest, Transform3D pivot, Basis glassToModel, Transform3D pivotInModel)
    {
        public readonly Transform3D PivotInModel = pivotInModel;
        public readonly Node3D Node = node;
        public readonly Transform3D Rest = rest;
        public readonly Transform3D Pivot = pivot;
        public readonly Transform3D PivotInverse = pivot.AffineInverse();
        public readonly Basis GlassToModel = glassToModel;
    }

    private readonly Blade[] _blades;
    private readonly float[] _displayAngles;
    private readonly VehicleWipersConfiguration _configuration;
    private readonly Node3D? _motorMarker;
    private readonly Node3D _model;

    private VehicleWiper(Node3D model, VehicleWipersConfiguration configuration, Blade[] blades, Node3D? motorMarker)
    {
        _model = model;
        _configuration = configuration;
        _blades = blades;
        _motorMarker = motorMarker;
        _displayAngles = new float[blades.Length];
    }

    public int BladeCount => _blades.Length;

    /// <summary>Displayed angle of each blade about the glass normal (rad), as last applied: what <see cref="RacingGame.Physics.Presentation.WindscreenWater"/> reads.</summary>
    internal ReadOnlySpan<float> DisplayAnglesRad => _displayAngles;

    /// <summary>Range swept by all the blades (rad): from the parked angle to the end of the sweep, widened over the blades.</summary>
    internal (float Min, float Max) SweepRangeRad()
    {
        float lo = float.MaxValue, hi = float.MinValue;
        foreach (VehicleWiperBladeConfiguration blade in _configuration.Blades)
        {
            float a = blade.RestAngleDeg * MathF.PI / 180f, b = (blade.RestAngleDeg + blade.SweepAngleDeg) * MathF.PI / 180f;
            lo = MathF.Min(lo, MathF.Min(a, b));
            hi = MathF.Max(hi, MathF.Max(a, b));
        }
        return (lo, hi);
    }

    /// <summary>Effective radius of the blade (m).</summary>
    internal float RadiusMeters(int blade) => _configuration.Blades[blade].RadiusMeters;

    /// <summary>Glass frame of the blade pivot in the model frame (+Y normal to the glass, +Z along the parked arm).</summary>
    internal Transform3D PivotInModel(int blade) => _blades[blade].PivotInModel;

    /// <summary>Null when <paramref name="configuration"/> is absent or a blade does not find its node and marker in the model.</summary>
    public static VehicleWiper? Create(Node3D model, VehicleWipersConfiguration? configuration)
    {
        if (configuration is null) return null;
        List<Blade> blades = [];
        foreach (VehicleWiperBladeConfiguration declared in configuration.Blades)
        {
            if (model.FindChild(declared.PivotMarker, true, false) is not Node3D marker ||
                model.GetNodeOrNull<Node3D>(declared.Node) is not { } node || node.GetParent() is not Node3D parent)
            {
                GD.PushWarning($"visual.wipers : balai '{declared.Node}' introuvable (nœud ou marqueur '{declared.PivotMarker}'), essuie-glaces désactivés.");
                return null;
            }
            Transform3D pivot = parent.GlobalTransform.AffineInverse() * marker.GlobalTransform;
            Basis glass = pivot.Basis.Orthonormalized();
            Transform3D inModel = model.GlobalTransform.AffineInverse() * marker.GlobalTransform;
            blades.Add(new Blade(node, node.Transform, new Transform3D(glass, pivot.Origin), glass,
                new Transform3D(inModel.Basis.Orthonormalized(), inModel.Origin)));
        }
        Node3D? motor = configuration.Motor.Marker is { } name ? model.FindChild(name, true, false) as Node3D : null;
        return new VehicleWiper(model, configuration, [.. blades], motor);
    }

    /// <summary>
    /// The specs of the physics, with the glass frame and the position of each blade and of the motor taken from the model.
    /// Body frame: ISO (X forward, Y left, Z up); model axes: X right, Y up, Z back.
    /// </summary>
    public WiperSpecs ResolveSpecs(Vector3 axleMidpointModel)
    {
        WiperSpecs specs = _configuration.ToSpecs();
        List<WiperBladeSpecs> resolved = [];
        // Columns are the images of the body axes X, Y, Z in the model axes.
        Basis bodyToModel = CoordinateConverter.IsoAxesInGodot;
        for (int i = 0; i < _blades.Length; i++)
        {
            Blade blade = _blades[i];
            // glass = glassToModelᵀ · model, and model = (-y, z, -x) of the body.
            Quaternion q = (blade.GlassToModel.Transposed() * bodyToModel).GetRotationQuaternion();
            resolved.Add(specs.Blades[i] with
            {
                GlassFromBody = new NQuaternion(q.X, q.Y, q.Z, q.W),
                PivotBodyMeters = CoordinateConverter.ToIsoPosition(blade.Pivot.Origin - axleMidpointModel)
            });
        }
        NVector3 motor = _motorMarker is not null
            ? CoordinateConverter.ToIsoPosition(_model.GlobalTransform.AffineInverse() * _motorMarker.GlobalPosition - axleMidpointModel)
            : resolved[0].PivotBodyMeters;
        return specs with { Blades = resolved, MotorBodyMeters = motor };
    }

    public void Reset() => Apply(default);

    void IVehicleVisualExtension.Present(in VehiclePresentContext context) =>
        ApplyView(in context.View.Wipers);

    internal void Apply(WiperPresentation wipers)
    {
        WipersView view = new() { BladeCount = wipers.BladeCount, YawRad = wipers.YawRad, DriveAnglesRad = wipers.DriveAnglesRad, LiftRad = wipers.LiftRad };
        ApplyView(in view);
    }

    private void ApplyView(in WipersView wipers)
    {
        for (int i = 0; i < _blades.Length; i++)
        {
            // The parked blade sits at its configured rest angle, so a sweep may be centred on the modelled pose.
            float rest = _configuration.Blades[i].RestAngleDeg * MathF.PI / 180f;
            float yaw = rest + (i < wipers.BladeCount ? wipers.YawRad[i] + wipers.DriveAnglesRad[i] : 0f);
            float lift = i < wipers.BladeCount ? wipers.LiftRad[i] : 0f;
            _displayAngles[i] = yaw;
            Blade blade = _blades[i];
            // Lift turns the tip toward +Y (negative rotation about +X for an arm along +Z), then the arm yaws.
            Basis motion = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, -lift);
            blade.Node.Transform = blade.Pivot * new Transform3D(motion, Vector3.Zero) * blade.PivotInverse * blade.Rest;
        }
    }

    // A point 0.8 m up the arm, in the blade's own frame: the tip, to measure the visible motion.
    private static Vector3 TipOffset(Blade blade) => (blade.Rest.AffineInverse() * blade.Pivot) * new Vector3(0f, 0f, 0.8f);

    /// <summary>Diagnostics: runs the passive dynamics of the first blade under constant glass-frame inputs, as if the vehicle had been driven so.</summary>
    public (float YawRad, float LiftRad, float TipDisplacementMeters) Force(Vector3 air, Vector3 specificForce, float seconds)
    {
        WiperDynamics dynamics = new(_configuration.ToSpecs().Dynamics);
        Blade blade = _blades[0];
        Apply(default);
        Vector3 before = blade.Node.Transform * TipOffset(blade);
        for (int i = 0; i < (int)(seconds * 120f); i++)
            dynamics.Step(1f / 120f, new NVector3(air.X, air.Y, air.Z), new NVector3(specificForce.X, specificForce.Y, specificForce.Z));
        Apply(new WiperPresentation(1, default, new(dynamics.YawRad, 0f, 0f, 0f), new(dynamics.LiftRad, 0f, 0f, 0f), WiperMotorState.Stopped));
        float tip = (blade.Node.Transform * TipOffset(blade) - before).Length();
        Apply(default);
        return (dynamics.YawRad, dynamics.LiftRad, tip);
    }

    /// <summary>
    /// Diagnostics: runs a <see cref="WiperSystem"/> built from the resolved specs at 400 Hz in the given mode for
    /// <paramref name="seconds"/> (with an optional one-shot sweep), then in Off for <paramref name="settleSeconds"/>, and reports, per blade, the range of driven
    /// angle covered (parked angle included), the final driven angle relative to the parked one and the largest displacement of its tip from the parked pose.
    /// The parked driven angle is not zero when <c>phaseDeg</c> parks the crank mid-stroke (the rest angle then brings the blade back to the modelled pose).
    /// </summary>
    public Godot.Collections.Dictionary Simulate(int mode, double seconds, bool sweepFirst, double settleSeconds)
    {
        WiperSystem system = new(ResolveSpecs(Vector3.Zero));
        Apply(system.Presentation());
        double[] park = [.. Enumerable.Range(0, _blades.Length).Select(i => (double)system.Blade(i).DriveAngleRad)];
        double[] lowest = [.. park], highest = [.. park];
        Vector3[] before = [.. _blades.Select(blade => blade.Node.Transform * TipOffset(blade))];
        double[] peakTip = new double[_blades.Length];
        NVector3 gravity = new(0f, 0f, 9.80665f);
        int steps = (int)((seconds + settleSeconds) * 400d), driven = (int)(seconds * 400d);
        for (int step = 0; step < steps; step++)
        {
            system.Step(1f / 400f, step < driven ? (WiperMode)mode : WiperMode.Off, sweepFirst && step == 0, NVector3.Zero, gravity);
            Apply(system.Presentation());
            for (int i = 0; i < _blades.Length; i++)
            {
                double angle = system.Blade(i).DriveAngleRad;
                lowest[i] = Math.Min(lowest[i], angle);
                highest[i] = Math.Max(highest[i], angle);
                peakTip[i] = Math.Max(peakTip[i], (_blades[i].Node.Transform * TipOffset(_blades[i]) - before[i]).Length());
            }
        }
        Godot.Collections.Array<double> maxAngle = [], finalAngle = [], maxTip = [], limit = [];
        for (int i = 0; i < _blades.Length; i++)
        {
            maxAngle.Add(highest[i] - lowest[i]);
            finalAngle.Add(system.Blade(i).DriveAngleRad - park[i]);
            maxTip.Add(peakTip[i]);
            limit.Add(Math.Abs(_configuration.Blades[i].SweepAngleDeg) * Math.PI / 180d);
        }
        Apply(default);
        return new Godot.Collections.Dictionary
        {
            ["max_angle"] = maxAngle, ["final_angle"] = finalAngle, ["max_tip"] = maxTip, ["limit"] = limit,
            ["parked"] = system.IsParked
        };
    }
}
