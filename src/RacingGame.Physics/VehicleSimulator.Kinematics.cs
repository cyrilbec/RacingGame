using System.Numerics;
using RacingGame.Physics.Components.Chassis;
using RacingGame.Physics.Components.Steering;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Suspension;

namespace RacingGame.Physics;

/// <summary>Wheels guided by a kinematic double wishbone: the hub follows the wheel path of the tables, the wheel takes
/// their orientation, and the forces reach the chassis through the virtual work of the linkage. An axle without
/// <c>kinematics</c> keeps the wheel sliding on the vertical axis of the chassis (see VehicleSimulator.Suspension.cs).</summary>
public sealed partial class VehicleSimulator
{
    private readonly AxleKinematics?[] _axleKinematics = new AxleKinematics?[2];
    private readonly KinematicWheel[] _kinematicWheels = new KinematicWheel[4];
    private bool _hasKinematics;
    // Acceleration of the chassis at the last step (world axes): the lateral inertia of a guided wheel along the slope of its path.
    private Vector3 _chassisAcceleration, _chassisAngularAcceleration;
    // Steering by the rack (front axle with kinematics and physics.steering): travel of the rack, positive for a left turn.
    private bool _rackSteering;
    private float _rackMeters;

    /// <summary>State of a guided wheel for the current step: pose, hub in the chassis frame, derivative of the hub path in world
    /// axes (the guide direction, nearly vertical, in metres of hub travel per metre of wheel travel).</summary>
    private struct KinematicWheel
    {
        public bool Active;
        public KinematicPose Pose;
        public Vector3 HubLocal, GuideWorld;
        /// <summary>Rates of the hub and of the upright per metre of rack in world axes (rack steering only).</summary>
        public Vector3 HubPerRack, RotationPerRack;
    }

    private AxleKinematics? KinematicsOf(int wheel) => _axleKinematics[wheel < 2 ? 0 : 1];

    private void ConfigureKinematics()
    {
        _axleKinematics[0] = AxleKinematics.Create(in _specs, true);
        _axleKinematics[1] = AxleKinematics.Create(in _specs, false);
        _hasKinematics = _axleKinematics[0] is not null || _axleKinematics[1] is not null;
        _rackSteering = _specs.Steering.HasValue && _axleKinematics[0] is { RackLimitMeters: > 0f, RackTravelPerSteeringRadian: > 0f };
        _rackMeters = 0f;
        for (int wheel = 0; wheel < _kinematicWheels.Length; wheel++)
            _kinematicWheels[wheel] = new KinematicWheel { Active = KinematicsOf(wheel) is not null };
    }

    /// <summary>Pose of every guided wheel at its current compression, and the hub in the chassis frame.</summary>
    private void UpdateKinematicPoses()
    {
        if (!_hasKinematics) return;
        if (_rackSteering)
        {
            AxleKinematics front = _axleKinematics[0]!;
            _rackMeters = Math.Clamp(_inputs.SteeringWheelAngleRad * front.RackTravelPerSteeringRadian, -front.RackLimitMeters, front.RackLimitMeters);
        }
        for (int wheel = 0; wheel < _kinematicWheels.Length; wheel++)
        {
            if (KinematicsOf(wheel) is not { } axle) continue;
            ref KinematicWheel kinematic = ref _kinematicWheels[wheel];
            bool racked = _rackSteering && wheel < 2;
            axle.SampleWheel((wheel & 1) != 0, _suspensionCompression[wheel], out kinematic.Pose, out Vector3 displacement, racked ? _rackMeters : 0f);
            if (racked)
            {
                kinematic.HubPerRack = Vector3.Transform(kinematic.Pose.WheelCenterPerRack, _orientation);
                kinematic.RotationPerRack = Vector3.Transform(kinematic.Pose.RotationPerRack, _orientation);
            }
            kinematic.HubLocal = _localWheelOffsets[wheel] + Vector3.UnitZ * axle.ReferenceCompressionMeters + displacement;
            kinematic.GuideWorld = Vector3.Transform(kinematic.Pose.WheelCenterPerTravel, _orientation);
        }
    }

    /// <summary>Spin axis of a guided wheel in the chassis frame, +Y signed on both sides like the other wheels.</summary>
    private static Vector3 KinematicAxle(in KinematicPose pose, int wheel) => (wheel & 1) == 0 ? pose.WheelAxis : -pose.WheelAxis;

    /// <summary>Axle and forward direction of the guided wheels, from their pose; the steering angle of an axle without steering
    /// geometry turns the front wheels about the vertical axis of the chassis.</summary>
    private void ApplyKinematicOrientation(Span<WheelSteering> steering, float steerSin, float steerCos)
    {
        for (int wheel = 0; wheel < steering.Length; wheel++)
        {
            if (!_kinematicWheels[wheel].Active) continue;
            if (_rackSteering && wheel < 2)
            {
                steering[wheel] = RackWheelSteering(wheel);
                continue;
            }
            Vector3 axle = KinematicAxle(in _kinematicWheels[wheel].Pose, wheel);
            if (wheel < 2) axle = new Vector3(axle.X * steerCos - axle.Y * steerSin, axle.X * steerSin + axle.Y * steerCos, axle.Z);
            Vector3 forward = Vector3.Normalize(Vector3.Cross(axle, Vector3.UnitZ));
            float side = (wheel & 1) == 0 ? 1f : -1f;
            steering[wheel] = new WheelSteering(Vector3.Transform(forward, _orientation), Vector3.Transform(axle, _orientation),
                Yaw: MathF.Atan2(-axle.X, axle.Y), Camber: MathF.Asin(Math.Clamp(-side * axle.Z, -1f, 1f)));
        }
    }

    /// <summary>Steering of a front wheel driven by the rack, from its pose. The upright turns about the instantaneous axis of its
    /// rate per metre of rack: that axis plays the pivot of the slope-based geometry (rolling and static twist, tread twist), and
    /// the column torque is the virtual work on the rack (<see cref="RackMoment"/>), so the wheel-per-column ratio is the rate of
    /// the upright times the rack travel per radian of the steering wheel. <c>PivotAngle</c> carries the rack travel (m).</summary>
    private WheelSteering RackWheelSteering(int wheel)
    {
        ref readonly KinematicWheel kinematic = ref _kinematicWheels[wheel];
        Vector3 axle = KinematicAxle(in kinematic.Pose, wheel);
        Vector3 forward = Vector3.Normalize(Vector3.Cross(axle, Vector3.UnitZ));
        float side = (wheel & 1) == 0 ? 1f : -1f;
        float rate = kinematic.RotationPerRack.Length();
        Vector3 pivotAxis = rate > 1e-6f ? kinematic.RotationPerRack / rate : Vector3.UnitZ;
        return new WheelSteering(Vector3.Transform(forward, _orientation), Vector3.Transform(axle, _orientation), pivotAxis,
            PivotAngle: _rackMeters, WheelPerColumn: rate * _axleKinematics[0]!.RackTravelPerSteeringRadian,
            TreadTwistDelta: rate * (_rackMeters - _previousPivotAngle[wheel]),
            Yaw: MathF.Atan2(-axle.X, axle.Y), Camber: MathF.Asin(Math.Clamp(-side * axle.Z, -1f, 1f)));
    }

    /// <summary>Moment on the pivot-equivalent axis of a rack-steered wheel (N.m): the virtual work of a ground force and a moment at
    /// the contact on the rack travel, divided by the rate of the upright. It plays the pivot moment of the slope-based geometry.</summary>
    private float RackMoment(int wheel, Vector3 contactArm, Vector3 force, Vector3 moment)
    {
        ref readonly KinematicWheel kinematic = ref _kinematicWheels[wheel];
        float rate = kinematic.RotationPerRack.Length();
        if (rate < 1e-6f) return 0f;
        float work = Vector3.Dot(force, kinematic.HubPerRack) +
            Vector3.Dot(Vector3.Cross(contactArm, force) + moment, kinematic.RotationPerRack);
        return work / rate;
    }

    /// <summary>Read-only copy of the pose of the four corners for the suspension hub drawing (chassis frame). No effect on the solver.</summary>
    private SuspensionHubSnapshot BuildSuspensionHub()
    {
        SuspensionHubSnapshot hub = new() { WheelRadiusMeters = _specs.WheelRadiusMeters, TireHalfWidthMeters = _specs.TireHalfWidthMeters };
        if (_rackSteering) hub.RackMeters = _rackMeters;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            bool front = wheel < 2, right = (wheel & 1) != 0;
            float travel = _specs.GetSuspension(front).TravelMeters;
            ref SuspensionHubWheel item = ref hub.Wheels[wheel];
            item.CompressionMeters = _suspensionCompression[wheel];
            item.RollCenterHeightMeters = float.NaN;
            item.Compression01 = travel > 0f ? Math.Clamp(_suspensionCompression[wheel] / travel, 0f, 1f) : 0f;
            if (_kinematicWheels[wheel].Active && KinematicsOf(wheel) is { } axle)
            {
                // The pose of the step was sampled before the compression moved: resample at the published compression so the hub and
                // the table agree (read-only, the solver state is untouched).
                axle.SampleWheel(right, _suspensionCompression[wheel], out KinematicPose pose, out Vector3 displacement, _rackSteering && front ? _rackMeters : 0f);
                Vector3 hubLocal = _localWheelOffsets[wheel] + Vector3.UnitZ * axle.ReferenceCompressionMeters + displacement;
                DoubleWishboneGeometry geometry = axle.Tables.Geometry;
                Vector3 shift = hubLocal - pose.WheelCenter;
                float rackRate = right ? -axle.RackSign : axle.RackSign;
                Vector3 tieInner = geometry.TieRodInner + new Vector3(0f, rackRate * (_rackSteering && front ? _rackMeters : 0f), 0f);
                item.Guided = true;
                item.RollCenterHeightMeters = pose.TryRollCenterHeight(out float rollCenter) ? rollCenter + shift.Z : float.NaN;
                item.WheelCenter = hubLocal;
                item.Contact = pose.Contact + shift;
                item.WheelAxis = pose.WheelAxis;
                item.UpperOuter = pose.UpperBallJoint + shift;
                item.LowerOuter = pose.LowerBallJoint + shift;
                item.TieRodOuter = pose.TieRodOuter + shift;
                item.SpringOuter = pose.SpringOuter + shift;
                item.UpperInner0 = Anchor(geometry.UpperInner0, right, shift);
                item.UpperInner1 = Anchor(geometry.UpperInner1, right, shift);
                item.LowerInner0 = Anchor(geometry.LowerInner0, right, shift);
                item.LowerInner1 = Anchor(geometry.LowerInner1, right, shift);
                item.TieRodInner = Anchor(tieInner, right, shift);
                item.SpringInner = Anchor(geometry.SpringInner, right, shift);
                item.SteeringRad = MathF.Atan2(-pose.WheelAxis.X * (right ? -1f : 1f), MathF.Abs(pose.WheelAxis.Y));
                if (front && !_rackSteering)
                {
                    float yaw = FrontYaw(right), sin = MathF.Sin(yaw), cos = MathF.Cos(yaw);
                    item.SteeringRad += yaw;
                    item.WheelAxis = new Vector3(item.WheelAxis.X * cos - item.WheelAxis.Y * sin, item.WheelAxis.X * sin + item.WheelAxis.Y * cos, item.WheelAxis.Z);
                }
            }
            else
            {
                Vector3 center = _localWheelOffsets[wheel] + Vector3.UnitZ * _suspensionCompression[wheel];
                item.WheelCenter = center;
                item.Contact = center - Vector3.UnitZ * _specs.WheelRadius(front);
                item.SpringInner = _localWheelOffsets[wheel] + Vector3.UnitZ * (travel + 0.6f * _specs.WheelRadius(front));
                item.SpringOuter = center;
                float yaw = front ? FrontYaw(right) : 0f;
                item.SteeringRad = yaw;
                float side = right ? -1f : 1f;
                item.WheelAxis = new Vector3(-side * MathF.Sin(yaw), side * MathF.Cos(yaw), 0f);
            }
        }
        return hub;
    }

    private static Vector3 Anchor(Vector3 left, bool right, Vector3 shift) => new Vector3(left.X, right ? -left.Y : left.Y, left.Z) + shift;

    /// <summary>Yaw of a front wheel as published by the steering geometry, else the central steering angle.</summary>
    private float FrontYaw(bool right) => _wheelSteeringAngles is { } angles ? (right ? angles.Y : angles.X)
        : _inputs.SteeringWheelAngleRad / MathF.Max(_specs.SteeringRatio, 1e-3f);

    /// <summary>Static compression of a guided wheel: balance of the tyre, the spring and the weight along the hub path.</summary>
    private float SeedKinematicWheel(int wheel, AxleKinematics axle, UnsprungWheelSpecs unsprung, float travelMeters)
    {
        float low = 0f, high = travelMeters;
        for (int i = 0; i < 16; i++)
        {
            float middle = (low + high) * 0.5f;
            axle.SampleWheel((wheel & 1) != 0, middle, out KinematicPose pose, out Vector3 displacement);
            Vector3 hub = _position + Vector3.Transform(_localWheelOffsets[wheel] + Vector3.UnitZ * axle.ReferenceCompressionMeters + displacement, _orientation);
            Vector3 chassisAxle = KinematicAxle(in pose, wheel);
            Vector3 forward = Vector3.Transform(Vector3.Normalize(Vector3.Cross(chassisAxle, Vector3.UnitZ)), _orientation);
            float deflection = SampleTireSupport(wheel, hub, Vector3.Transform(chassisAxle, _orientation), forward, [], out Vector3 normal, out _);
            Vector3 guide = Vector3.Transform(pose.WheelCenterPerTravel, _orientation);
            float tireForce = _radialRate[wheel] * MathF.Max(0f, deflection);
            float supported = axle.SpringTravelForce(in pose, middle) + unsprung.MassKg * Gravity * guide.Z;
            if (tireForce * Vector3.Dot(normal, guide) > supported) low = middle;
            else high = middle;
        }
        return (low + high) * 0.5f;
    }

    private float ComputeKinematicSuspensionForce(int wheel, AxleKinematics axle, float compressionSpeed, float dt)
    {
        int opposite = wheel ^ 1;
        return SuspensionForceModel.GuidedForce(axle, in _kinematicWheels[wheel].Pose, _suspensionCompression[wheel], in _kinematicWheels[opposite].Pose,
            _suspensionCompression[opposite], compressionSpeed, _wheelCompressionSpeeds[opposite]);
    }

    /// <summary>Forces of a guided wheel on the chassis. The wheel is a particle on the hub path; the linkage and the upright are
    /// massless, so the force on the chassis is the force of the ground and of the weight minus the inertia of the wheel. The
    /// motion along the path follows from the virtual work of those forces and of the suspension (the same equation as the
    /// vertical guide when the path is vertical). The lateral force of the wheel accelerating along the slope of its path
    /// (<c>m D ẗ</c>) and the curvature of the path are neglected.</summary>
    private void TransferKinematicWheelForces(int wheel, in WheelContact contact, Vector3 up, Vector3 groundForce, Vector3 tireMoment,
        float suspensionForce, float dt, ref Vector3 totalForce, ref Vector3 totalMoment)
    {
        ref readonly KinematicWheel kinematic = ref _kinematicWheels[wheel];
        float mass = _specs.GetUnsprungWheel(wheel < 2)!.Value.MassKg;
        Vector3 gravity = new(0f, 0f, -Gravity * mass);
        Vector3 guide = kinematic.GuideWorld;
        Vector3 uprightRate = Vector3.Transform(kinematic.Pose.RotationPerTravel, _orientation);
        Vector3 applied = groundForce + gravity;
        // m * (acceleration along the path): virtual work per metre of travel of the ground force and moment, the weight, the suspension.
        float work = Vector3.Dot(applied, guide) + Vector3.Dot(Vector3.Cross(contact.ContactArm, groundForce) + tireMoment, uprightRate) - suspensionForce;
        Vector3 axisRate = Vector3.Cross(_angularVelocity, guide);
        float pathRate = work / mass + Vector3.Dot(contact.HubVelocity, axisRate);
        float damperCorrection = 0f;
        if (RigidAxleOf(wheel) is { } rigidAxle) StepRigidAxleWheel(wheel, rigidAxle, in contact, guide, pathRate * mass, dt);
        else _wheelAxialSpeeds[wheel] += ImplicitWheelSpeedChange(wheel, in contact, guide, pathRate * mass, mass, dt, out damperCorrection);

        Vector3 rotationalAcceleration = Vector3.Cross(_angularVelocity, Vector3.Cross(_angularVelocity, contact.HubOffset));
        Vector3 guideAcceleration = rotationalAcceleration + 2f * contact.CompressionSpeed * axisRate;
        // The path is tilted from the chassis axis: the lateral acceleration of the wheel, that of the chassis at the last step
        // included, takes part in the equation along the path and so in the vertical force on the chassis.
        Vector3 wheelAcceleration = _chassisAcceleration + Vector3.Cross(_chassisAngularAcceleration, contact.HubOffset) + guideAcceleration;
        Vector3 lateralGuide = guide - up * Vector3.Dot(guide, up);
        float lateralInertia = mass * Vector3.Dot(lateralGuide, wheelAcceleration - up * Vector3.Dot(wheelAcceleration, up));
        // The damper force of the end of the step (see ImplicitWheelSpeedChange) replaces that of the start: the chassis gets what the wheel lost.
        float axial = Vector3.Dot(applied, up) - (work - damperCorrection - lateralInertia) / Vector3.Dot(guide, up);
        Vector3 inertiaForce = -mass * (guideAcceleration - up * Vector3.Dot(guideAcceleration, up));
        Vector3 transverseGround = groundForce - up * Vector3.Dot(groundForce, up);
        Vector3 transverseAtHub = gravity - up * Vector3.Dot(gravity, up) + inertiaForce;
        Vector3 onChassis = up * axial + transverseGround + transverseAtHub;
        totalForce += onChassis;
        totalMoment += Vector3.Cross(contact.HubOffset, onChassis) + Vector3.Cross(contact.ContactArm, groundForce);
    }

    /// <summary>Stops of a guided wheel: impulse along the hub path, equal and opposite on the chassis.</summary>
    private void LimitKinematicTravel(int wheel, in WheelContact contact, Quaternion inverseOrientation, float dt)
    {
        float mass = _specs.GetUnsprungWheel(wheel < 2)!.Value.MassKg;
        Vector3 offset = contact.HubOffset;
        Vector3 guide = _kinematicWheels[wheel].GuideWorld;
        float guideLength = guide.Length();
        Vector3 direction = guide / guideLength;
        float compression = _suspensionCompression[wheel];
        float travel = _specs.GetSuspension(wheel < 2).TravelMeters;
        float speed = (_wheelAxialSpeeds[wheel] - Vector3.Dot(FrameVelocityAt(wheel, offset), guide)) / (guideLength * guideLength);
        float bounded = Math.Clamp(speed, -compression / dt, (travel - compression) / dt);
        if (speed != bounded)
        {
            // Rigid axle: the effective inverse mass of the wheel is the diagonal of the inverse axle mass matrix and the impulse
            // also moves the other wheel of the axle through its off-diagonal term.
            LinkedAxle? rigidAxle = RigidAxleOf(wheel);
            (float inverseWheelMass, float inverseCoupling) = rigidAxle?.InverseMass() ?? (1f / mass, 0f);
            float impulse = (bounded - speed) * guideLength / (inverseWheelMass + GetInverseContactMass(offset, direction, inverseOrientation));
            _wheelAxialSpeeds[wheel] += impulse * guideLength * inverseWheelMass;
            if (rigidAxle is not null)
                _wheelAxialSpeeds[wheel ^ 1] += impulse * guideLength * inverseCoupling * _kinematicWheels[wheel ^ 1].GuideWorld.LengthSquared();
            ApplyBodyImpulse(offset, -direction * impulse, inverseOrientation);
        }
        _suspensionCompression[wheel] = Math.Clamp(compression + bounded * dt, 0f, travel);
        AdvanceDamperFriction(wheel, _suspensionCompression[wheel] - compression);
    }

    /// <summary>Mechanical energy of the sprung body, the wheels, the springs, the bars and the tyres (J), relative to the ground
    /// plane; the free-oscillation scenario checks that it is conserved without dampers.</summary>
    internal double MechanicalEnergyJoules()
    {
        UpdateKinematicPoses();
        Vector3 up = Vector3.Transform(Vector3.UnitZ, _orientation);
        Vector3 localSpin = Vector3.Transform(_angularVelocity, Quaternion.Conjugate(_orientation));
        double energy = .5 * _chassis.MassKg * _velocity.LengthSquared() + .5 * Vector3.Dot(localSpin, _chassis.Inertia.Apply(localSpin)) +
            _chassis.MassKg * Gravity * _position.Z;
        Span<float> rates = stackalloc float[4];
        for (int wheel = 0; wheel < 4; wheel++)
        {
            bool front = wheel < 2;
            UnsprungWheelSpecs unsprung = _specs.GetUnsprungWheel(front)!.Value;
            AxleSuspensionSpecs suspension = _specs.GetSuspension(front);
            AxleKinematics? axle = KinematicsOf(wheel);
            float compression = _suspensionCompression[wheel], opposite = _suspensionCompression[wheel ^ 1];
            Vector3 offset, guide = up;
            double spring, bar;
            if (axle is null)
            {
                offset = Vector3.Transform(TorsionOffset(wheel, _localWheelOffsets[wheel] + Vector3.UnitZ * compression), _orientation);
                spring = AxleKinematics.IntegrateSpring(in suspension, compression);
                bar = .25 * suspension.AntiRollRateNPerMeter * (compression - opposite) * (compression - opposite);
            }
            else
            {
                offset = Vector3.Transform(TorsionOffset(wheel, _kinematicWheels[wheel].HubLocal), _orientation);
                guide = _kinematicWheels[wheel].GuideWorld;
                ref readonly KinematicPose pose = ref _kinematicWheels[wheel].Pose;
                spring = axle.SpringEnergy(axle.DroopLengthMeters - pose.SpringLengthMeters) +
                    .5 * axle.HeaveEnergy(.5f * (compression + opposite));
                double link = pose.AntiRollRatio * (compression - axle.ReferenceCompressionMeters) -
                    _kinematicWheels[wheel ^ 1].Pose.AntiRollRatio * (opposite - axle.ReferenceCompressionMeters);
                bar = .25 * axle.CoilOver.AntiRollRateNPerMeter * link * link + (axle.Linked is { } linked ? .5 * linked.TorsionEnergy(compression, opposite) : 0.0);
            }
            Vector3 rigid = FrameVelocityAt(wheel, offset);
            float rate = (_wheelAxialSpeeds[wheel] - Vector3.Dot(rigid, guide)) / guide.LengthSquared();
            Vector3 velocity = rigid + guide * rate;
            // Flat ground at z = 0: the tyre is compressed by what the hub lacks of the wheel radius.
            float deflection = MathF.Max(0f, _specs.WheelRadius(front) - (_position.Z + offset.Z));
            if (axle?.Linked is { Specs.Kind: LinkedAxleKind.Rigid } rigidAxle)
            {
                // The axle moves as a rigid body along the paths: its 2×2 mass matrix acts on the absolute hub speeds along the guides
                // (the axial speeds) instead of the two wheel masses; add the difference to the particle energy of the wheels.
                rates[wheel] = _wheelAxialSpeeds[wheel];
                if ((wheel & 1) == 1)
                {
                    (float a, float b) = rigidAxle.Mass();
                    double left = rates[wheel - 1], right = rates[wheel];
                    double gsLeft = _kinematicWheels[wheel - 1].GuideWorld.LengthSquared(), gsRight = guide.LengthSquared();
                    energy += .5 * (a * (left * left + right * right) + 2 * b * left * right) -
                        .5 * unsprung.MassKg * (left * left / gsLeft + right * right / gsRight);
                }
            }
            energy += .5 * unsprung.MassKg * velocity.LengthSquared() + unsprung.MassKg * Gravity * (_position.Z + offset.Z) +
                spring + bar + .5 * _radialRate[wheel] * deflection * deflection;
        }
        return energy + TorsionEnergyJoules();
    }
}
