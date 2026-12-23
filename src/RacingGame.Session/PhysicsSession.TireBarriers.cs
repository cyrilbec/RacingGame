using System.Numerics;
using System.Runtime.InteropServices;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

public sealed partial class PhysicsSession
{
    private TireBarrierDefinition[] _tireBarriers = [];
    private float[] _tireCompression = [];
    private float[] _tirePeak = [];
    private TireBarrierState? _tireState;
    private readonly TireContact[] _tireContacts = new TireContact[MaxOpponents + 1];
    private readonly record struct TireContact(IChassisCollisionBody Body, Vector3 Point, float Depth, float Velocity, float InverseMass);

    /// <summary>Banc seulement : chronomètre autour de <see cref="AdvanceTireBarriers"/> (aucune allocation), désactivé par défaut.</summary>
    internal bool MeasureTireBarrierCost { get; set; }
    internal long TireBarrierTicks { get; private set; }
    internal long TireBarrierSteps { get; private set; }

    /// <summary>Élagage (plan 114) : sphères englobantes et voisines coplanaires. Sans effet sur le résultat, au bit près ; coupé seulement par les scénarios d'empreinte.</summary>
    internal bool UseBarrierCulling { get; set; } = true;

    // Par barrière (ordre trié) : sphère englobante de sa boîte [-course, 0] et voisines coplanaires au format CSR (indices croissants).
    private Vector3[] _barrierCenters = [];
    private float[] _barrierRadii = [];
    private int[] _coplanarStart = [0];
    private int[] _coplanarIndex = [];
    // Par voiture (0 = joueur) : sphère englobante des sphères de collision, élargie du déplacement d'un pas.
    private readonly IChassisCollisionBody?[] _cullBodies = new IChassisCollisionBody?[MaxOpponents + 1];
    private readonly Vector3[] _cullCenters = new Vector3[MaxOpponents + 1];
    private readonly float[] _cullRadii = new float[MaxOpponents + 1];

    /// <summary>Compression (m) in definition order, updated once per step on the simulation thread.</summary>
    public ReadOnlySpan<float> TireBarrierCompressions => _tireCompression;

    /// <summary>Peak compression (m) of the current cycle per barrier; empty unless one barrier has hysteresis.</summary>
    internal ReadOnlySpan<float> TireBarrierPeaks => _tirePeak;

    public void ConfigureTireBarriers(TireBarrierDefinition[] definitions)
    {
        if (Attempt != 0) throw new InvalidOperationException("Configure barriers before the first reset.");
        _tireBarriers = definitions.OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();
        if (_tireBarriers.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() != definitions.Length)
            throw new InvalidDataException("Duplicate tire barrier identity.");
        _tireCompression = new float[definitions.Length];
        _tirePeak = _tireBarriers.Any(x => x.UnloadEnergyFraction > 0) ? new float[definitions.Length] : [];
        _tireState = definitions.Length == 0 ? null : new(_tireCompression, _tirePeak, _tireBarriers);
        BuildBarrierCulling();
        RefreshTracksideBindingIds();
    }

    private void BuildBarrierCulling()
    {
        int n = _tireBarriers.Length;
        _barrierCenters = new Vector3[n];
        _barrierRadii = new float[n];
        int[] start = new int[n + 1];
        List<int> index = [];
        for (int i = 0; i < n; i++)
        {
            TireBarrierDefinition b = _tireBarriers[i];
            float half = .5f * b.StrokeMeters;
            _barrierCenters[i] = b.FaceMeters - half * b.Normal;
            _barrierRadii[i] = MathF.Sqrt(b.HalfWidthMeters * b.HalfWidthMeters + b.HalfHeightMeters * b.HalfHeightMeters + half * half);
            start[i] = index.Count;
            for (int j = 0; j < n; j++) if (IsCoplanarNeighbour(b, _tireBarriers[j])) index.Add(j);
        }
        start[n] = index.Count;
        _coplanarStart = start;
        _coplanarIndex = index.ToArray();
    }

    private static bool IsCoplanarNeighbour(TireBarrierDefinition candidate, TireBarrierDefinition other) =>
        !ReferenceEquals(candidate, other) && Vector3.Dot(candidate.Normal, other.Normal) >= .99999f
        && MathF.Abs(Vector3.Dot(other.FaceMeters - candidate.FaceMeters, candidate.Normal)) <= .001f;

    private void PrepareBarrierCulling(float dt)
    {
        for (int car = 0; car <= _world.Count; car++)
        {
            IChassisCollisionBody? body = car == 0 ? solver as IChassisCollisionBody : _world.Solver(car - 1) as IChassisCollisionBody;
            _cullBodies[car] = body;
            if (body is null || body.CollisionSphereCount == 0) { _cullBodies[car] = null; continue; }
            body.GetBoundingSphere(out Vector3 center, out float reach);
            float largest = 0;
            for (int sphere = 0; sphere < body.CollisionSphereCount; sphere++)
            {
                body.GetCollisionSphere(sphere, out _, out float radius, out _, out _);
                largest = MathF.Max(largest, radius);
            }
            // Un contact exige une sphère à au plus 3 rayons de la boîte de la barrière (plan : r ; normale : course + 2r) ;
            // le déplacement d'un pas, doublé pour la rotation, et 1 m de garde couvrent la vitesse du point de contact.
            float speed = body.ContactVelocityAt(center).Length();
            _cullCenters[car] = center;
            _cullRadii[car] = reach + 3 * largest + 2 * speed * dt + 1f;
        }
    }

    private void AdvanceTireBarriers()
    {
        if (_tireBarriers.Length == 0) return;
        if (_hybridReplay is not null) SkipStaleBarrierEntries(_tick + 1);
        float dt = Rate.StepDeltaSeconds;
        bool cull = UseBarrierCulling;
        if (cull) PrepareBarrierCulling(dt);
        for (int i = 0; i < _tireBarriers.Length; i++)
        {
            if (_hybridReplay is not null && ReplayTireBarrier(i)) continue;
            TireBarrierDefinition b = _tireBarriers[i];
            int count = 0;
            if (cull)
            {
                Vector3 barrierCenter = _barrierCenters[i];
                float barrierRadius = _barrierRadii[i];
                for (int car = 0; car <= _world.Count; car++)
                {
                    if (_cullBodies[car] is not { } body) continue;
                    float reach = barrierRadius + _cullRadii[car];
                    if (Vector3.DistanceSquared(_cullCenters[car], barrierCenter) > reach * reach) continue;
                    AddTireContact(body, i, b, dt, ref count);
                }
            }
            else
            {
                AddTireContact(solver as IChassisCollisionBody, i, b, dt, ref count);
                for (int car = 0; car < _world.Count; car++) AddTireContact(_world.Solver(car) as IChassisCollisionBody, i, b, dt, ref count);
            }
            // Recording: a barrier the other cars take part in is not resolved again by the replay, it reads the outcome (the decay of a barrier none of them loads is the same bits either way).
            bool others = _hybrid is not null && HasOtherTireContact(count);
            bool hysteresis = b.UnloadEnergyFraction > 0;
            float peak = hysteresis ? _tirePeak[i] : 0;
            float start = _tireCompression[i], free = hysteresis ? b.ResidualMeters(peak) : start * MathF.Exp(-dt / b.RecoverySeconds);
            float deepest = float.NegativeInfinity;
            for (int c = 0; c < count; c++) deepest = MathF.Max(deepest, _tireContacts[c].Depth + dt * _tireContacts[c].Velocity);
            if (deepest <= free)
            {
                if (hysteresis)
                {
                    peak *= MathF.Exp(-dt / b.RecoverySeconds);
                    _tirePeak[i] = peak;
                    _tireCompression[i] = b.ResidualMeters(peak);
                }
                else _tireCompression[i] = free;
                continue;
            }
            // The curve describes a whole segment, never one spring per chassis sphere.
            // One support per car; simultaneous limiting supports share its normal load.
            int active = 0;
            float depth = 0, velocity = 0, inverseMass = 0;
            for (int c = 0; c < count; c++)
            {
                TireContact contact = _tireContacts[c];
                if (contact.Depth + dt * contact.Velocity < deepest - .0001f) continue;
                _tireContacts[active++] = contact;
                depth += contact.Depth; velocity += contact.Velocity; inverseMass += contact.InverseMass;
            }
            depth /= active; velocity /= active; inverseMass /= active * active;
            float lo = 0, hi = MathF.Max(0, velocity) / inverseMass + b.ForceNewtons(b.StrokeMeters) * dt;
            for (int iteration = 0; iteration < 24; iteration++)
            {
                float impulse = (lo + hi) * .5f;
                float end = Math.Clamp(depth + dt * (velocity - .5f * impulse * inverseMass), free, b.StrokeMeters);
                float compressionVelocity = (end - start) / dt;
                float damping = compressionVelocity >= 0 ? b.CompressionNsPerM : b.ReturnNsPerM;
                float average = hysteresis ? b.HysteresisAverageForceNewtons(start, end, peak) : b.AverageForceNewtons(start, end);
                float force = MathF.Max(0, average + damping * compressionVelocity);
                if (depth + dt * (velocity - .5f * impulse * inverseMass) < free) force = 0;
                if (impulse > dt * force) hi = impulse; else lo = impulse;
            }
            float totalImpulse = (lo + hi) * .5f;
            for (int c = 0; c < active; c++)
                _tireContacts[c].Body.ApplyContactImpulse(_tireContacts[c].Point, totalImpulse / active * b.Normal);
            _tireCompression[i] = Math.Clamp(depth + dt * (velocity - .5f * totalImpulse * inverseMass), free, b.StrokeMeters);
            if (hysteresis) _tirePeak[i] = MathF.Max(peak, _tireCompression[i]);
            if (others) RecordTireBarrier(i, active, totalImpulse / active * b.Normal);
        }
    }

    private void AddTireContact(IChassisCollisionBody? body, int barrierIndex, TireBarrierDefinition b, float dt, ref int count)
    {
        if (body is null) return;
        TireContact best = default;
        float deepest = float.NegativeInfinity;
        for (int sphere = 0; sphere < body.CollisionSphereCount; sphere++)
        {
            body.GetCollisionSphere(sphere, out Vector3 center, out float radius, out _, out _);
                if (!OwnsTireSupport(barrierIndex, b, center, radius)) continue;
                Vector3 local = center - b.FaceMeters;
                float y = Vector3.Dot(local, b.Tangent), z = Vector3.Dot(local, b.Up);
                float yOutside = y - Math.Clamp(y, -b.HalfWidthMeters, b.HalfWidthMeters);
                float zOutside = z - Math.Clamp(z, -b.HalfHeightMeters, b.HalfHeightMeters);
                float faceRadius = MathF.Sqrt(MathF.Max(0, radius * radius - yOutside * yOutside - zOutside * zOutside));
                Vector3 point = center - faceRadius * b.Normal - yOutside * b.Tangent - zOutside * b.Up;
                float velocity = -Vector3.Dot(body.ContactVelocityAt(point), b.Normal);
                float depth = faceRadius - Vector3.Dot(local, b.Normal);
                if (MathF.Abs(Vector3.Dot(local, b.Tangent)) > b.HalfWidthMeters + radius
                    || MathF.Abs(Vector3.Dot(local, b.Up)) > b.HalfHeightMeters + radius
                    || depth < -MathF.Max(0, velocity) * dt || depth > b.StrokeMeters + 2 * radius) continue;
                float inverseMass = body.InverseContactMass(point, b.Normal);
                if (!(inverseMass > 0)) continue;
                if (depth + dt * velocity > deepest)
                { deepest = depth + dt * velocity; best = new(body, point, depth, velocity, inverseMass); }
        }
        if (deepest > float.NegativeInfinity) _tireContacts[count++] = best;
    }

    private bool OwnsTireSupport(int candidateIndex, TireBarrierDefinition candidate, Vector3 center, float radius)
    {
        static float DistanceSquared(TireBarrierDefinition b, Vector3 center)
        {
            Vector3 local = center - b.FaceMeters;
            float y = MathF.Max(0, MathF.Abs(Vector3.Dot(local, b.Tangent)) - b.HalfWidthMeters);
            float z = MathF.Max(0, MathF.Abs(Vector3.Dot(local, b.Up)) - b.HalfHeightMeters);
            return y * y + z * z;
        }
        float distance = DistanceSquared(candidate, center);
        if (distance > radius * radius) return false;
        bool cull = UseBarrierCulling;
        int from = cull ? _coplanarStart[candidateIndex] : 0, to = cull ? _coplanarStart[candidateIndex + 1] : _tireBarriers.Length;
        for (int k = from; k < to; k++)
        {
            TireBarrierDefinition other = _tireBarriers[cull ? _coplanarIndex[k] : k];
            if (!cull && !IsCoplanarNeighbour(candidate, other)) continue;
            float otherDistance = DistanceSquared(other, center);
            if (otherDistance < distance || otherDistance == distance && StringComparer.Ordinal.Compare(other.Id, candidate.Id) < 0) return false;
        }
        return true;
    }

    // Compression then, only when a barrier has hysteresis, the peak of each barrier.
    private sealed class TireBarrierState(float[] compression, float[] peak, TireBarrierDefinition[] definitions) : ISimulationStateStore
    {
        public int StateSizeBytes => (compression.Length + peak.Length) * sizeof(float);
        public void SaveState(Span<byte> destination)
        {
            Span<float> target = MemoryMarshal.Cast<byte, float>(destination);
            compression.AsSpan().CopyTo(target);
            peak.AsSpan().CopyTo(target[compression.Length..]);
        }
        public void LoadState(ReadOnlySpan<byte> source)
        {
            ReadOnlySpan<float> values = MemoryMarshal.Cast<byte, float>(source)[..(compression.Length + peak.Length)];
            for (int i = 0; i < compression.Length; i++)
                if (!float.IsFinite(values[i]) || values[i] < 0 || values[i] > definitions[i].StrokeMeters)
                    throw new InvalidDataException("Invalid tire barrier compression snapshot.");
            for (int i = 0; i < peak.Length; i++)
            {
                float c = values[i], p = values[compression.Length + i];
                if (!float.IsFinite(p) || p < 0 || p > definitions[i].StrokeMeters || definitions[i].UnloadEnergyFraction > 0 && c > p)
                    throw new InvalidDataException("Invalid tire barrier peak snapshot.");
            }
            values[..compression.Length].CopyTo(compression);
            values[compression.Length..].CopyTo(peak);
        }
    }
}
