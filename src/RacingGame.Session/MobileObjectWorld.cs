using System.Numerics;
using System.Runtime.InteropServices;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

/// <summary>Owned by the simulation thread. Cars contribute impulses before the single world update.</summary>
internal sealed partial class MobileObjectWorld : ISimulationStateStore
{
    private sealed record Body(MobileObjectDefinition Profile, Vector3 Half, Vector3 Inertia, float Mass,
        Vector3 LocalOffset, int Parent, int PieceCount, float[] History);

    private readonly Body[] _bodies;
    internal readonly MobileObjectState[] States;
    internal readonly string[] Ids;
    private readonly ITrackQuery _terrain;
    private readonly float _dt;
    private readonly float[] _normalImpulses;

    internal MobileObjectWorld(MobileObjectDefinition[] definitions, ITrackQuery terrain, SimulationRate rate)
    {
        _terrain = terrain;
        _dt = rate.StepDeltaSeconds;
        List<Body> bodies = [];
        List<string> ids = [];
        foreach (var d in definitions.OrderBy(d => d.Id, StringComparer.Ordinal))
        {
            int root = bodies.Count;
            int samples = checked((int)Math.Ceiling((double)d.BreakWindowSeconds * rate.FrequencyHz - 1e-6));
            ids.Add(d.Id);
            bodies.Add(new(d, d.HalfSizeMeters, d.InertiaKgM2, d.MassKg, default, -1, d.Pieces.Length,
                d.Pieces.Length == 0 ? [] : new float[Math.Max(1, samples)]));
            foreach (var p in d.Pieces)
            {
                ids.Add(d.Id + "/" + p.Id);
                bodies.Add(new(d, p.HalfSizeMeters, p.InertiaKgM2, p.MassKg, p.OffsetMeters, root, 0, []));
            }
        }
        if (ids.Distinct(StringComparer.Ordinal).Count() != ids.Count)
            throw new InvalidDataException("Duplicate mobile body or piece identity.");
        _bodies = bodies.ToArray();
        Ids = ids.ToArray();
        States = new MobileObjectState[_bodies.Length];
        _normalImpulses = new float[_bodies.Length];
        AllocateTouchedStorage();
        StateSizeBytes = checked(MemoryMarshal.AsBytes(States.AsSpan()).Length + _bodies.Sum(b => b.History.Length) * sizeof(float));
        AllocateGridStorage();
        Reset();
        BuildGrid();
    }

    public void Reset()
    {
        Array.Clear(_normalImpulses);
        ClearMoved();
        for (int i = 0; i < States.Length; i++)
        {
            Body b = _bodies[i];
            var d = b.Profile;
            Vector3 x = d.Forward, y = Vector3.Normalize(Vector3.Cross(d.Up, x)), z = Vector3.Cross(x, y);
            Matrix4x4 basis = new(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1);
            Quaternion orientation = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(basis));
            States[i] = new()
            {
                PositionMeters = d.PositionMeters + Vector3.Transform(b.LocalOffset, orientation),
                Orientation = orientation,
                Active = b.Parent < 0,
                Sleeping = b.Parent < 0
            };
            Array.Clear(b.History);
        }
    }

    private Vector3 InverseInertia(int i, Vector3 torque)
    {
        Quaternion q = States[i].Orientation;
        Vector3 local = Vector3.Transform(torque, Quaternion.Conjugate(q));
        return Vector3.Transform(local / _bodies[i].Inertia, q);
    }

    private Vector3 VelocityAt(int i, Vector3 arm) =>
        States[i].VelocityMps + Vector3.Cross(States[i].AngularVelocityRadPerSec, arm);

    private float InverseMassAt(int i, Vector3 arm, Vector3 normal)
    {
        Vector3 torque = Vector3.Cross(arm, normal);
        return 1f / _bodies[i].Mass + Vector3.Dot(torque, InverseInertia(i, torque));
    }

    private void Apply(int i, Vector3 arm, Vector3 impulse)
    {
        ref var state = ref States[i];
        state.VelocityMps += impulse / _bodies[i].Mass;
        state.AngularVelocityRadPerSec += InverseInertia(i, Vector3.Cross(arm, impulse));
        state.Sleeping = false;
        MarkMoved(i);
    }

    internal void Advance()
    {
        if (UseGrid) ContactPairsWithMoved();
        else
            for (int i = 0; i < States.Length; i++)
            {
                if (!States[i].Active) continue;
                for (int j = i + 1; j < States.Length; j++)
                    if (States[j].Active && !(States[i].Sleeping && States[j].Sleeping)) ContactPair(i, j);
            }
        for (int i = 0; i < States.Length; i++)
        {
            ref var s = ref States[i];
            if (!s.Active) continue;
            if (!s.Sleeping) Integrate(i);
            Body b = _bodies[i];
            if (b.History.Length == 0) continue;
            s.WindowImpulseNs += (double)_normalImpulses[i] - b.History[s.WindowCursor];
            b.History[s.WindowCursor] = _normalImpulses[i];
            s.WindowCursor = (s.WindowCursor + 1) % b.History.Length;
            s.MeanForceNewtons = (float)(s.WindowImpulseNs / b.Profile.BreakWindowSeconds);
        }
        // Splitting after integration keeps the pieces at the parent's end-of-step pose.
        for (int i = 0; i < States.Length; i++)
        {
            Body b = _bodies[i];
            if (b.PieceCount != 0 && States[i].Active && States[i].MeanForceNewtons >= b.Profile.BreakForceNewtons)
                Separate(i);
        }
        Array.Clear(_normalImpulses);
    }

    private void Separate(int root)
    {
        ref var s = ref States[root];
        Body parent = _bodies[root];
        Vector3 centroid = default;
        for (int j = root + 1; j <= root + parent.PieceCount; j++)
            centroid += _bodies[j].Mass * _bodies[j].LocalOffset / parent.Mass;

        // Match both total linear momentum and angular momentum about the piece barycentre.
        Matrix4x4 tensor = default;
        for (int j = root + 1; j <= root + parent.PieceCount; j++)
        {
            Body b = _bodies[j];
            Vector3 r = b.LocalOffset - centroid;
            tensor.M11 += b.Inertia.X + b.Mass * (r.Y * r.Y + r.Z * r.Z);
            tensor.M22 += b.Inertia.Y + b.Mass * (r.X * r.X + r.Z * r.Z);
            tensor.M33 += b.Inertia.Z + b.Mass * (r.X * r.X + r.Y * r.Y);
            tensor.M12 -= b.Mass * r.X * r.Y;
            tensor.M13 -= b.Mass * r.X * r.Z;
            tensor.M23 -= b.Mass * r.Y * r.Z;
        }
        tensor.M21 = tensor.M12; tensor.M31 = tensor.M13; tensor.M32 = tensor.M23; tensor.M44 = 1;
        Matrix4x4.Invert(tensor, out Matrix4x4 inverse);
        Quaternion local = Quaternion.Conjugate(s.Orientation);
        Vector3 linearMomentum = parent.Mass * Vector3.Transform(s.VelocityMps, local);
        Vector3 angularMomentum = parent.Inertia * Vector3.Transform(s.AngularVelocityRadPerSec, local)
            - Vector3.Cross(centroid, linearMomentum);
        Vector3 spin = Vector3.Transform(Vector3.TransformNormal(angularMomentum, inverse), s.Orientation);
        for (int j = root + 1; j <= root + parent.PieceCount; j++)
        {
            Vector3 offset = _bodies[j].LocalOffset;
            States[j] = new()
            {
                Active = true, Orientation = s.Orientation,
                PositionMeters = s.PositionMeters + Vector3.Transform(offset, s.Orientation),
                AngularVelocityRadPerSec = spin,
                VelocityMps = s.VelocityMps + Vector3.Cross(spin, Vector3.Transform(offset - centroid, s.Orientation))
            };
            MarkMoved(j);
        }
        s.Active = false;
        s.Broken = true;
    }

    public int StateSizeBytes { get; }

    public void SaveState(Span<byte> destination)
    {
        var states = MemoryMarshal.AsBytes(States.AsSpan());
        states.CopyTo(destination);
        int offset = states.Length;
        foreach (var b in _bodies)
        {
            var history = MemoryMarshal.AsBytes(b.History.AsSpan());
            history.CopyTo(destination[offset..]);
            offset += history.Length;
        }
    }

    public void LoadState(ReadOnlySpan<byte> source)
    {
        if (source.Length < StateSizeBytes) throw new InvalidDataException("Incomplete mobile object state.");
        var states = MemoryMarshal.AsBytes(States.AsSpan());
        var incoming = MemoryMarshal.Cast<byte, MobileObjectState>(source[..states.Length]);
        for (int i = 0; i < incoming.Length; i++)
        {
            var s = incoming[i];
            if (!float.IsFinite(s.PositionMeters.LengthSquared() + s.VelocityMps.LengthSquared()
                + s.AngularVelocityRadPerSec.LengthSquared() + s.Orientation.LengthSquared() + s.MeanForceNewtons + s.RestSeconds)
                || !double.IsFinite(s.WindowImpulseNs) || MathF.Abs(s.Orientation.LengthSquared() - 1) > .001f || s.WindowCursor < 0
                || s.WindowCursor >= Math.Max(1, _bodies[i].History.Length))
                throw new InvalidDataException("Invalid mobile object snapshot.");
        }
        foreach (float impulse in MemoryMarshal.Cast<byte, float>(source[states.Length..StateSizeBytes]))
            if (!float.IsFinite(impulse) || impulse < 0) throw new InvalidDataException("Invalid contact impulse history.");
        source[..states.Length].CopyTo(states);
        int offset = states.Length;
        foreach (var b in _bodies)
        {
            var history = MemoryMarshal.AsBytes(b.History.AsSpan());
            source.Slice(offset, history.Length).CopyTo(history);
            offset += history.Length;
        }
        Array.Clear(_normalImpulses);
        RebuildMoved();
    }
}
