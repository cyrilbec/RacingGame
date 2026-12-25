using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Systems;
using RacingGame.Physics.Track;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private const float ChassisSkin = .0006f;
    private const float ChassisSlop = .001f;
    private const float RestitutionThreshold = ChassisContactModel.RestitutionThreshold;
    private const int MaxObstacleNormals = 6;
    private const int ContactIterations = 16;
    private const int MaxSweptImpacts = 4;
    // Bodywork points higher than this above the terrain plane under the center of mass skip the query.
    private const float ProbeCullMeters = .35f;
    private const int MaxProbeRegionTriangles = 512;

    // Null in DamageMode.Off and for a vehicle without a physics.damage section: nothing is then recorded.
    private DamageModel? _damage;
    // Full mode only: the damage state of the previous step changes the wheel geometry and the tyre leaks.
    private bool _damageFull;

    private void ClearChassisStep()
    {
        _chassisContactCount = 0;
        _chassisImpulse = Vector3.Zero;
        _chassisSoilContact = false;
        ClearPendingContact(); // already applied by StepCore; a reset drops the impulses of the previous attempt
    }

    private void AdvanceChassis(float dt, Vector3 linearKick, Vector3 angularKick)
    {
        // Full mode: the spheres of the crushed zones, the nominal ones otherwise (same code path).
        ReadOnlySpan<ChassisCollisionSphere> spheres = _crushedSpheres ?? _specs.ChassisCollisionSpheres;
        Vector3 localCenterOfMass = _specs.CenterOfMassFromAxleMidpointMeters + _chassis.CenterOffset;
        if (_barriers is not ITrackChassisCollisionQuery continuous)
        {
            Vector3 start = _position;
            Quaternion startOrientation = _orientation;
            MoveChassis(new(_position, _velocity * dt, default, _orientation, _angularVelocity * dt, default), 1);
            ResolveChassisContacts(spheres, localCenterOfMass, start, startOrientation, false, false);
            return;
        }

        // The wheel and powertrain integration stays at the fixed step. Distribute the frozen
        // chassis force and torque kicks over the intervals actually advanced between impacts.
        _velocity -= linearKick;
        _angularVelocity -= angularKick;
        float remaining = 1;
        for (int impact = 0; ; impact++)
        {
            Vector3 start = _position;
            Quaternion startOrientation = _orientation;
            float duration = dt * remaining;
            ChassisMotion motion = new(start, _velocity * duration, linearKick * (remaining * duration),
                startOrientation, _angularVelocity * duration, angularKick * (remaining * duration));
            float fraction = impact < MaxSweptImpacts
                ? FindChassisImpact(continuous, spheres, localCenterOfMass, motion, impact == 0) : float.PositiveInfinity;
            bool swept = fraction <= 1;
            if (!swept) fraction = 1;
            MoveChassis(motion, fraction);
            float elapsed = remaining * fraction;
            _velocity += linearKick * elapsed;
            _angularVelocity += angularKick * elapsed;
            ResolveChassisContacts(spheres, localCenterOfMass, start, startOrientation, swept, swept && fraction > 0);
            remaining -= elapsed;
            if (!swept || remaining <= 0) break;
        }
    }

    private float FindChassisImpact(ITrackChassisCollisionQuery track, ReadOnlySpan<ChassisCollisionSphere> spheres,
        Vector3 localCenter, in ChassisMotion motion, bool includeInitialOverlap)
    {
        float first = float.PositiveInfinity;
        for (int i = 0; i < spheres.Length; i++)
        {
            Vector3 localOffset = spheres[i].CenterMeters - localCenter;
            float radius = spheres[i].RadiusMeters;
            ChassisSphereSweep sweep = new(motion.Position, motion.Travel, motion.TravelCorrection,
                Vector3.Transform(localOffset, motion.Orientation), motion.RotationTravel, motion.RotationCorrection, radius);
            if (track.TrySweepChassisSphere(in sweep, includeInitialOverlap, out float fraction) && fraction >= 0)
                first = MathF.Min(first, fraction);
            if (first == 0) break;
        }
        return first;
    }

    private void MoveChassis(in ChassisMotion motion, float fraction)
    {
        _position = motion.Position + (motion.Travel + fraction * motion.TravelCorrection) * fraction;
        Quaternion rotation = ChassisSphereSweep.RotationAt(motion.RotationTravel, motion.RotationCorrection, fraction);
        if (rotation != Quaternion.Identity)
            _orientation = Quaternion.Normalize(rotation * motion.Orientation);
    }

    private void ResolveChassisContacts(ReadOnlySpan<ChassisCollisionSphere> spheres, Vector3 localCenter,
        Vector3 start, Quaternion startOrientation, bool swept, bool obstacleImpact)
    {
        int count = 0;
        ChassisGroundProbes? probes = _specs.ChassisGroundProbes;
        int probeCount = probes?.PointsMeters.Length ?? 0;
        Span<ChassisContact> contacts = stackalloc ChassisContact[spheres.Length * (1 + MaxObstacleNormals) + probeCount];
        Span<TrackCollisionSample> obstacles = stackalloc TrackCollisionSample[MaxObstacleNormals];
        if (probes is { } bodywork)
            CollectProbeContacts(in bodywork, localCenter, start, startOrientation, contacts, ref count);
        for (int i = 0; i < spheres.Length; i++)
        {
            Vector3 localOffset = spheres[i].CenterMeters - localCenter;
            Vector3 offset = Vector3.Transform(localOffset, _orientation);
            Vector3 center = _position + offset;
            float radius = spheres[i].RadiusMeters;
            float friction = spheres[i].Friction;
            float restitution = spheres[i].Restitution;
            // Bodywork probes, when present, replace the sphere terrain contacts. Spheres keep the obstacles.
            if (probes is null && QueryChassisTerrain(in center, out TrackSurfaceSample ground) && !IsOutOfReach(in ground, center.Z))
            {
                Vector3 normal = ChassisTerrainNormal(in ground);
                float depth = radius - (center.Z - ground.HeightMeters) * normal.Z;
                if (depth > 0)
                {
                    _chassisSoilContact |= _surfaceCatalog.Get(ground.Surface).LayerDepthMeters > 0f;
                    Vector3 arm = offset - normal * radius;
                    bool impact = Vector3.Dot(VelocityAtOffset(arm), normal) < -RestitutionThreshold &&
                        WasClearOfTerrain(start + Vector3.Transform(localOffset, startOrientation), radius);
                    AddChassisContact(contacts, ref count, arm, normal, depth, ChassisSurfaceFriction(in ground, friction), impact ? restitution : 0, spheres[i].Zone, ground: true);
                }
            }

            if (_barriers is null) continue;
            float skin = swept ? ChassisSkin : 0f;
            int obstacleCount;
            if (_barriers is ITrackChassisCollisionQuery continuous)
                obstacleCount = Math.Clamp(continuous.CollectChassisContacts(in center, radius + skin, obstacles), 0, obstacles.Length);
            else
                obstacleCount = _barriers.TryQueryCollision(in center, radius, out obstacles[0]) ? 1 : 0;
            for (int obstacle = 0; obstacle < obstacleCount; obstacle++)
            {
                TrackCollisionSample sample = obstacles[obstacle];
                float lengthSquared = sample.Normal.LengthSquared();
                if (!(lengthSquared > 1e-6f) || !float.IsFinite(lengthSquared) ||
                    !(sample.PenetrationMeters > 0) || !float.IsFinite(sample.PenetrationMeters)) continue;
                Vector3 normal = Vector3.Normalize(sample.Normal);
                Vector3 arm = offset - radius * normal;
                // A swept manifold can include a surface already supporting another sphere.
                float priorRadius = swept ? MathF.Max(radius * .5f, radius - ChassisSkin) : radius;
                bool impact = (obstacleImpact || _barriers is not ITrackChassisCollisionQuery) &&
                    Vector3.Dot(VelocityAtOffset(arm), normal) < -RestitutionThreshold &&
                    !_barriers.TryQueryCollision(start + Vector3.Transform(localOffset, startOrientation), priorRadius, out _);
                AddChassisContact(contacts, ref count, arm, normal,
                    sample.PenetrationMeters - skin, ChassisContactModel.CombinedFriction(friction, sample.Friction),
                    impact ? ChassisContactModel.CombinedRestitution(restitution, sample.Restitution) : 0f, spheres[i].Zone);
            }
        }

        if (count == 0) return;
        _chassisContactCount += count;
        Span<ChassisContact> manifold = contacts[..count];
        Quaternion inverse = Quaternion.Conjugate(_orientation);
        SolveChassisVelocities(manifold, inverse);
        CorrectChassisPose(manifold, inverse);
    }

    private void CollectProbeContacts(in ChassisGroundProbes probes, Vector3 localCenter, Vector3 start,
        Quaternion startOrientation, Span<ChassisContact> contacts, ref int count)
    {
        // One sample under the center of mass bounds the points that can reach the terrain.
        bool hasPlane = QueryChassisTerrain(in _position, out TrackSurfaceSample under);
        Vector3 planeNormal = hasPlane ? NormalizedUp(under.Normal) : Vector3.UnitZ;
        Vector3 planePoint = _position with { Z = hasPlane ? under.HeightMeters : _position.Z };
        ReadOnlySpan<Vector3> points = probes.PointsMeters;
        Span<Vector3> worldPoints = stackalloc Vector3[points.Length];
        Vector2 boxMin = new(float.PositiveInfinity), boxMax = new(float.NegativeInfinity);
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 world = _position + Vector3.Transform(points[i] - localCenter, _orientation);
            worldPoints[i] = world;
            boxMin = Vector2.Min(boxMin, new(world.X, world.Y));
            boxMax = Vector2.Max(boxMax, new(world.X, world.Y));
        }
        // A probe above every terrain height under the probes' footprint cannot touch: skip its query (exact cull).
        // The probes then test only the triangles under that footprint, as the full query would (same order, same result).
        float terrainTop = float.PositiveInfinity;
        Span<int> region = stackalloc int[MaxProbeRegionTriangles];
        int regionCount = -1;
        ImportedTrack? imported = _track as ImportedTrack;
        if (imported is not null) regionCount = imported.GatherGeometryRegion(boxMin, boxMax, region, out terrainTop);
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 localOffset = points[i] - localCenter;
            Vector3 offset = Vector3.Transform(localOffset, _orientation);
            Vector3 world = worldPoints[i];
            if (world.Z > terrainTop) continue;
            if (hasPlane && Vector3.Dot(world - planePoint, planeNormal) > ProbeCullMeters) continue;
            TrackSurfaceSample ground;
            if (regionCount >= 0 ? !imported!.TryQueryGeometryRegion(region[..regionCount], in world, out ground)
                : !QueryChassisTerrain(in world, out ground)) continue;
            if (IsOutOfReach(in ground, world.Z)) continue;
            Vector3 normal = ChassisTerrainNormal(in ground);
            float depth = (ground.HeightMeters - world.Z) * normal.Z;
            if (!(depth > 0)) continue;
            _chassisSoilContact |= _surfaceCatalog.Get(ground.Surface).LayerDepthMeters > 0f;
            bool impact = Vector3.Dot(VelocityAtOffset(offset), normal) < -RestitutionThreshold &&
                WasClearOfTerrain(start + Vector3.Transform(localOffset, startOrientation), 0);
            AddChassisContact(contacts, ref count, offset, normal, depth, ChassisSurfaceFriction(in ground, probes.Friction), impact ? probes.Restitution : 0, DamageZone.Floor, ground: true);
        }
    }

    private bool QueryChassisTerrain(in Vector3 position, out TrackSurfaceSample sample) => _track is ImportedTrack imported
        ? imported.TryQueryGeometry(in position, out sample)
        : _track!.TryQuery(in position, out sample);

    // The height query is a vertical projection: under the whole terrain it still returns the surface far above. A car that fell
    // off and drifts back below the track is not touching it; taking it for a support gives impulses that end in a non finite state.
    private static bool IsOutOfReach(in TrackSurfaceSample surface, float pointZ) =>
        surface.HeightMeters - pointZ > FlatBvhTrackQuery.SurfaceReachMeters;

    private bool WasClearOfTerrain(Vector3 center, float radius) =>
        !QueryChassisTerrain(in center, out TrackSurfaceSample prior) ||
        (center.Z - prior.HeightMeters) * ChassisTerrainNormal(in prior).Z >= radius;

    // The plane of a steep curb flank can intersect a sphere well above the curb.
    // Use vertical clearance for the chassis and keep the sampled height.
    private static Vector3 ChassisTerrainNormal(in TrackSurfaceSample surface) =>
        surface.MaterialId == SurfaceMaterialId.Curb ? Vector3.UnitZ : NormalizedUp(surface.Normal);

    private static void AddChassisContact(Span<ChassisContact> contacts, ref int count, Vector3 offset,
        Vector3 normal, float depth, float friction, float restitution, DamageZone zone, bool ground = false)
    {
        ChassisContact contact = new() { Offset = offset, Normal = normal, Depth = depth, Friction = friction, Restitution = restitution, Zone = zone, Ground = ground };
        for (int i = 0; i < count; i++)
        {
            if (Vector3.DistanceSquared(offset, contacts[i].Offset) > .002f * .002f ||
                Vector3.Dot(normal, contacts[i].Normal) < StageCollisionQuery.EquivalentNormalDot) continue;
            if (depth > contacts[i].Depth) contacts[i] = contact;
            return;
        }
        contacts[count++] = contact;
    }

    private void SolveChassisVelocities(Span<ChassisContact> contacts, Quaternion inverse)
    {
        Vector3 beforeVelocity = _velocity, beforeSpin = _angularVelocity;
        bool hasClosingContact = false;
        foreach (ref ChassisContact contact in contacts)
        {
            contact.InverseNormalMass = GetInverseContactMass(contact.Offset, contact.Normal, inverse);
            float speed = Vector3.Dot(VelocityAtOffset(contact.Offset), contact.Normal);
            hasClosingContact |= speed < 0;
            contact.TargetSpeed = speed < -RestitutionThreshold ? -speed * contact.Restitution : 0;
        }
        if (!hasClosingContact) return;

        for (int iteration = 0; iteration < ContactIterations; iteration++)
        {
            float maxChange = 0;
            for (int i = 0; i < contacts.Length; i++)
            {
                // Alternating traversal reduces bias between symmetric patches.
                ref ChassisContact contact = ref contacts[(iteration & 1) == 0 ? i : contacts.Length - 1 - i];
                Vector3 velocity = VelocityAtOffset(contact.Offset);
                float normalSpeed = Vector3.Dot(velocity, contact.Normal);
                float normalImpulse = MathF.Max(0, contact.NormalImpulse + (contact.TargetSpeed - normalSpeed) / contact.InverseNormalMass);
                float change = normalImpulse - contact.NormalImpulse;
                contact.NormalImpulse = normalImpulse;
                ApplyBodyImpulse(contact.Offset, contact.Normal * change, inverse);

                velocity = VelocityAtOffset(contact.Offset);
                Vector3 tangent = velocity - Vector3.Dot(velocity, contact.Normal) * contact.Normal;
                float speed = tangent.Length();
                Vector3 next = contact.TangentImpulse;
                if (speed > 1e-5f && contact.Friction > 0)
                {
                    Vector3 direction = tangent / speed;
                    next -= direction * (speed / GetInverseContactMass(contact.Offset, direction, inverse));
                }
                float limit = contact.Friction * normalImpulse;
                float length = next.Length();
                if (length > limit) next *= limit / length;
                Vector3 tangentChange = next - contact.TangentImpulse;
                contact.TangentImpulse = next;
                ApplyBodyImpulse(contact.Offset, tangentChange, inverse);
                maxChange = MathF.Max(maxChange, MathF.Max(MathF.Abs(change), tangentChange.Length()));
            }
            if (maxChange < .001f) break;
        }

        Vector3 netImpulse = Vector3.Zero;
        double linearWork = 0, quadraticWork = 0, normalLinearWork = 0, normalQuadraticWork = 0;
        foreach (ref readonly ChassisContact contact in contacts)
        {
            Vector3 impulse = contact.Normal * contact.NormalImpulse + contact.TangentImpulse;
            netImpulse += impulse;
            Vector3 initial = beforeVelocity + Vector3.Cross(beforeSpin, contact.Offset);
            linearWork += Vector3.Dot(impulse, initial);
            quadraticWork += Vector3.Dot(impulse, VelocityAtOffset(contact.Offset) - initial);
            if (_damage is null) continue;
            Vector3 normalImpulse = contact.Normal * contact.NormalImpulse;
            normalLinearWork += Vector3.Dot(normalImpulse, initial);
            normalQuadraticWork += Vector3.Dot(normalImpulse, VelocityAtOffset(contact.Offset) - initial);
        }
        // Independent restitution targets can conflict on a manifold. Cap total impulse work at
        // zero, using the same effective mass as the solve and leaving external work outside it.
        float scale = ChassisContactModel.EnergyScale(linearWork, quadraticWork);
        if (scale < 1f)
        {
            _velocity = Vector3.Lerp(beforeVelocity, _velocity, scale);
            _angularVelocity = Vector3.Lerp(beforeSpin, _angularVelocity, scale);
        }
        _chassisImpulse += netImpulse * scale;
        NoteBodyContacts(contacts, scale, beforeVelocity, beforeSpin, inverse);
        if (_damage is not null) RecordDamage(contacts, scale, normalLinearWork, normalQuadraticWork, inverse);
    }

    /// <summary>
    /// Energy dissipated by the normal impulses of the manifold, -(s·W1 + ½·s²·W2) and at least 0, shared between the contacts
    /// in proportion to their normal impulse. The tangential impulse is recorded but never counted as crush energy.
    /// </summary>
    private void RecordDamage(ReadOnlySpan<ChassisContact> contacts, float scale, double linearWork, double quadraticWork, Quaternion inverse)
    {
        double energy = Math.Max(0, -(scale * linearWork + .5 * scale * scale * quadraticWork));
        float totalNormal = 0;
        foreach (ref readonly ChassisContact contact in contacts) totalNormal += contact.NormalImpulse;
        if (!(totalNormal > 0)) return;
        foreach (ref readonly ChassisContact contact in contacts)
            if (contact.NormalImpulse > 0)
            {
                // Normal impulse only: the friction of a long rub adds up without any shock.
                Vector3 local = Vector3.Transform(contact.Normal * (contact.NormalImpulse * scale), inverse);
                _damage!.Record(contact.Zone, contact.NormalImpulse * scale, contact.TangentImpulse.Length() * scale,
                    energy * (contact.NormalImpulse / totalNormal), local, FrontShare(Vector3.Transform(contact.Offset, inverse).X));
            }
    }

    private void CorrectChassisPose(Span<ChassisContact> contacts, Quaternion inverse)
    {
        bool needsCorrection = false;
        foreach (ref readonly ChassisContact contact in contacts) needsCorrection |= contact.Depth > ChassisSlop;
        if (!needsCorrection) return;

        Vector3 translation = Vector3.Zero, rotation = Vector3.Zero;
        for (int iteration = 0; iteration < ContactIterations; iteration++)
        {
            float maxChange = 0;
            for (int i = 0; i < contacts.Length; i++)
            {
                ref ChassisContact contact = ref contacts[(iteration & 1) == 0 ? i : contacts.Length - 1 - i];
                float displaced = Vector3.Dot(translation + Vector3.Cross(rotation, contact.Offset), contact.Normal);
                float next = MathF.Max(0, contact.PositionImpulse + (contact.Depth - ChassisSlop - displaced) / contact.InverseNormalMass);
                float change = next - contact.PositionImpulse;
                contact.PositionImpulse = next;
                if (change == 0) continue;
                Vector3 direction = Vector3.Transform(contact.Normal * change, inverse);
                Vector3 localOffset = Vector3.Transform(contact.Offset, inverse);
                var (linear, angular) = _bodyResponse.Solve(direction, Vector3.Cross(localOffset, direction));
                translation += Vector3.Transform(linear, _orientation);
                rotation += Vector3.Transform(angular, _orientation);
                maxChange = MathF.Max(maxChange, MathF.Abs(change) * contact.InverseNormalMass);
            }
            if (maxChange < .00002f) break;
        }

        float angle = rotation.Length();
        float scale = MathF.Min(1f, MathF.Min(.12f / translation.Length(), .04f / angle));
        _position += translation * scale;
        if (angle > 1e-6f)
            _orientation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(rotation / angle, angle * scale) * _orientation);
    }

    private struct ChassisContact
    {
        public Vector3 Offset, Normal, TangentImpulse;
        public float Depth, Friction, Restitution, InverseNormalMass, TargetSpeed, NormalImpulse, PositionImpulse;
        public DamageZone Zone;
        public bool Ground;
    }

    private readonly record struct ChassisMotion(Vector3 Position, Vector3 Travel, Vector3 TravelCorrection,
        Quaternion Orientation, Vector3 RotationTravel, Vector3 RotationCorrection);
}
