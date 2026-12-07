using System.Numerics;

namespace RacingGame.Host.Presentation;

/// <summary>
/// Plush on a string hung from the interior mirror: a spherical pendulum whose string only works in tension (distance ≤ L).
/// Axes are those of the vehicle model: +X right, +Y up, +Z backwards; the pivot is the origin. The apparent gravity is
/// <c>−specificForce</c>, so at rest the plush hangs straight down. When the vertical force drops towards 0 g the string
/// goes slack and the plush flies free until it is caught by a partly inelastic jerk. The plush also turns on itself
/// (<see cref="TwistRad"/>) on a weak torsion spring and squashes softly against the contacts (<see cref="Squash"/>).
/// Terms of the yaw rate are not added: the specific force already carries the lateral load and the pivot is a few
/// decimetres from the centre of rotation, so they would only add couplings below the plush's own motion.
/// </summary>
public sealed class KeychainPendulumDynamics : IKeychainDynamics
{
    private const int MaxSubsteps = 120;

    private readonly KeychainPendulumSettings _settings;
    // Tableaux (et non IReadOnlyList) pour les parcours : un foreach par l'interface alloue un énumérateur à chaque sous-pas.
    private readonly KeychainPlane[] _planes;
    private readonly KeychainBox[] _boxes;
    private readonly float _dragPerSecond, _contactStiffness, _contactDamping, _twistStiffness, _twistDamping;
    private Vector3 _specificForceMemory;
    private float _twistVelocity;
    private float _squash;

    /// <param name="planes">Half-spaces the plush must stay in (windscreen), in the pivot frame.</param>
    /// <param name="boxes">Boxes the plush must stay out of (mirror body), in the pivot frame.</param>
    public KeychainPendulumDynamics(KeychainPendulumSettings? settings = null, IReadOnlyList<KeychainPlane>? planes = null,
        IReadOnlyList<KeychainBox>? boxes = null)
    {
        _settings = settings ?? new KeychainPendulumSettings();
        _settings.Validate();
        _planes = [.. (planes ?? []).Select(p => p with { Normal = Vector3.Normalize(p.Normal) })];
        _boxes = [.. boxes ?? []];
        _dragPerSecond = _settings.DampingNsPerM / _settings.MassKg;
        _contactStiffness = _settings.ContactStiffnessNPerM / _settings.MassKg;
        _contactDamping = _settings.ContactDampingNsPerM / _settings.MassKg;
        float omega = 2f * MathF.PI / _settings.TwistPeriodSeconds;
        _twistStiffness = omega * omega;
        _twistDamping = 2f * _settings.TwistDampingRatio * omega;
        Reset();
    }

    public IReadOnlyList<KeychainPlane> Planes => _planes;
    public IReadOnlyList<KeychainBox> Boxes => _boxes;

    /// <summary>Centre of the plush relative to the pivot (m).</summary>
    public Vector3 PositionMeters { get; private set; }
    /// <summary>Velocity of the plush relative to the vehicle (m/s).</summary>
    public Vector3 VelocityMps { get; private set; }
    /// <summary>Angle of the twist of the string (rad).</summary>
    public float TwistRad { get; private set; }
    /// <summary>Distance from the pivot to the plush (m); never more than the string length but for rounding.</summary>
    public float DistanceMeters => PositionMeters.Length();
    /// <summary>Unit vector from the pivot to the plush.</summary>
    public Vector3 Direction => DistanceMeters > 1e-6f ? PositionMeters / DistanceMeters : -Vector3.UnitY;
    /// <summary>How slack the string is, 0 (taut) to 1 (plush at the pivot).</summary>
    public float Slackness => Math.Clamp(1f - DistanceMeters / _settings.LengthMeters, 0f, 1f);
    /// <summary>True when the string is stretched at its full length.</summary>
    public bool IsTaut => _settings.LengthMeters - DistanceMeters < 1e-4f * _settings.LengthMeters;
    /// <summary>Squash of the plush against a contact, 0 (none) to <see cref="KeychainPendulumSettings.MaxSquash"/>.</summary>
    public float Squash => _squash;
    public float LengthMeters => _settings.LengthMeters;

    /// <summary>Hangs the plush straight down, motionless and untwisted.</summary>
    public void Reset()
    {
        PositionMeters = new Vector3(0f, -_settings.LengthMeters, 0f);
        VelocityMps = Vector3.Zero;
        TwistRad = 0f;
        _twistVelocity = 0f;
        _squash = 0f;
        _specificForceMemory = new Vector3(0f, 9.81f, 0f);
    }

    /// <param name="dt">Display step (s).</param>
    /// <param name="specificForce">Specific force of the chassis in the model axes (m/s²); (0, 9.81, 0) at rest.</param>
    public void Step(float dt, Vector3 specificForce)
    {
        if (!float.IsFinite(dt) || dt <= 0f) return;
        if (!IsFinite(specificForce))
        {
            Reset();
            return;
        }
        float max = _settings.MaxAccelerationMps2;
        Vector3 force = Vector3.Clamp(specificForce, new Vector3(-max), new Vector3(max));
        int count = Math.Clamp((int)MathF.Ceiling(dt / _settings.SubstepSeconds), 1, MaxSubsteps);
        float h = MathF.Min(dt, count * _settings.SubstepSeconds) / count;
        for (int i = 0; i < count; i++) Substep(h, force);
        _specificForceMemory = force;
    }

    private void Substep(float h, Vector3 force)
    {
        Vector3 position = PositionMeters, velocity = VelocityMps;
        Vector3 acceleration = -force - _dragPerSecond * velocity;
        float squash = 0f;
        acceleration += ContactAcceleration(position, velocity, ref squash);
        velocity += acceleration * h;
        position += velocity * h;

        // A string only pulls: beyond its length the plush is put back on the sphere and loses its outward speed, with a small bounce.
        float distance = position.Length();
        if (distance > _settings.LengthMeters)
        {
            Vector3 direction = position / distance;
            position = direction * _settings.LengthMeters;
            float radial = Vector3.Dot(velocity, direction);
            if (radial > 0f)
            {
                float restitution = radial > _settings.StringBounceThresholdMps ? _settings.StringRestitution : 0f;
                velocity -= (1f + restitution) * radial * direction;
            }
        }
        position = KeepOutOfContacts(position, ref velocity);
        // Contacts may have pushed it back inside the sphere only; keep the length bound after the push as well.
        distance = position.Length();
        if (distance > _settings.LengthMeters) position *= _settings.LengthMeters / distance;

        PositionMeters = position;
        VelocityMps = velocity;
        _squash = MathF.Max(squash, _squash * (1f - MathF.Min(1f, 30f * h))); // quick to squash, quick to recover
        StepTwist(h, force, position, velocity);
    }

    private void StepTwist(float h, Vector3 force, Vector3 position, Vector3 velocity)
    {
        float distance = position.Length();
        if (distance < 1e-6f) return;
        Vector3 n = position / distance;
        (Vector3 e1, Vector3 e2) = TwistFrame(n);
        float angle = TwistRad + _settings.TwistOffsetPhaseRad;
        Vector3 offset = e1 * MathF.Cos(angle) + e2 * MathF.Sin(angle);
        Vector3 offsetNormal = Vector3.Cross(n, offset);
        Vector3 tangential = force - Vector3.Dot(force, n) * n;
        Vector3 swing = Vector3.Cross(position, velocity) / (distance * distance);
        float torque = _settings.TwistForceGain * Vector3.Dot(offsetNormal, tangential) + _settings.TwistSwingGain * Vector3.Dot(swing, offset);
        float acceleration = torque - _twistStiffness * TwistRad - _twistDamping * _twistVelocity;
        _twistVelocity = Math.Clamp(_twistVelocity + acceleration * h, -8f, 8f);
        float twist = TwistRad + _twistVelocity * h;
        float limit = _settings.MaxTwistRad;
        if (MathF.Abs(twist) > limit)
        {
            twist = MathF.CopySign(limit, twist);
            _twistVelocity = 0f;
        }
        TwistRad = twist;
    }

    /// <summary>Orthonormal basis (e1, e2) of the plane across the string, the reference for the zero twist; shared with the presentation.</summary>
    public static (Vector3 E1, Vector3 E2) TwistFrame(Vector3 direction)
    {
        Vector3 reference = MathF.Abs(direction.X) > 0.9f ? Vector3.UnitZ : Vector3.UnitX;
        Vector3 e1 = Vector3.Normalize(reference - Vector3.Dot(reference, direction) * direction);
        return (e1, Vector3.Cross(direction, e1));
    }

    private Vector3 ContactAcceleration(Vector3 position, Vector3 velocity, ref float squash)
    {
        float radius = _settings.ContactRadiusMeters;
        Vector3 total = Vector3.Zero;
        foreach (KeychainPlane plane in _planes)
        {
            float depth = radius - Vector3.Dot(position - plane.Point, plane.Normal);
            if (depth > 0f) total += Push(plane.Normal, depth, velocity, ref squash);
        }
        foreach (KeychainBox box in _boxes)
        {
            Vector3 closest = Vector3.Clamp(position, box.Min, box.Max);
            Vector3 delta = position - closest;
            float distance = delta.Length();
            if (distance >= radius) continue;
            if (distance > 1e-6f) total += Push(delta / distance, radius - distance, velocity, ref squash);
            else
            {
                (Vector3 normal, float gap) = BoxExit(position, box);
                total += Push(normal, radius + gap, velocity, ref squash);
            }
        }
        return total;
    }

    private Vector3 Push(Vector3 normal, float depth, Vector3 velocity, ref float squash)
    {
        squash = MathF.Max(squash, MathF.Min(_settings.MaxSquash, _settings.MaxSquash * depth / (0.6f * _settings.ContactRadiusMeters)));
        // Spring and damper along the normal; a contact never pulls the plush back.
        float along = _contactStiffness * depth - _contactDamping * Vector3.Dot(velocity, normal);
        return MathF.Max(along, 0f) * normal;
    }

    /// <summary>Last resort against tunnelling: puts the centre back on the allowed side and cancels the speed that goes through.</summary>
    private Vector3 KeepOutOfContacts(Vector3 position, ref Vector3 velocity)
    {
        foreach (KeychainPlane plane in _planes)
        {
            float distance = Vector3.Dot(position - plane.Point, plane.Normal);
            if (distance >= 0f) continue;
            position -= distance * plane.Normal;
            float into = Vector3.Dot(velocity, plane.Normal);
            if (into < 0f) velocity -= into * plane.Normal;
        }
        foreach (KeychainBox box in _boxes)
        {
            if (position.X <= box.Min.X || position.X >= box.Max.X || position.Y <= box.Min.Y || position.Y >= box.Max.Y ||
                position.Z <= box.Min.Z || position.Z >= box.Max.Z)
                continue;
            (Vector3 normal, float depth) = BoxExit(position, box);
            position += normal * depth;
            float into = Vector3.Dot(velocity, normal);
            if (into < 0f) velocity -= into * normal;
        }
        return position;
    }

    /// <summary>Unit axis along which a point inside the box leaves it the soonest, and the distance to travel.</summary>
    private static (Vector3 Normal, float Gap) BoxExit(Vector3 p, KeychainBox box)
    {
        Span<float> gaps = [p.X - box.Min.X, box.Max.X - p.X, p.Y - box.Min.Y, box.Max.Y - p.Y, p.Z - box.Min.Z, box.Max.Z - p.Z];
        int best = 0;
        for (int i = 1; i < gaps.Length; i++) if (gaps[i] < gaps[best]) best = i;
        Vector3 normal = best switch
        {
            0 => -Vector3.UnitX, 1 => Vector3.UnitX, 2 => -Vector3.UnitY, 3 => Vector3.UnitY, 4 => -Vector3.UnitZ, _ => Vector3.UnitZ
        };
        return (normal, MathF.Max(gaps[best], 0f));
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
