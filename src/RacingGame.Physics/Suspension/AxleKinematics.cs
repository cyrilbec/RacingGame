using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Suspension;

/// <summary>
/// Kinematic tables of one axle with what the solver derives from them at configuration: the static ride
/// height, which is the zero of the table travel, and the spring, damper and bar laws seen at the wheel by their lever ratios.
/// The wheel compression of the solver (0 at full droop, <see cref="AxleSuspensionSpecs.TravelMeters"/> at the stop) equals the
/// reference compression plus the table travel. Rates of the manifest are rates at the coil-over and at the bar link.
/// </summary>
internal sealed class AxleKinematics
{
    private const float TableStepMeters = 0.005f;

    public SuspensionKinematics Tables { get; }
    /// <summary>Static compression of the wheel (m, from full droop): the table travel is the compression minus this value.</summary>
    public float ReferenceCompressionMeters { get; }
    /// <summary>Spring, damper and stops at the coil-over: <c>TravelMeters</c> is the coil-over stroke from full droop to the stop.</summary>
    public AxleSuspensionSpecs CoilOver { get; }
    /// <summary>Coil-over length at full droop (m).</summary>
    public float DroopLengthMeters { get; }
    public float RackTravelPerSteeringRadian { get; }
    /// <summary>+1 when the rack of the manifest (towards +Y) steers the left wheel to the left, -1 otherwise: it follows from the
    /// side of the axle where the tie rod stands. The signed rack of <see cref="SampleWheel"/> is positive for a left turn.</summary>
    public float RackSign { get; }
    /// <summary>Rack stop (m, each side).</summary>
    public float RackLimitMeters => Tables.RackLimitMeters;
    /// <summary>Linked-axle laws (twist beam, rigid axle) or null for independent wheels.</summary>
    public LinkedAxle? Linked { get; }
    private readonly Vector3 _restWheelCenter;

    private AxleKinematics(SuspensionKinematics tables, float reference, AxleSuspensionSpecs coilOver, float droopLength, float rackPerRadian, LinkedAxle? linked)
    {
        Linked = linked;
        Tables = tables;
        ReferenceCompressionMeters = reference;
        CoilOver = coilOver;
        DroopLengthMeters = droopLength;
        RackTravelPerSteeringRadian = rackPerRadian;
        tables.Sample(0f, 0f, out KinematicPose rest);
        _restWheelCenter = rest.WheelCenter;
        RackSign = rest.RotationPerRack.Z < 0f ? -1f : 1f;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SuspensionKinematicsSpecs, object> RestRatios = new();

    /// <summary>Squared lever ratio of the coil-over at the rest pose (wheel rate = coil-over rate x this), from a three-node table; memoised per block.</summary>
    internal static float RestLeverRatioSquared(SuspensionKinematicsSpecs block, float wheelRadiusMeters)
    {
        if (RestRatios.TryGetValue(block, out object? known)) return (float)known;
        var tables = new SuspensionKinematics(block.ToGeometry(wheelRadiusMeters), new KinematicsGrid(0.005f, 0.005f, TableStepMeters));
        tables.Sample(0f, 0f, out KinematicPose rest);
        float ratio = rest.SpringRatio > 0.05f ? rest.SpringRatio * rest.SpringRatio : 1f;
        RestRatios.AddOrUpdate(block, ratio);
        return ratio;
    }

    /// <summary>Tables of the axle, or null without a <c>kinematics</c> block. Throws on a geometry the linkage cannot follow.</summary>
    public static AxleKinematics? Create(in VehicleSpecs specs, bool front)
    {
        AxleSuspensionSpecs suspension = specs.GetSuspension(front);
        if (suspension.Kinematics is not { } block) return null;
        float travel = suspension.TravelMeters;
        float margin = MathF.Min(0.5f, travel);
        var tables = new SuspensionKinematics(block.ToGeometry(specs.WheelRadius(front)),
            new KinematicsGrid(margin, margin, TableStepMeters, block.RackTravelLimitMeters, TableStepMeters));
        tables.Sample(0f, 0f, out KinematicPose rest);
        if (!(rest.SpringRatio > 0.05f))
            throw new InvalidOperationException("physics.suspension.*.kinematics : le combiné doit se raccourcir en compression (rapport de levier > 0,05).");

        float axleShare = front ? specs.FrontWeightDistribution : 1f - specs.FrontWeightDistribution;
        float unsprungWeight = (specs.GetUnsprungWheel(front)?.MassKg ?? 0f) * VehicleSpecs.Gravity;
        float load = MathF.Max(0f, specs.MassKg * VehicleSpecs.Gravity * axleShare * 0.5f - unsprungWeight);
        float low = 0f, high = travel;
        for (int i = 0; i < 20; i++)
        {
            float middle = (low + high) * 0.5f;
            AxleSuspensionSpecs coil = CoilSpec(tables, suspension, middle, out float droop);
            float force = rest.SpringRatio * coil.GetSpringForce(droop - Length(tables, 0f));
            if (suspension.HeaveSpring is { } heave) force += heave.WheelForce(middle, 0f);
            if (force < load) low = middle;
            else high = middle;
        }
        float reference = (low + high) * 0.5f;
        AxleSuspensionSpecs coilOver = CoilSpec(tables, suspension, reference, out float droopLength);
        return new AxleKinematics(tables, reference, coilOver, droopLength, block.RackTravelPerSteeringRadian,
            block.Linked is { } linked ? new LinkedAxle(linked) : null);
    }

    private static float Length(SuspensionKinematics tables, float travel)
    {
        tables.Sample(travel, 0f, out KinematicPose pose);
        return pose.SpringLengthMeters;
    }

    private static AxleSuspensionSpecs CoilSpec(SuspensionKinematics tables, AxleSuspensionSpecs suspension, float reference, out float droopLength)
    {
        droopLength = Length(tables, -reference);
        float stroke = droopLength - Length(tables, suspension.TravelMeters - reference);
        if (!(stroke > 1e-4f))
            throw new InvalidOperationException("physics.suspension.*.kinematics : le combiné ne se raccourcit pas sur le débattement de la suspension.");
        return suspension with { TravelMeters = stroke, Kinematics = null };
    }

    /// <summary>Pose of the wheel at a compression (m from full droop); the right side is the mirror of the left one.
    /// <paramref name="displacement"/> is the move of the wheel centre from its static position, in the chassis frame.
    /// <paramref name="rackMeters"/> is the rack travel, positive for a left turn (clamped to the stop); the per-rack rates of the pose
    /// are per metre of that signed rack, on both sides.</summary>
    public void SampleWheel(bool right, float compressionMeters, out KinematicPose pose, out Vector3 displacement, float rackMeters = 0f)
    {
        float rate = right ? -RackSign : RackSign;
        Tables.Sample(compressionMeters - ReferenceCompressionMeters, rate * rackMeters, out pose);
        displacement = pose.WheelCenter - _restWheelCenter;
        if (right)
        {
            pose = pose.Mirrored();
            displacement.Y = -displacement.Y;
        }
        pose.WheelCenterPerRack *= rate;
        pose.RotationPerRack *= rate;
        pose.ContactPerRack *= rate;
    }

    /// <summary>Force along the wheel travel (virtual work of the spring, the damper and the bar) at the pose, N. The damper acts with its
    /// full coefficient: the wheel's implicit step (<see cref="TravelTangent"/>) already puts it in the denominator, so the chassis and the
    /// wheel see the same force; the bar couples the two wheels by the travel of their links. The optional third spring takes the mean
    /// of the two wheel travels (and of their speeds, <paramref name="oppositeTravelSpeed"/>) and gives half of its axle force to each wheel.</summary>
    public float TravelForce(in KinematicPose pose, float compressionMeters, in KinematicPose opposite, float oppositeCompressionMeters,
        float travelSpeed, float oppositeTravelSpeed = 0f)
    {
        float ratio = pose.SpringRatio;
        float spring = CoilOver.GetSpringForce(DroopLengthMeters - pose.SpringLengthMeters);
        float damping = CoilOver.GetDamperCoefficient(ratio * travelSpeed) * ratio * ratio;
        float bar = CoilOver.AntiRollRateNPerMeter * pose.AntiRollRatio * (pose.AntiRollRatio * (compressionMeters - ReferenceCompressionMeters) -
            opposite.AntiRollRatio * (oppositeCompressionMeters - ReferenceCompressionMeters));
        float torsion = Linked is { } axle ? axle.TorsionForce(compressionMeters, oppositeCompressionMeters) : 0f;
        float force = ratio * spring + damping * travelSpeed + bar + torsion;
        if (CoilOver.HeaveSpring is { } heave)
            force += heave.WheelForce(0.5f * (compressionMeters + oppositeCompressionMeters), 0.5f * (travelSpeed + oppositeTravelSpeed));
        return force;
    }

    /// <summary>Tangent stiffness and damping along the wheel travel at the pose (mode nouveau, intégration implicite de la roue) : the
    /// spring and its bump stop, the bar on this wheel's link, and the damper, all reduced by the lever ratios. <paramref name="withoutDamper"/>
    /// leaves the coil-over damper out (the four-slope law is then solved exactly by the wheel step).</summary>
    public void TravelTangent(in KinematicPose pose, float travelSpeed, float meanCompressionMeters, out float stiffness, out float damping,
        bool withoutDamper = false)
    {
        float ratio = pose.SpringRatio;
        stiffness = ratio * ratio * CoilOver.GetSpringTangent(DroopLengthMeters - pose.SpringLengthMeters) +
            CoilOver.AntiRollRateNPerMeter * pose.AntiRollRatio * pose.AntiRollRatio + (Linked?.TorsionTangent ?? 0f);
        damping = withoutDamper ? 0f : CoilOver.GetDamperCoefficient(ratio * travelSpeed) * ratio * ratio;
        if (CoilOver.HeaveSpring is { } heave)
        {
            stiffness += heave.WheelStiffness(meanCompressionMeters);
            damping += heave.WheelDamping(meanCompressionMeters);
        }
    }

    /// <summary>Energy stored by the third spring of the axle for a mean wheel travel (J); nil without one.</summary>
    public double HeaveEnergy(float meanCompressionMeters) => CoilOver.HeaveSpring?.Energy(meanCompressionMeters) ?? 0.0;

    /// <summary>Energy stored by the spring and its bump stop for a coil-over compression (J), by integration of the force law.</summary>
    public double SpringEnergy(float coilCompressionMeters) => IntegrateSpring(CoilOver, coilCompressionMeters);

    internal static double IntegrateSpring(in AxleSuspensionSpecs spring, float compressionMeters)
    {
        const int steps = 64;
        double energy = 0, step = compressionMeters / steps;
        for (int i = 0; i < steps; i++) energy += spring.GetSpringForce((float)((i + .5) * step)) * step;
        return energy;
    }

    /// <summary>Spring force along the wheel travel at the pose, without damper or bar (static balance), N.</summary>
    public float SpringTravelForce(in KinematicPose pose) =>
        pose.SpringRatio * CoilOver.GetSpringForce(DroopLengthMeters - pose.SpringLengthMeters);

    /// <summary>Same, with the share of the third spring of one wheel when both wheels of the axle stand at <paramref name="compressionMeters"/>.</summary>
    public float SpringTravelForce(in KinematicPose pose, float compressionMeters) =>
        SpringTravelForce(in pose) + (CoilOver.HeaveSpring is { } heave ? heave.WheelForce(compressionMeters, 0f) : 0f);
}
