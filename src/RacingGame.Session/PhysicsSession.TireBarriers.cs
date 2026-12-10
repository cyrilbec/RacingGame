using System.Numerics;
using System.Runtime.InteropServices;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

public sealed partial class PhysicsSession
{
    private TireBarrierDefinition[] _tireBarriers = [];
    private float[] _tireCompression = [];
    private TireBarrierState? _tireState;
    private readonly TireContact[] _tireContacts = new TireContact[MaxOpponents + 1];
    private readonly record struct TireContact(IChassisCollisionBody Body, Vector3 Point, float Depth, float Velocity, float InverseMass);

    /// <summary>Compression (m) in definition order, updated once per step on the simulation thread.</summary>
    public ReadOnlySpan<float> TireBarrierCompressions => _tireCompression;

    public void ConfigureTireBarriers(TireBarrierDefinition[] definitions)
    {
        if (Attempt != 0) throw new InvalidOperationException("Configure barriers before the first reset.");
        _tireBarriers = definitions.OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();
        if (_tireBarriers.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() != definitions.Length)
            throw new InvalidDataException("Duplicate tire barrier identity.");
        _tireCompression = new float[definitions.Length];
        _tireState = definitions.Length == 0 ? null : new(_tireCompression, _tireBarriers);
        RefreshTracksideBindingIds();
    }

    private void AdvanceTireBarriers()
    {
        if (_tireBarriers.Length == 0) return;
        float dt = Rate.StepDeltaSeconds;
        for (int i = 0; i < _tireBarriers.Length; i++)
        {
            TireBarrierDefinition b = _tireBarriers[i];
            int count = 0;
            AddTireContact(solver as IChassisCollisionBody, b, dt, ref count);
            for (int car = 0; car < _opponentCount; car++) AddTireContact(_opponentSolvers[car] as IChassisCollisionBody, b, dt, ref count);
            float start = _tireCompression[i], free = start * MathF.Exp(-dt / b.RecoverySeconds);
            float deepest = float.NegativeInfinity;
            for (int c = 0; c < count; c++) deepest = MathF.Max(deepest, _tireContacts[c].Depth + dt * _tireContacts[c].Velocity);
            if (deepest <= free) { _tireCompression[i] = free; continue; }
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
                float force = MathF.Max(0, b.AverageForceNewtons(start, end) + damping * compressionVelocity);
                if (depth + dt * (velocity - .5f * impulse * inverseMass) < free) force = 0;
                if (impulse > dt * force) hi = impulse; else lo = impulse;
            }
            float totalImpulse = (lo + hi) * .5f;
            for (int c = 0; c < active; c++)
                _tireContacts[c].Body.ApplyContactImpulse(_tireContacts[c].Point, totalImpulse / active * b.Normal);
            _tireCompression[i] = Math.Clamp(depth + dt * (velocity - .5f * totalImpulse * inverseMass), free, b.StrokeMeters);
        }
    }

    private void AddTireContact(IChassisCollisionBody? body, TireBarrierDefinition b, float dt, ref int count)
    {
        if (body is null) return;
        TireContact best = default;
        float deepest = float.NegativeInfinity;
        for (int sphere = 0; sphere < body.CollisionSphereCount; sphere++)
        {
            body.GetCollisionSphere(sphere, out Vector3 center, out float radius, out _, out _);
                if (!OwnsTireSupport(b, center, radius)) continue;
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

    private bool OwnsTireSupport(TireBarrierDefinition candidate, Vector3 center, float radius)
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
        foreach (TireBarrierDefinition other in _tireBarriers)
        {
            if (ReferenceEquals(candidate, other) || Vector3.Dot(candidate.Normal, other.Normal) < .99999f
                || MathF.Abs(Vector3.Dot(other.FaceMeters - candidate.FaceMeters, candidate.Normal)) > .001f) continue;
            float otherDistance = DistanceSquared(other, center);
            if (otherDistance < distance || otherDistance == distance && StringComparer.Ordinal.Compare(other.Id, candidate.Id) < 0) return false;
        }
        return true;
    }

    private sealed class TireBarrierState(float[] compression, TireBarrierDefinition[] definitions) : ISimulationStateStore
    {
        public int StateSizeBytes => compression.Length * sizeof(float);
        public void SaveState(Span<byte> destination) => compression.AsSpan().CopyTo(MemoryMarshal.Cast<byte, float>(destination));
        public void LoadState(ReadOnlySpan<byte> source)
        {
            ReadOnlySpan<float> values = MemoryMarshal.Cast<byte, float>(source)[..compression.Length];
            for (int i = 0; i < values.Length; i++)
                if (!float.IsFinite(values[i]) || values[i] < 0 || values[i] > definitions[i].StrokeMeters)
                    throw new InvalidDataException("Invalid tire barrier compression snapshot.");
            values.CopyTo(compression);
        }
    }
}
