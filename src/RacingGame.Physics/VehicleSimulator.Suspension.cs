using System.Numerics;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Chassis;
using RacingGame.Physics.Components.Steering;
using RacingGame.Physics.Suspension;
using RacingGame.Physics.Track;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private readonly float[] _wheelAxialSpeeds = new float[4];
    /// <summary>Compression speed of each wheel at the start of the step (sampled before any force): the opposite speed of an axle with a third spring.</summary>
    private readonly float[] _wheelCompressionSpeeds = new float[4];
    private SprungChassis _chassis;
    private BodyResponseData _bodyResponse;

    private readonly record struct WheelContact(Vector3 BaseOffset, Vector3 HubOffset, Vector3 HubVelocity,
        Vector3 Normal, Vector3 ContactArm, float TreadWeight, float CompressionSpeed, float TireDeflection, float NormalLoad,
        float CenterShift = 0f, float TireTangentScale = 1f);
    // CenterShift : décalage latéral (m, + à gauche) du centre de poussée de la charge verticale, par les hauteurs de sol par bande (SampleRibGround) ; il donne
    // le moment de renversement de la roue. TireTangentScale : part de bandes qui touchent, facteur de la raideur radiale tangente. 0 et 1 : sol plan, ancien calcul.

    private readonly float[] _radialRate = new float[4];

    /// <summary>Raideur radiale par roue : nominale modulée par la pression (contrat-pression).</summary>
    private void UpdateRadialRates()
    {
        for (int wheel = 0; wheel < 4; wheel++)
        {
            bool front = wheel < 2;
            float nominal = _specs.GetUnsprungWheel(front) is { } unsprung ? unsprung.TireRateNPerMeter : 0f;
            PhysicsModelAxleSpecs axle = front ? _specs.PhysicsModel!.Front : _specs.PhysicsModel!.Rear;
            _radialRate[wheel] = (float)TirePressureLaw.RadialStiffness(nominal, PressureRatioOf(wheel), axle.PressureRadialStiffnessFactor);
        }
    }

    /// <summary>Pression relative <c>dp</c> de la roue.</summary>
    private float PressureRatioOf(int wheel) =>
        (float)TirePressureLaw.PressureRatio(_tireSpatial.PressureBar(wheel), _specs.GetTireModel(wheel < 2).NominalPressureBar);

    private void SeedSuspension()
    {
        if (_track is null) return;
        UpdateRadialRates();
        Vector3 forward = Vector3.Transform(Vector3.UnitX, _orientation);
        Vector3 axis = Vector3.Transform(Vector3.UnitY, _orientation);
        Vector3 up = Vector3.Transform(Vector3.UnitZ, _orientation);
        for (int wheel = 0; wheel < 4; wheel++)
        {
            bool front = wheel < 2;
            AxleSuspensionSpecs suspension = _specs.GetSuspension(front);
            if (KinematicsOf(wheel) is { } guided && _specs.GetUnsprungWheel(front) is { } guidedWheel)
            {
                _suspensionCompression[wheel] = SeedKinematicWheel(wheel, guided, guidedWheel, suspension.TravelMeters);
                continue;
            }
            Vector3 hub = _position + Vector3.Transform(_localWheelOffsets[wheel], _orientation);
            WheelSteering geometry = front && _specs.Steering.HasValue
                ? FrontWheelSteering(wheel, 0f, 1f, _steeringReferenceCompression)
                : new WheelSteering(forward, axis);
            float deflectionAtDroop = SampleTireSupport(wheel, hub, geometry.Axle, geometry.Forward, [], out Vector3 normal, out _);
            if (deflectionAtDroop <= 0f) continue;
            if (_specs.GetUnsprungWheel(front) is not { } unsprung)
            {
                _suspensionCompression[wheel] = Math.Clamp(deflectionAtDroop, 0f, suspension.TravelMeters);
                continue;
            }

            float normalProjection = Vector3.Dot(up, normal);
            if (normalProjection <= 0f) continue;
            float low = 0f;
            float high = suspension.TravelMeters;
            for (int i = 0; i < 16; i++)
            {
                float middle = (low + high) * 0.5f;
                float tireForce = _radialRate[wheel] * (deflectionAtDroop - middle * normalProjection);
                float supportedWeight = suspension.GetSpringForce(middle) + unsprung.MassKg * Gravity * up.Z;
                if (tireForce * normalProjection > supportedWeight) low = middle;
                else high = middle;
            }
            _suspensionCompression[wheel] = (low + high) * 0.5f;
        }
    }

    private WheelContact SampleWheel(int wheel, Vector3 up, Vector3 axis, Vector3 wheelForward, float dt, Span<TireSurface> patch)
    {
        bool front = wheel < 2;
        Vector3 baseOffset = Vector3.Transform(_torsion is null ? _localWheelOffsets[wheel] : TorsionOffset(wheel, _localWheelOffsets[wheel]), _orientation);
        Vector3 setback = MountSetbackOffset(wheel);
        baseOffset += setback;
        Vector3 hubOffset = baseOffset;
        float compression = _suspensionCompression[wheel];
        UnsprungWheelSpecs? unsprung = _specs.GetUnsprungWheel(front);
        bool guided = _hasKinematics && _kinematicWheels[wheel].Active;
        if (guided) hubOffset = Vector3.Transform(_torsion is null ? _kinematicWheels[wheel].HubLocal : TorsionOffset(wheel, _kinematicWheels[wheel].HubLocal), _orientation) + setback;
        else if (unsprung.HasValue) hubOffset += up * compression;
        Vector3 hub = _position + hubOffset;
        float deflection = SampleTireSupport(wheel, hub, axis, wheelForward, patch, out Vector3 normal, out TireSupport support);
        // Road roughness is a height profile added to the tyre deflection: it goes through the tyre and the suspension like a bump.
        if (deflection > 0f) deflection += RoadProfileHeight(wheel, patch, hub);
        deflection = MathF.Max(0f, deflection - _sinkageMeters[wheel]);
        Vector3 hubVelocity = FrameVelocityAt(wheel, hubOffset);
        if (unsprung is not { } settings)
        {
            float nextCompression = Math.Clamp(deflection, 0f, _specs.GetSuspension(front).TravelMeters);
            _suspensionCompression[wheel] = nextCompression;
            // The legacy spring compression is inferred from the overlap at full droop.
            // Keep the lever arm at the contact instead of moving it with the visual hub.
            return new WheelContact(baseOffset, hubOffset, hubVelocity, normal, support.Arm + normal * nextCompression,
                support.TreadWeight, (nextCompression - compression) / dt, 0f, 0f);
        }

        float compressionSpeed;
        if (guided)
        {
            Vector3 guide = _kinematicWheels[wheel].GuideWorld;
            compressionSpeed = (_wheelAxialSpeeds[wheel] - Vector3.Dot(hubVelocity, guide)) / guide.LengthSquared();
            hubVelocity += guide * compressionSpeed;
        }
        else
        {
            compressionSpeed = _wheelAxialSpeeds[wheel] - Vector3.Dot(hubVelocity, up);
            hubVelocity += up * compressionSpeed;
        }
        _flatSpotDeficit[wheel] = 0f;
        TireModelSettings tireSettings = _specs.GetTireModel(front);
        if (deflection > 0f && tireSettings.FlatSpotDepthMmPerMJ > 0f)
        {
            // The flat spot under the patch (interval swept by the previous step) lowers the tyre deflection.
            // Dynamic unsprung wheel only: the legacy branch above keeps its spring-only contact unchanged.
            float spinTo = -_wheelSpinAngle[wheel], spinFrom = spinTo + _wheelSpinDelta[wheel];
            float deficit = _tireFlatSpot.MeanDeficitMeters(wheel, spinFrom, spinTo, _specs.ContactPatchHalfLengthMeters / _specs.WheelRadius(front));
            _flatSpotDeficit[wheel] = deficit;
            deflection = MathF.Max(0f, deflection - deficit);
        }
        float armCompression = MathF.Min(deflection, -.5f * Vector3.Dot(support.Arm, normal));
        Vector3 contactArm = support.Arm + normal * armCompression;
        Vector3 contactVelocity = hubVelocity + Vector3.Cross(_angularVelocity, contactArm);
        float normalLoad = deflection > 0f
            ? MathF.Max(0f, _radialRate[wheel] * deflection -
                settings.TireDampingNsPerMeter * Vector3.Dot(contactVelocity, normal))
            : 0f;
        return new WheelContact(baseOffset, hubOffset, hubVelocity, normal, contactArm,
            support.TreadWeight, compressionSpeed, deflection, normalLoad,
            _ribGround.Count[wheel] > 0 ? _ribGround.Shift[wheel] * support.TreadWeight : 0f,
            _ribGround.Count[wheel] > 0 ? _ribGround.Touch[wheel] : 1f);
    }

    private float ComputeSuspensionForce(int wheel, float compressionSpeed, float dt)
    {
        float compression = _suspensionCompression[wheel];
        bool front = wheel < 2;
        UnsprungWheelSpecs? settings = _specs.GetUnsprungWheel(front);
        float friction = DamperFrictionTravelForce(wheel);
        if (_hasKinematics && KinematicsOf(wheel) is { } guided)
        {
            float guidedForce = ComputeKinematicSuspensionForce(wheel, guided, compressionSpeed, dt);
            return friction == 0f ? guidedForce : guidedForce + friction;
        }
        if (!settings.HasValue && compression <= 0f) return 0f;
        AxleSuspensionSpecs suspension = _specs.GetSuspension(front);
        float classic = SuspensionForceModel.ClassicForce(in suspension, settings.HasValue, compression, _suspensionCompression[wheel ^ 1],
            compressionSpeed);
        return friction == 0f ? classic : classic + friction;
    }

    private void TransferWheelForces(int wheel, in WheelContact contact, Vector3 up, Vector3 groundForce,
        Vector3 contactOffset, float suspensionForce, float dt, ref Vector3 totalForce, ref Vector3 totalMoment, Vector3 tireMoment = default)
    {
        if (_specs.GetUnsprungWheel(wheel < 2) is not { } unsprung)
        {
            totalForce += groundForce;
            totalMoment += Vector3.Cross(contactOffset, groundForce);
            return;
        }
        if (_hasKinematics && _kinematicWheels[wheel].Active)
        {
            TransferKinematicWheelForces(wheel, in contact, up, groundForce, tireMoment, suspensionForce, dt, ref totalForce, ref totalMoment);
            return;
        }

        Vector3 gravity = new(0f, 0f, -Gravity * unsprung.MassKg);
        float groundAxial = Vector3.Dot(groundForce, up);
        float gravityAxial = Vector3.Dot(gravity, up);
        Vector3 axisRate = Vector3.Cross(_angularVelocity, up);
        float axialAcceleration = (groundAxial + gravityAxial - suspensionForce) / unsprung.MassKg;
        float axialRate = axialAcceleration + Vector3.Dot(contact.HubVelocity, axisRate);
        _wheelAxialSpeeds[wheel] += ImplicitWheelSpeedChange(wheel, in contact, up, axialRate * unsprung.MassKg, unsprung.MassKg, dt,
            out float damperCorrection);

        Vector3 rotationalAcceleration = Vector3.Cross(_angularVelocity, Vector3.Cross(_angularVelocity, contact.HubOffset));
        Vector3 guideAcceleration = rotationalAcceleration + 2f * contact.CompressionSpeed * axisRate;
        Vector3 inertiaForce = -unsprung.MassKg * (guideAcceleration - up * Vector3.Dot(guideAcceleration, up));
        Vector3 transverseGround = groundForce - up * groundAxial;
        Vector3 transverseAtHub = gravity - up * gravityAxial + inertiaForce;
        Vector3 spring = up * (suspensionForce + damperCorrection);
        totalForce += spring + transverseGround + transverseAtHub;
        // The wheel can translate along the strut, but its offset ground force can still twist the guide.
        totalMoment += Vector3.Cross(contact.BaseOffset, spring) + Vector3.Cross(contactOffset, transverseGround) +
            Vector3.Cross(contact.ContactArm, up * groundAxial) +
            Vector3.Cross(contact.HubOffset, transverseAtHub);
    }

    /// <summary>
    /// Mode nouveau (C3, étape 9) : variation de la vitesse de la roue le long de son guide en Euler linéairement implicite. L'effort
    /// généralisé vient du début du pas ; la tangente réunit le pneu (en contact seulement), le ressort, sa butée, la barre et l'amortisseur.
    /// </summary>
    private float ImplicitWheelSpeedChange(int wheel, in WheelContact contact, Vector3 guide, float generalizedForce, float mass, float dt,
        out float damperCorrection)
    {
        damperCorrection = 0f;
        float guideSquared = guide.LengthSquared();
        // Roue en butée de détente que l'effort pousse encore vers l'extérieur : la butée (IntegrateSuspensionTravel) annulera toute la
        // vitesse relative et transmet à la caisse l'impulsion égale et opposée. Le terme implicite d'amortissement et de raideur,
        // calculé comme si la roue allait se déplacer, retrancherait à la roue une part de son poids sans réaction sur la caisse
        // (en chute libre, un tiers du poids des roues disparaissait) : pas explicite, la butée porte l'effort entier.
        if (_suspensionCompression[wheel] <= 0f && generalizedForce < 0f)
            return dt * generalizedForce / mass;
        if (KneeDamperOf(wheel, out HydraulicDamperSpecs knee, out float ratio))
        {
            // Four-slope law: exact solution of the damper over the step (the secant coefficient of the start of the step is wrong across a
            // knee or a change of sign), and the chassis receives the damper force the wheel actually got (equal and opposite impulses).
            WheelTangent(wheel, in contact, guide, out float kneeStiffness, out float kneeDamping, withoutDamper: true);
            float speed = contact.CompressionSpeed;
            float frictionRate = DamperFrictionTangent(wheel, speed);
            float now = ratio * knee.KneeForce(ratio * speed);
            double change = VerticalDynamics.ImplicitKneeSpeedChange(in knee, ratio, mass * guideSquared, generalizedForce + now, speed,
                kneeDamping, kneeStiffness + frictionRate, dt, out double end);
            damperCorrection = (float)end - now + (frictionRate == 0f ? 0f : frictionRate * dt * (speed + (float)change));
            return guideSquared * (float)change;
        }
        WheelTangent(wheel, in contact, guide, out float stiffness, out float damping);
        float rate = DamperFrictionTangent(wheel, contact.CompressionSpeed);
        double delta = VerticalDynamics.ImplicitSpeedChange(mass * guideSquared, generalizedForce, contact.CompressionSpeed,
            damping, stiffness + rate, dt);
        if (rate != 0f) damperCorrection = rate * dt * (contact.CompressionSpeed + (float)delta);
        return guideSquared * (float)delta;
    }

    /// <summary>Damper of the wheel when it follows the four-slope law, with its lever ratio (1 without kinematics).</summary>
    private bool KneeDamperOf(int wheel, out HydraulicDamperSpecs damper, out float ratio)
    {
        AxleSuspensionSpecs coil;
        if (_hasKinematics && KinematicsOf(wheel) is { } axle) { coil = axle.CoilOver; ratio = _kinematicWheels[wheel].Pose.SpringRatio; }
        else { coil = _specs.GetSuspension(wheel < 2); ratio = 1f; }
        damper = coil.HydraulicDampers;
        return coil.UsesKneeLaw && ratio > 1e-3f;
    }

    /// <summary>Tangent stiffness and damping of a wheel along its path (suspension, bar, torsion and tyre in contact).</summary>
    private void WheelTangent(int wheel, in WheelContact contact, Vector3 guide, out float stiffness, out float damping, bool withoutDamper = false)
    {
        if (_hasKinematics && KinematicsOf(wheel) is { } axle)
            axle.TravelTangent(in _kinematicWheels[wheel].Pose, contact.CompressionSpeed,
                .5f * (_suspensionCompression[wheel] + _suspensionCompression[wheel ^ 1]), out stiffness, out damping, withoutDamper);
        else
        {
            AxleSuspensionSpecs suspension = _specs.GetSuspension(wheel < 2);
            stiffness = suspension.GetSpringTangent(_suspensionCompression[wheel]) + suspension.AntiRollRateNPerMeter;
            damping = withoutDamper ? 0f : suspension.GetDamperCoefficient(contact.CompressionSpeed);
        }
        if (contact.TireDeflection > 0f && contact.NormalLoad > 0f)
        {
            float alongNormal = Vector3.Dot(contact.Normal, guide);
            UnsprungWheelSpecs tire = _specs.GetUnsprungWheel(wheel < 2)!.Value;
            stiffness += _radialRate[wheel] * contact.TireTangentScale * alongNormal * alongNormal;
            damping += tire.TireDampingNsPerMeter * alongNormal * alongNormal;
        }
    }

    /// <summary>Rigid axle (mass and roll inertia) the wheel belongs to, or null (independent wheel, twist beam).</summary>
    private LinkedAxle? RigidAxleOf(int wheel) =>
        _hasKinematics && KinematicsOf(wheel)?.Linked is { Specs.Kind: LinkedAxleKind.Rigid } linked ? linked : null;

    private readonly float[] _rigidForce = new float[4], _rigidStiffness = new float[4], _rigidDamping = new float[4], _rigidSpeed = new float[4];

    /// <summary>
    /// Pont rigide : la roue ne s'intègre pas seule. Son effort généralisé et sa tangente sont mis en attente ; la roue droite
    /// (seconde de la paire) déclenche la résolution 2×2 de la matrice de masse d'essieu (pompage et roulis, masse et inertie du pont)
    /// avec les tangentes de chaque roue, comme la roue non suspendue du pilote : Euler linéairement implicite, règle de Cramer, sans
    /// itération.
    /// </summary>
    private void StepRigidAxleWheel(int wheel, LinkedAxle axle, in WheelContact contact, Vector3 guide, float generalizedForce, float dt)
    {
        _rigidForce[wheel] = generalizedForce;
        _rigidSpeed[wheel] = contact.CompressionSpeed;
        WheelTangent(wheel, in contact, guide, out float stiffness, out float damping);
        _rigidStiffness[wheel] = stiffness;
        _rigidDamping[wheel] = damping;
        if ((wheel & 1) == 0) return;
        int left = wheel - 1;
        (float diagonal, float coupling) = axle.Mass();
        (double changeLeft, double changeRight) = VerticalDynamics.ImplicitCoupledPairSpeedChange(diagonal, coupling,
            _rigidForce[left], _rigidForce[wheel], _rigidSpeed[left], contact.CompressionSpeed, _rigidDamping[left], _rigidDamping[wheel],
            _rigidStiffness[left], _rigidStiffness[wheel], dt);
        _wheelAxialSpeeds[left] += _kinematicWheels[left].GuideWorld.LengthSquared() * (float)changeLeft;
        _wheelAxialSpeeds[wheel] += guide.LengthSquared() * (float)changeRight;
    }

    private BodyResponseData BuildBodyResponse()
    {
        float inverseSprungMass = 1f / _chassis.MassKg;
        if (!_specs.FrontUnsprungWheel.HasValue)
            return new BodyResponseData(new Vector3(inverseSprungMass), Vector3.Zero, _chassis.InverseInertia, _chassis.Inertia);

        float inverseTotalMass = 1f / _specs.MassKg;
        Vector3 firstMoment = Vector3.Zero;
        Vector3 diagonal = _chassis.Inertia.Diagonal;
        Vector3 offDiagonal = _chassis.Inertia.OffDiagonal;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            float mass = _specs.GetUnsprungWheel(wheel < 2)!.Value.MassKg;
            Vector3 hub = _hasKinematics && _kinematicWheels[wheel].Active
                ? _kinematicWheels[wheel].HubLocal : _localWheelOffsets[wheel] + Vector3.UnitZ * _suspensionCompression[wheel];
            firstMoment += mass * hub;
            AddTransverseInertia(ref diagonal, ref offDiagonal, hub, mass);
        }
        // Eliminate translation from the coupled mass matrix. Wheels add inertia in the plane perpendicular to the strut.
        AddTransverseInertia(ref diagonal, ref offDiagonal, firstMoment, -inverseTotalMass);
        ChassisInertia effectiveInertia = new(diagonal, offDiagonal);
        effectiveInertia.TryInvert(out ChassisInertia inverse);
        return new BodyResponseData(new Vector3(inverseTotalMass, inverseTotalMass, inverseSprungMass), firstMoment, inverse, effectiveInertia);
    }

    private static void AddTransverseInertia(ref Vector3 diagonal, ref Vector3 offDiagonal, Vector3 hub, float mass)
    {
        float z2 = hub.Z * hub.Z;
        diagonal += mass * new Vector3(z2, z2, hub.X * hub.X + hub.Y * hub.Y);
        offDiagonal -= mass * new Vector3(0f, hub.X * hub.Z, hub.Y * hub.Z);
    }

    private void IntegrateSuspensionTravel(ReadOnlySpan<WheelContact> wheels, Vector3 up, Quaternion inverseOrientation, float dt)
    {
        // Enforce droop and bump limits with equal and opposite impulses on the hub and chassis.
        for (int wheel = 0; wheel < 4; wheel++)
        {
            if (_specs.GetUnsprungWheel(wheel < 2) is not { } settings) continue;
            if (_hasKinematics && _kinematicWheels[wheel].Active)
            {
                LimitKinematicTravel(wheel, in wheels[wheel], inverseOrientation, dt);
                continue;
            }
            Vector3 offset = wheels[wheel].HubOffset;
            float compression = _suspensionCompression[wheel];
            float travel = _specs.GetSuspension(wheel < 2).TravelMeters;
            float speed = _wheelAxialSpeeds[wheel] - Vector3.Dot(FrameVelocityAt(wheel, offset), up);
            float bounded = Math.Clamp(speed, -compression / dt, (travel - compression) / dt);
            if (speed != bounded)
            {
                float inverseWheelMass = 1f / settings.MassKg;
                float impulse = (bounded - speed) / (inverseWheelMass + GetInverseContactMass(offset, up, inverseOrientation));
                _wheelAxialSpeeds[wheel] += impulse * inverseWheelMass;
                ApplyBodyImpulse(offset, -up * impulse, inverseOrientation);
            }
            _suspensionCompression[wheel] = Math.Clamp(compression + bounded * dt, 0f, travel);
            AdvanceDamperFriction(wheel, _suspensionCompression[wheel] - compression);
        }
        if (_hasKinematics)
            for (int pair = 0; pair < 4; pair += 2)
                if (KinematicsOf(pair)?.Linked is { } linked)
                    if (linked.LimitTwist(ref _suspensionCompression[pair], ref _suspensionCompression[pair + 1]))
                        LimitTwistSpeed(pair, linked, wheels, inverseOrientation);
    }

    /// <summary>
    /// Butée de torsion, part vitesse : le débattement relatif des deux roues d'une paire vient d'être ramené au maximum ; la vitesse
    /// relative qui pousse encore dans la butée est annulée par deux impulsions égales et opposées le long des guides, chacune avec sa
    /// réaction sur le châssis (comme les butées de course). Sans cela la butée ne ferait que corriger la position et rendrait de
    /// l'énergie au pas suivant. Les guides sont pris de longueur voisine de 1 pour le couplage d'un pont rigide.
    /// </summary>
    private void LimitTwistSpeed(int pair, LinkedAxle axle, ReadOnlySpan<WheelContact> wheels, Quaternion inverseOrientation)
    {
        int right = pair + 1;
        float twistSign = MathF.Sign(_suspensionCompression[pair] - _suspensionCompression[right]);
        Vector3 guideLeft = _kinematicWheels[pair].GuideWorld, guideRight = _kinematicWheels[right].GuideWorld;
        float lengthLeft = guideLeft.Length(), lengthRight = guideRight.Length();
        Vector3 directionLeft = guideLeft / lengthLeft, directionRight = guideRight / lengthRight;
        Vector3 offsetLeft = wheels[pair].HubOffset, offsetRight = wheels[right].HubOffset;
        float speedLeft = (_wheelAxialSpeeds[pair] - Vector3.Dot(FrameVelocityAt(pair, offsetLeft), guideLeft)) / (lengthLeft * lengthLeft);
        float speedRight = (_wheelAxialSpeeds[right] - Vector3.Dot(FrameVelocityAt(right, offsetRight), guideRight)) / (lengthRight * lengthRight);
        float closing = twistSign * (speedLeft - speedRight);
        if (!(closing > 0f)) return;
        (float inverseWheelMass, float inverseCoupling) = axle.Specs.Kind == LinkedAxleKind.Rigid
            ? axle.InverseMass()
            : (1f / _specs.GetUnsprungWheel(pair < 2)!.Value.MassKg, 0f);
        float responseLeft = (inverseWheelMass + GetInverseContactMass(offsetLeft, directionLeft, inverseOrientation)) / lengthLeft;
        float responseRight = (inverseWheelMass + GetInverseContactMass(offsetRight, directionRight, inverseOrientation)) / lengthRight;
        // Opposite impulses -s*J (left) and +s*J (right) change the relative speed by -s*J*(responseLeft + responseRight - 2*coupling).
        float impulse = closing / (responseLeft + responseRight - 2f * inverseCoupling);
        float left = -twistSign * impulse, rightImpulse = twistSign * impulse;
        _wheelAxialSpeeds[pair] += left * lengthLeft * inverseWheelMass + rightImpulse * lengthRight * inverseCoupling * lengthLeft * lengthLeft;
        _wheelAxialSpeeds[right] += rightImpulse * lengthRight * inverseWheelMass + left * lengthLeft * inverseCoupling * lengthRight * lengthRight;
        ApplyBodyImpulse(offsetLeft, -directionLeft * left, inverseOrientation);
        ApplyBodyImpulse(offsetRight, -directionRight * rightImpulse, inverseOrientation);
    }

    private Vector3 VelocityAtOffset(Vector3 offset) => _velocity + Vector3.Cross(_angularVelocity, offset);

    private static Vector3 NormalizedUp(Vector3 normal) =>
        normal.LengthSquared() > 1e-6f ? Vector3.Normalize(normal) : Vector3.UnitZ;
}
