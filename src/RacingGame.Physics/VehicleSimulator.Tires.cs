using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Simulation;
using RacingGame.Physics.Track;
using RacingGame.Physics.Surfaces;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private const int SurfaceCount = (int)SurfaceType.Curb + 1;
    internal const float DefaultStaticStiffness = 95f;
    internal const float DefaultStaticVelocityDamping = .85f;
    internal const float DefaultLongitudinalSlipStiffness = 5.2f;
    private float _staticStiffness = DefaultStaticStiffness;
    private float _staticVelocityDamping = DefaultStaticVelocityDamping;

    /// <summary>Slip stiffness of a profile; a profile without one (0) keeps the default. <see cref="ConfigureSurfaceProfiles"/>
    /// writes the vehicle's tire value into such profiles, so the solver never sees the default of a customised vehicle.</summary>
    internal static float SlipStiffness(in SurfacePhysicsProfile profile) =>
        profile.LongitudinalSlipStiffness > 0f ? profile.LongitudinalSlipStiffness : DefaultLongitudinalSlipStiffness;
    private const float AmbientTireTemperatureC = 20f;
    private ITireForceModel _tireForceModel = BrushTireForceModel.Instance;
    private readonly SurfacePhysicsProfile[] _surfaceProfiles = new SurfacePhysicsProfile[2 * SurfaceCount]; // front slots, then rear slots
    private readonly Vector3[] _staticDeflections = new Vector3[4];
    private readonly TireDeformation[] _tireDeformations = new TireDeformation[4];

    private float SurfaceGripScale(int index, in TireSurface entry, in TireModelSettings tire, int wheel)
    {
        OffTrackGripFactors factors = tire.OffTrackGrip ?? new OffTrackGripFactors();
        SurfaceType surface = (SurfaceType)index;
        float wet = EntryWetness(in entry);
        float factor = surface switch
        {
            SurfaceType.Grass => factors.Grass, SurfaceType.Gravel => factors.Gravel,
            SurfaceType.Sand => factors.Sand, SurfaceType.Dirt => factors.Dirt,
            SurfaceType.Curb => factors.Curb * float.Lerp(_surfaceCatalog.Curb.DryGripFactor, _surfaceCatalog.Curb.WetGripFactor, wet),
            _ => 1f
        };
        if (surface is SurfaceType.Grass or SurfaceType.Gravel or SurfaceType.Sand or SurfaceType.Dirt && wet > 0f)
            factor *= float.Lerp(1f, _surfaceCatalog.Get(surface).WetFrictionFactor, wet);
        if (surface is SurfaceType.TarmacDry or SurfaceType.TarmacWet or SurfaceType.Curb)
            factor *= 1f - _surfaceCatalog.Contamination.MaxGripLoss * _tireContamination.Amount(wheel);
        return entry.Grip * factor;
    }

    private SurfacePhysicsProfile SurfaceProfile(int profileBase, int index, in TireSurface entry, float relativeLoad)
    {
        int profileIndex = index == (int)SurfaceType.Curb
            ? (EntryWetness(in entry) >= .5f ? (int)SurfaceType.TarmacWet : (int)SurfaceType.TarmacDry) : index;
        SurfacePhysicsProfile profile = TireLoadScaling.ScaleForLoad(_surfaceProfiles[profileBase + profileIndex], relativeLoad);
        if (index == (int)SurfaceType.Curb)
        {
            float sliding = _surfaceCatalog.Curb.SlidingFrictionFraction;
            profile = profile with { LateralSlidingGripFraction = sliding,
                BrakeSlip = profile.BrakeSlip is { } brake ? brake with { LockedGripFraction = sliding } : null,
                TractionSlip = profile.TractionSlip is { } traction ? traction with { SpinningGripFraction = sliding } : null };
        }
        return profile;
    }

    internal struct TireSurface
    {
        public float Weight;
        public float Grip;
        public float Roughness;
        public float WaterDepth;
    }

    private readonly record struct TireForces(float Longitudinal, float Lateral, float Slip, float SlipAngle,
        float EffectiveSlipAngle, float GripUtilization, float StaticWeight, float PneumaticTrail,
        float AligningMoment, float StaticTwistMoment,
        float LongitudinalCarcassStiffness = 0f, float LateralCarcassStiffness = 0f, float AquaplaningLift = 0f, float WaterDepth = 0f,
        float Saturation = 0f, float SlideSpeed = 0f);

    private readonly record struct TireSupport(Vector3 Arm, float TreadWeight);

    private TireSupport GetTireSupport(Vector3 axis, Vector3 normal, int wheel)
    {
        float axial = Vector3.Dot(axis, normal);
        Vector3 radial = normal - axis * axial;
        float radialLength = radial.Length();
        float radius = _specs.WheelRadius(wheel < 2);
        float halfWidth = _specs.GetTireModel(wheel < 2).WidthMeters * 0.5f;
        float crown = MathF.Min(radius * .18f, halfWidth * .6f);

        // Support of a disk rounded by an elliptical cross-section.
        // A contact facing straight into the sidewall uses the center of that face.
        float alongAxis = halfWidth * axial;
        float alongRadius = crown * radialLength;
        float sectionLength = float.Hypot(alongAxis, alongRadius);
        Vector3 arm = -axis * (halfWidth * (alongAxis / sectionLength));
        if (radialLength > 1e-5f)
            arm -= radial / radialLength * (radius - crown + crown * (alongRadius / sectionLength));

        float shoulder = Math.Clamp((radialLength - .5f) / .35f, 0f, 1f);
        return new TireSupport(arm, shoulder * shoulder * (3f - 2f * shoulder));
    }

    private float SampleTireSupport(int wheel, Vector3 hub, Vector3 axis, Vector3 wheelForward, Span<TireSurface> patch,
        out Vector3 normal, out TireSupport support)
    {
        normal = _track!.TryQuery(in hub, out TrackSurfaceSample nearHub) ? NormalizedUp(nearHub.Normal) : Vector3.UnitZ;
        support = GetTireSupport(axis, normal, wheel);
        Vector3 probe = hub + support.Arm;
        if (!patch.IsEmpty) _wheelKerbCoverage[wheel] = 0f;
        if (!TrySampleTireContact(probe, wheelForward, patch, support.TreadWeight > 0f, wheel < 2, out TrackSurfaceSample surface))
            return 0f;
        if (!patch.IsEmpty) { _wheelRoad[wheel] = _sampledRoad; _wheelKerbCoverage[wheel] = _sampledKerbCoverage; }

        Vector3 surfaceNormal = NormalizedUp(surface.Normal);
        if (normal != surfaceNormal)
        {
            normal = surfaceNormal;
            support = GetTireSupport(axis, normal, wheel);
        }
        // Express the support point against the sampled plane, including the shift
        // in the support arm if the patch and hub see different surface normals.
        float gap = (probe.Z - surface.HeightMeters) * normal.Z +
            Vector3.Dot(hub + support.Arm - probe, normal);
        return MathF.Max(0f, -gap);
    }

    private void ConfigureSurfaceProfiles(in VehicleSpecs specs)
    {
        for (int slot = 0; slot < 2 * SurfaceCount; slot++)
        {
            int i = slot % SurfaceCount;
            SurfaceType type = (SurfaceType)i;
            SurfacePhysicsProfile profile = specs.GetSurfaceProfile(type, slot < SurfaceCount);
            if (type is SurfaceType.Grass or SurfaceType.Gravel or SurfaceType.Sand or SurfaceType.Dirt)
            {
                ref readonly OffTrackSurfaceSpec ground = ref _surfaceCatalog.Get(type);
                profile = new SurfacePhysicsProfile(ground.PeakFriction, ground.PeakFriction,
                    ground.PeakSlipAngleDegrees * (MathF.PI / 180f), specs.TireRollingResistance,
                    0f, 0f, ground.Roughness, ground.RoughnessLoadAmplitude)
                {
                    BrakeSlip = new(ground.PeakSlipRatio, ground.SlidingFrictionFraction),
                    TractionSlip = new(ground.PeakSlipRatio, ground.SlidingFrictionFraction),
                    LateralSlidingGripFraction = ground.SlidingFrictionFraction,
                    SlidingVelocityScaleMps = ground.SlidingVelocityScaleMps
                };
            }
            if (!(profile.LongitudinalGrip > 0f) || !(profile.LateralGrip > 0f))
            {
                profile = new SurfacePhysicsProfile(specs.TireLongitudinalGrip, specs.TireLateralGrip,
                    7f * (MathF.PI / 180f),
                    specs.TireRollingResistance, 0f, 0f, 0f, 0f)
                {
                    LoadSensitivity = profile.LoadSensitivity,
                    LateralRelaxationLengthMeters = profile.LateralRelaxationLengthMeters,
                    BrakeSlip = profile.BrakeSlip,
                    TractionSlip = profile.TractionSlip,
                    PneumaticTrail = profile.PneumaticTrail,
                    StaticGripMultiplier = profile.StaticGripMultiplier,
                    LongitudinalSlipStiffness = profile.LongitudinalSlipStiffness,
                    LateralSlidingGripFraction = profile.LateralSlidingGripFraction,
                    SlidingVelocityScaleMps = profile.SlidingVelocityScaleMps,
                    PeakSlipAngleLoadExponent = profile.PeakSlipAngleLoadExponent
                };
            }
            if (specs.TireLongitudinalSlipStiffness is { } slipStiffness && !(profile.LongitudinalSlipStiffness > 0f))
                profile = profile with { LongitudinalSlipStiffness = slipStiffness };
            _surfaceProfiles[slot] = profile;
        }
    }

    private bool _tirePatchFollowsSlope;
    private KerbTeethField? _kerbTeeth;
    private readonly float[] _wheelKerbCoverage = new float[4];
    private float _sampledKerbCoverage;

    /// <summary>Ajoute les dents de vibreur sous le centre du contact : hauteur, normale inclinée par la pente, couverture mémorisée.</summary>
    private void ApplyKerbTeeth(Vector3 center, Vector3 wheelForward, float halfLength, float halfWidth, ref TrackSurfaceSample surface)
    {
        _sampledKerbCoverage = 0f;
        if (_kerbTeeth is null) return;
        Vector3 heading = TangentDirection(wheelForward, Vector3.UnitZ);
        if (!_kerbTeeth.TrySample(new(center.X, center.Y), new(heading.X, heading.Y), halfLength, halfWidth, out KerbTeethSample teeth))
            return;
        _sampledKerbCoverage = teeth.Coverage;
        surface.HeightMeters += teeth.HeightMeters;
        Vector3 n = surface.Normal;
        float k = n.Z * teeth.Slope;
        Vector3 tilted = new(n.X - k * teeth.AlongXY.X, n.Y - k * teeth.AlongXY.Y, n.Z);
        if (tilted.LengthSquared() > 1e-6f) surface.Normal = Vector3.Normalize(tilted);
    }

    internal bool ProbeTireContact(Vector3 center, Vector3 wheelForward, bool frontAxle, out float heightMeters, out Vector3 normal)
    {
        bool hit = TrySampleTireContact(center, wheelForward, Span<TireSurface>.Empty, true, frontAxle, out TrackSurfaceSample surface);
        heightMeters = surface.HeightMeters;
        normal = surface.Normal;
        return hit;
    }

    private bool TrySampleTireContact(Vector3 center, Vector3 wheelForward, Span<TireSurface> patch, bool sampleTread,
        bool frontAxle, out TrackSurfaceSample surface)
    {
        float halfLength = _specs.ContactPatchHalfLengthMeters;
        float halfWidth = _specs.ContactPatchHalfWidthMeters;
        RoadProjection road = _road is null ? default : _road.Project(new(center.X, center.Y));
        _sampledRoad = road;
        float depth = SampledWaterDepth(in road);
        if (!sampleTread || (halfLength == 0f && halfWidth == 0f))
        {
            if (!_track!.TryQuery(in center, out surface)) return false;
            if (_water is not null) surface.WaterDepthMeters = depth;
            ApplyRubber(ref surface, road);
            AddSurfaceSample(patch, in surface, 1f);
            NormalizePatch(patch, 1f);
            ApplyKerbTeeth(center, wheelForward, 0f, 0f, ref surface);
            return true;
        }

        Vector3 heading = TangentDirection(wheelForward, Vector3.UnitZ);
        Vector3 forward = heading * halfLength;
        Vector3 left = Vector3.Cross(Vector3.UnitZ, heading) * halfWidth;
        Span<Vector3> offsets = [Vector3.Zero, forward, -forward, left, -left];
        Span<TrackSurfaceSample> samples = stackalloc TrackSurfaceSample[5];
        Span<float> heights = stackalloc float[5];
        float highest = float.NegativeInfinity;
        bool tangent = false;
        Vector3 tangentNormal = default;
        for (int i = 0; i < offsets.Length; i++)
        {
            Vector3 point = center + offsets[i];
            float rise = i < 3 ? (frontAxle ? _longitudinalTreadRiseFront : _longitudinalTreadRise)
                : (frontAxle ? _lateralTreadRiseFront : _lateralTreadRise);
            heights[i] = float.NegativeInfinity;
            if ((i == 0 || offsets[i] != Vector3.Zero) && _track!.TryQuery(in point, out samples[i]))
            {
                if (i == 0 && _tirePatchFollowsSlope && samples[0].Normal.LengthSquared() > 1e-12f)
                {
                    Vector3 n = Vector3.Normalize(samples[0].Normal);
                    if (n.Z > 0.5f) { tangent = true; tangentNormal = n; }
                }
                if (i == 0) heights[i] = samples[i].HeightMeters;
                else if (tangent)
                {
                    float slopeRise = -(tangentNormal.X * offsets[i].X + tangentNormal.Y * offsets[i].Y) / tangentNormal.Z;
                    heights[i] = samples[i].HeightMeters - rise - slopeRise;
                }
                else heights[i] = samples[i].HeightMeters - rise;
                highest = MathF.Max(highest, heights[i]);
            }
        }

        surface = default;
        if (!float.IsFinite(highest)) return false;

        const float blendingDepth = 0.04f;
        Vector3 normal = Vector3.Zero;
        float totalWeight = 0f;
        for (int i = 0; i < heights.Length; i++)
        {
            float weight = MathF.Max(0f, 1f - (highest - heights[i]) / blendingDepth) * (i == 0 ? 2f : 1f);
            if (weight <= 0f) continue;
            normal += samples[i].Normal * weight;
            totalWeight += weight;
            if (_water is not null) samples[i].WaterDepthMeters = depth;
            ApplyRubber(ref samples[i], road);
            AddSurfaceSample(patch, in samples[i], weight);
        }
        NormalizePatch(patch, totalWeight);
        surface.HeightMeters = highest;
        surface.Normal = normal.LengthSquared() > 1e-6f ? Vector3.Normalize(normal) : Vector3.UnitZ;
        ApplyKerbTeeth(center, wheelForward, halfLength, halfWidth, ref surface);
        return true;
    }

    private void ApplyRubber(ref TrackSurfaceSample sample, RoadProjection road)
    {
        if (_rubber is null) return;
        sample.GripScale *= _rubber.GripFactor(sample.MaterialId, SampleWetness(in sample), road.Station, road.Offset);
    }
    private static void NormalizePatch(Span<TireSurface> patch, float totalWeight)
    {
        foreach (ref TireSurface entry in patch)
        {
            if (entry.Weight <= 0f) continue;
            entry.Grip /= entry.Weight;
            entry.Roughness /= entry.Weight;
            entry.WaterDepth /= entry.Weight;
            entry.Weight /= totalWeight;
        }
    }

    private void AddSurfaceSample(Span<TireSurface> patch, in TrackSurfaceSample sample, float weight)
    {
        if (patch.IsEmpty) return;
        float secondary = Unit(sample.SecondarySurfaceWeight);
        float wet = _water is null ? 0f : WetnessOf(sample.WaterDepthMeters);
        Accumulate(sample.Surface, in sample, weight * (1f - secondary), wet, patch);
        if (secondary > 0f) Accumulate(sample.SecondarySurface, in sample, weight * secondary, wet, patch);

        static void Accumulate(SurfaceType surface, in TrackSurfaceSample sample, float weight, float wet, Span<TireSurface> patch)
        {
            int index = (int)surface < SurfaceCount ? (int)surface : (int)SurfaceType.TarmacDry;
            if (wet > 0f && index == (int)SurfaceType.TarmacDry)
            {
                // Dry asphalt shares its weight between the dry and the wet profile; both carry the depth.
                Add(ref patch[(int)SurfaceType.TarmacWet], weight * wet, in sample);
                weight *= 1f - wet;
            }
            Add(ref patch[index], weight, in sample);
        }

        static void Add(ref TireSurface entry, float weight, in TrackSurfaceSample sample)
        {
            entry.Weight += weight;
            entry.Grip += weight * MathF.Max(0.1f, sample.GripScale);
            entry.Roughness += weight * sample.SurfaceRoughness;
            entry.WaterDepth += weight * sample.WaterDepthMeters;
        }
    }

    private (SurfaceType Surface, float Weight, float RoughnessAmplitude) SummarizePatch(Span<TireSurface> patch)
    {
        int dominant = 0;
        float roughness = 0f;
        for (int i = 0; i < patch.Length; i++)
        {
            TireSurface entry = patch[i];
            if (entry.Weight <= 0f) continue;
            if (entry.Weight > patch[dominant].Weight) dominant = i;
            SurfacePhysicsProfile profile = _surfaceProfiles[i];
            roughness += Math.Clamp(MathF.Max(profile.SurfaceRoughness, entry.Roughness), 0f, 1f)
                * Math.Clamp(profile.RoughnessLoadAmplitude, 0f, 0.25f) * entry.Weight;
        }
        return ((SurfaceType)dominant, patch[dominant].Weight, roughness);
    }

    private TireForces ComputeTireForces(int wheel, ReadOnlySpan<TireSurface> patch, float normalLoad,
        Vector3 forward, Vector3 left, float longitudinalSpeed, float lateralSpeed, float rollingRadius,
        float twistDelta, float driveTorque, float brakeTorque, float dt, float inwardCamber = 0f)
    {
        _tireTempC[wheel] = _tireSpatial.MeanTemperature(wheel);
        TireModelSettings tireSettings = _specs.GetTireModel(wheel < 2);
        int profileBase = wheel < 2 ? 0 : SurfaceCount;
        float waterDepthMeters = 0f;
        for (int i = 0; i < patch.Length; i++) waterDepthMeters += patch[i].WaterDepth * patch[i].Weight;
        float pressureGrip = Math.Clamp(1f - MathF.Abs(_tireSpatial.PressureBar(wheel) - tireSettings.NominalPressureBar) *
            tireSettings.PressureSensitivity, 0.75f, 1f);
        float thermalGrip = TireTemperatureGrip(_tireTempC[wheel], tireSettings) * pressureGrip *
            Math.Clamp(1f - _tireSpatial.MeanWear(wheel) * tireSettings.WearGripLoss,
                1f - tireSettings.WearGripLoss, 1f);
        float treadSpeed = _wheelAngularSpeed[wheel] * rollingRadius;
        float slipVelocity = treadSpeed - longitudinalSpeed;
        float speed = MathF.Abs(longitudinalSpeed);
        bool brakingSlip = longitudinalSpeed * slipVelocity < 0f;
        float slipAngle = MathF.Atan2(lateralSpeed, MathF.Max(speed, 1.6f));
        float travelSpeed = MathF.Sqrt(lateralSpeed * lateralSpeed + longitudinalSpeed * longitudinalSpeed);
        float lift = WheelAquaplaningLift(wheel, patch, travelSpeed);
        float effectiveAngle = 0f;
        float staticCoverage = 0f;
        float longitudinalStiffness = 0f;
        // Carcass stiffnesses for the published deformation (string-tire theory); they read the brush slopes
        // but never feed back into the forces.
        float cornering = 0f, relaxationLength = 0f, longitudinalSlope = 0f;
        float nominalLoad = tireSettings.NominalLoadNewtons > 0f ? tireSettings.NominalLoadNewtons : _specs.MassKg * Gravity * 0.25f;
        float relativeLoad = MathF.Max(normalLoad / nominalLoad, 0.05f);
        bool stabilizeLongitudinalSlip = _specs.Steering.HasValue;
        Span<float> loadScales = stackalloc float[SurfaceCount];
        bool springCarcass = tireSettings.CarcassLateralDampingRatio > 0f;
        for (int i = 0; i < patch.Length; i++)
        {
            float weight = patch[i].Weight;
            if (weight <= 0f) continue;
            SurfacePhysicsProfile profile = SurfaceProfile(profileBase, i, patch[i], relativeLoad);
            // Carcass relaxation length grows with cornering stiffness (load) and shortens as the
            // sliding zone takes over the patch.
            float length = profile.LateralRelaxationLengthMeters * MathF.Sqrt(Math.Clamp(relativeLoad, 0.2f, 3f)) *
                MathF.Max(0.35f, 1f - 0.65f * MathF.Min(_tireSaturation[wheel], 1f));
            float decay = length > 0f ? MathF.Exp(-MathF.Max(0.5f, travelSpeed) * dt / length) : 0f;
            if (springCarcass) effectiveAngle += weight * slipAngle;
            else effectiveAngle += weight * float.Lerp(slipAngle, _effectiveSlipAngles[wheel], decay);
            if (profile.StaticGripMultiplier > 0f) staticCoverage += weight;
            loadScales[i] = profile.LoadSensitivity > 0f ? MathF.Pow(relativeLoad, -profile.LoadSensitivity) : 1f;
            if (stabilizeLongitudinalSlip)
            {
                // Initial longitudinal slope of the force model, scaled by mu.
                float slope = profile.LongitudinalGrip * _tireForceModel.LongitudinalSlope(profile, brakingSlip) *
                    SurfaceGripScale(i, patch[i], tireSettings, wheel);
                longitudinalStiffness += weight * slope * loadScales[i] * normalLoad;
            }
            float gripLoad = SurfaceGripScale(i, patch[i], tireSettings, wheel) * loadScales[i] * normalLoad;
            // Initial slopes of the force model: C_alpha and C_kappa = mu Fz x normalized slope.
            cornering += weight * profile.LateralGrip * gripLoad * _tireForceModel.LateralSlope(profile);
            longitudinalSlope += weight * profile.LongitudinalGrip * gripLoad *
                _tireForceModel.LongitudinalSlope(profile, brakingSlip);
            relaxationLength += weight * length;
        }
        if (springCarcass && relaxationLength > 0f)
            effectiveAngle = TireCarcass.SpringDamper(effectiveAngle, ref _effectiveSlipAngles[wheel], ref _effectiveSlipRates[wheel],
                travelSpeed, relaxationLength, tireSettings.CarcassLateralDampingRatio, dt);
        _effectiveSlipAngles[wheel] = effectiveAngle;

        // Regularize slip near zero with the tire-wheel response time. At high speed
        // the usual slip ratio applies. Near zero an explicit step must not amplify
        // wheel slip by accelerating the tread past its rolling equilibrium.
        float stabilitySpeed = longitudinalStiffness * rollingRadius * rollingRadius * dt / _wheelInertiaKgM2;
        float slip = slipVelocity / MathF.Max(MathF.Max(speed, MathF.Abs(treadSpeed)), MathF.Max(2f, stabilitySpeed));

        // Longitudinal relaxation: the brush force sees the lagged slip ratio; the published slip and the heating keep the raw one.
        float treadSlip = slip;
        if (tireSettings.LongitudinalRelaxationLengthMeters > 0f)
        {
            treadSlip = TireCarcass.Relax(slip, _effectiveSlips[wheel], travelSpeed, tireSettings.LongitudinalRelaxationLengthMeters, dt);
            _effectiveSlips[wheel] = treadSlip;
        }

        float staticSpeed = MathF.Max(travelSpeed, MathF.Abs(treadSpeed));
        float transition = Math.Clamp((staticSpeed - 0.25f) / 0.5f, 0f, 1f);
        float parkedWeight = 1f - SmoothUnit(transition);
        float staticBlend = staticCoverage > 0f ? parkedWeight : 0f;
        float deflectionDecay = 1f - transition * dt * 15f;
        float oldDeflectionX = Vector3.Dot(_staticDeflections[wheel], forward);
        float staticSlipVelocity = stabilizeLongitudinalSlip && staticBlend > 0f
            ? ImplicitStaticSlip(treadSpeed, longitudinalSpeed, rollingRadius, normalLoad,
                oldDeflectionX, deflectionDecay, driveTorque, brakeTorque, dt)
            : slipVelocity;
        float deflectionX = (oldDeflectionX - staticSlipVelocity * dt) * deflectionDecay;
        float deflectionY = (Vector3.Dot(_staticDeflections[wheel], left) + lateralSpeed * dt) * deflectionDecay;
        float staticX = (-_staticStiffness * deflectionX + _staticVelocityDamping * staticSlipVelocity) * normalLoad;
        float staticY = (-_staticStiffness * deflectionY - _staticVelocityDamping * lateralSpeed) * normalLoad;

        float forceX = 0f, forceY = 0f, limitX = 0f, limitY = 0f;
        float staticLimitX = 0f, staticLimitY = 0f;
        float aligningMoment = 0f, pneumaticTrail = 0f, twistFrictionForce = 0f;
        float sideSlip = MathF.Tan(Math.Clamp(effectiveAngle, -1.4f, 1.4f));
        float slideSpeed = MathF.Sqrt(slipVelocity * slipVelocity + lateralSpeed * lateralSpeed);
        float saturation = 0f;
        // Camber: thrust towards the lean (left axis = +Y; the left wheels are the even ones) and lateral mu around the optimum lean.
        float camberThrust = tireSettings.CamberThrustPerRad != 0f
            ? -((wheel & 1) == 0 ? 1f : -1f) * inwardCamber * tireSettings.CamberThrustPerRad : 0f;
        float camberGrip = tireSettings.CamberGripFactor(inwardCamber);
        float rollingDirection = MathF.CopySign(SmoothUnit(speed / 0.75f), longitudinalSpeed);
        for (int i = 0; i < patch.Length; i++)
        {
            TireSurface entry = patch[i];
            float weight = entry.Weight;
            if (weight <= 0f) continue;
            SurfacePhysicsProfile profile = SurfaceProfile(profileBase, i, entry, relativeLoad);
            float loadScale = loadScales[i];
            float gripScale = SurfaceGripScale(i, entry, tireSettings, wheel) * loadScale;
            gripScale *= AquaplaningScale(in profile, in entry, i, speed, lift);
            float maxX = profile.LongitudinalGrip * gripScale * normalLoad * thermalGrip;
            float maxY = profile.LateralGrip * gripScale * normalLoad * thermalGrip;
            if (camberGrip != 1f) maxY *= camberGrip;
            float holdX = maxX * profile.StaticGripMultiplier;
            float holdY = maxY * profile.StaticGripMultiplier;
            staticLimitX += holdX * weight;
            staticLimitY += holdY * weight;
            twistFrictionForce += weight * MathF.Min(maxX, maxY) * MathF.Max(1f, profile.StaticGripMultiplier);

            NormalizedTireForce brush = _tireForceModel.Evaluate(profile, treadSlip, brakingSlip, sideSlip, slideSpeed);
            saturation += weight * brush.Saturation;
            float longitudinal = brush.X * maxX;
            float lateral = -brush.Y * maxY;
            if (camberThrust != 0f) lateral += camberThrust * gripScale * normalLoad * thermalGrip;
            if ((i <= (int)SurfaceType.TarmacWet || i == (int)SurfaceType.Curb) && speed > 0.15f)
                longitudinal -= MathF.Sign(longitudinalSpeed) * profile.RollingResistance * normalLoad;
            ClampGrip(ref longitudinal, ref lateral, maxX, maxY);

            float blend = profile.StaticGripMultiplier > 0f ? staticBlend : 0f;
            if (profile.PneumaticTrail is { } trail)
            {
                // Brush trail: the adhesion zone carries the side force behind the patch center.
                // It shrinks as the sliding zone grows, so Mz peaks well before Fy and drops toward the limit.
                float nominalTrail = trail.NominalMeters * MathF.Pow(Math.Clamp(relativeLoad, 0.2f, 3f), trail.LoadExponent);
                if (lift > 0f && IsPaved(i)) nominalTrail *= 1f - Aquaplaning.TrailLoss * lift;
                float length = nominalTrail * _tireForceModel.TrailShape(brush.Saturation, trail.DecayExponent, trail.SlidingTrailFraction);
                float signedTrail = length * rollingDirection * (1f - parkedWeight);
                // Pneumatic trail is measured behind the patch center in the direction of
                // travel. Mz is a free couple around the local ground normal.
                pneumaticTrail += weight * signedTrail;
                aligningMoment -= weight * signedTrail * lateral;
            }
            if (blend > 0f)
            {
                float x = staticX, y = staticY;
                ClampGrip(ref x, ref y, holdX, holdY);
                longitudinal = float.Lerp(longitudinal, x, blend);
                lateral = float.Lerp(lateral, y, blend);
            }
            forceX += weight * longitudinal;
            forceY += weight * lateral;
            limitX += weight * float.Lerp(maxX, holdX, blend);
            limitY += weight * float.Lerp(maxY, holdY, blend);
        }

        if (staticBlend > 0f)
        {
            ClampGrip(ref deflectionX, ref deflectionY,
                staticLimitX / (staticCoverage * normalLoad * _staticStiffness),
                staticLimitY / (staticCoverage * normalLoad * _staticStiffness), 1e-6f);
            _staticDeflections[wheel] = forward * deflectionX + left * deflectionY;
        }
        else
        {
            _staticDeflections[wheel] = Vector3.Zero;
        }
        _tireSaturation[wheel] = saturation;
        float utilization = MathF.Min(1f, GripUsage(forceX, forceY, limitX, limitY, 1f));
        // Slip work and carcass flex heat the tread; carcass response is slower. Brake power
        // goes to the disc (brake thermal model): the tyre only sees its own slip work, which
        // already covers braking slip and lock-ups.
        float casingFlexHeating = normalLoad * normalLoad /
            (2f * MathF.Max(1000f, tireSettings.CarcassStiffnessNPerM)) * speed * 0.01f;
        float tireSlipHeating = MathF.Abs(forceX * slipVelocity) + MathF.Abs(forceY * lateralSpeed);
        _tireContamination.Step(wheel, patch[2].Weight, patch[3].Weight, patch[4].Weight, patch[5].Weight,
            patch[0].Weight + patch[1].Weight + patch[6].Weight, travelSpeed * dt, slideSpeed * dt,
            tireSlipHeating * dt, _surfaceCatalog.Contamination);
        _tireSpatial.Step(wheel, dt, AmbientTireTemperatureC, speed, _wheelAngularSpeed[wheel],
            slip, effectiveAngle, tireSlipHeating + casingFlexHeating, normalLoad, patch.Length > 0 ? patch[0].Grip : 1f, waterDepthMeters, tireSettings,
            inwardCamber);
        _tireTempC[wheel] = Math.Clamp(_tireSpatial.MeanTemperature(wheel), AmbientTireTemperatureC - 5f, 180f);
        TireEmission.Step(wheel, new TireEmissionInput
        {
            Dt = dt, SlipPowerW = tireSlipHeating, LongitudinalSpeedMps = longitudinalSpeed, LateralSpeedMps = lateralSpeed,
            TreadSpeedMps = treadSpeed, SlipVelocityMps = slipVelocity, TreadTemperatureC = _tireTempC[wheel],
            AmbientC = AmbientTireTemperatureC, PatchLengthMeters = 2f * _specs.ContactPatchHalfLengthMeters,
            PatchWidthMeters = tireSettings.WidthMeters, Forward = forward, Left = left, Up = Vector3.Cross(forward, left),
            WetTarmacDepthMeters = _water is null ? _surfaceProfiles[profileBase + (int)SurfaceType.TarmacWet].WaterDepthMeters : 0f, Patch = patch
        });
        if (tireSettings.FlatSpotDepthMmPerMJ > 0f)
        {
            // Only the slip power wears the tread; the interval is the angle swept by the previous step (material angle = -wheel angle).
            float spinFrom = -_wheelSpinAngle[wheel] + _wheelSpinDelta[wheel], spinTo = -_wheelSpinAngle[wheel];
            float referenceArea = 2f * _specs.ContactPatchHalfLengthMeters * tireSettings.WidthMeters;
            _tireFlatSpot.Deposit(wheel, spinFrom, spinTo, _specs.ContactPatchHalfLengthMeters / _specs.WheelRadius(wheel < 2),
                tireSlipHeating * dt, in tireSettings, referenceArea);
        }
        float twistMoment = UpdateTreadTwist(wheel, twistDelta, relativeLoad, twistFrictionForce,
            utilization, parkedWeight, staticSpeed, dt);
        // Lateral carcass stiffness Calpha / sigma_y and longitudinal Ckappa / sigma_x.
        float lateralCarcass = cornering / (relaxationLength > 0f ? relaxationLength : BrushTireDeformation.FallbackRelaxationLengthMeters);
        float longitudinalCarcass = longitudinalSlope / MathF.Max(_specs.ContactPatchHalfLengthMeters, 0.05f);
        return new TireForces(forceX, forceY, slip, slipAngle, effectiveAngle, utilization, staticBlend * staticCoverage,
            pneumaticTrail, aligningMoment + twistMoment, twistMoment, longitudinalCarcass, lateralCarcass, lift, waterDepthMeters,
            saturation, slideSpeed);
    }
}
