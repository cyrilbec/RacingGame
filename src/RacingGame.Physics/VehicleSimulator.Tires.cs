using System.Numerics;
using RacingGame.Physics.Contracts;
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
    // Air temperature and blanket start temperatures of the tyres (SimulationSetup.Tires).
    private float _tireAirC = 20f;
    private float _tireAirStartC = 20f;
    private float _tireRoadC = 20f;
    private int _tireGridIndex, _tirePlayerHz;   // phase de la sous-cadence thermique (SetTireSubRatePhase), 0 = joueur
    private float _tireBlanketFrontC, _tireBlanketRearC;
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
        float Saturation = 0f, float SlideSpeed = 0f, float RollingCoefficient = 0f, float BeltTangent = 0f);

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
        if (!patch.IsEmpty) { _wheelKerbCoverage[wheel] = 0f; _wheelRoadProfileCoverage[wheel] = 0f; ResetRibGround(wheel); }
        if (!TrySampleTireContact(probe, wheelForward, patch, support.TreadWeight > 0f, wheel < 2, out TrackSurfaceSample surface,
                patch.IsEmpty ? -1 : wheel) || IsOutOfReach(in surface, probe.Z))
            return 0f;
        if (!patch.IsEmpty) { _wheelRoad[wheel] = _sampledRoad; _wheelKerbCoverage[wheel] = _sampledKerbCoverage; _wheelRoadProfileCoverage[wheel] = _sampledRoadProfileCoverage; }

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
        // Hauteur de sol par bande (près d'un vibreur) : écrasement équivalent, parts de bandes et surfaces de l'empreinte.
        if (!patch.IsEmpty && _ribGround.Count[wheel] > 0) return ApplyRibLoads(wheel, -gap, normal.Z, patch);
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

    internal bool ProbeTireContact(Vector3 center, Vector3 wheelForward, bool frontAxle, out float heightMeters, out Vector3 normal)
    {
        bool hit = TrySampleTireContact(center, wheelForward, Span<TireSurface>.Empty, true, frontAxle, out TrackSurfaceSample surface);
        heightMeters = surface.HeightMeters;
        normal = surface.Normal;
        return hit;
    }

    private bool TrySampleTireContact(Vector3 center, Vector3 wheelForward, Span<TireSurface> patch, bool sampleTread,
        bool frontAxle, out TrackSurfaceSample surface, int ribWheel = -1)
    {
        float halfLength = _specs.ContactPatchHalfLengthMeters;
        float halfWidth = _specs.ContactPatchHalfWidthMeters;
        RoadProjection road = _road is null ? default : _road.Project(new(center.X, center.Y), ref _roadHint);
        _sampledRoad = road;
        float depth = SampledWaterDepth(in road);
        if (!sampleTread || (halfLength == 0f && halfWidth == 0f))
        {
            if (!_track!.TryQuery(in center, out surface)) return false;
            if (_water is not null) surface.WaterDepthMeters = depth;
            ApplyRubber(ref surface, road);
            AddSurfaceSample(patch, in surface, 1f);
            NormalizePatch(patch, 1f);
            ApplySurfaceProfiles(center, wheelForward, 0f, 0f, ref surface);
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

        // Hauteur de sol par bande (clé contactPatch.groundHeightPerRib) : les bandes remplacent les points gauche et droit, la hauteur de référence est celle de
        // la ligne centrale (avec son enveloppe longitudinale), la normale vient de cette ligne, et les surfaces de l'empreinte sont reconstruites plus tard.
        bool rib = ribWheel >= 0 && SampleRibGround(ribWheel, center, heading, samples, heights, road, depth);
        if (rib) highest = MathF.Max(heights[0], MathF.Max(heights[1], heights[2]));

        const float blendingDepth = 0.04f;
        Vector3 normal = Vector3.Zero;
        float totalWeight = 0f;
        for (int i = 0; i < (rib ? 3 : heights.Length); i++)
        {
            float weight = MathF.Max(0f, 1f - (highest - heights[i]) / blendingDepth) * (i == 0 ? 2f : 1f);
            if (weight <= 0f) continue;
            normal += samples[i].Normal * weight;
            totalWeight += weight;
            if (rib) continue;
            if (_water is not null) samples[i].WaterDepthMeters = depth;
            ApplyRubber(ref samples[i], road);
            AddSurfaceSample(patch, in samples[i], weight);
        }
        if (!rib) NormalizePatch(patch, totalWeight);
        surface.HeightMeters = highest;
        surface.Normal = normal.LengthSquared() > 1e-6f ? Vector3.Normalize(normal) : Vector3.UnitZ;
        ApplySurfaceProfiles(center, wheelForward, halfLength, halfWidth, ref surface, rib);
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
}
