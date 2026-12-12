using System.Numerics;

namespace RacingGame.Physics.Track;

public sealed record MobilePieceDefinition(string Id, Vector3 OffsetMeters, Vector3 HalfSizeMeters,
    float MassKg, Vector3 InertiaKgM2);

/// <summary>Validated dynamic trackside body profile, in ISO 8855 coordinates and SI units.</summary>
public sealed class MobileObjectDefinition
{
    public string Id { get; }
    public Vector3 PositionMeters { get; }
    public Vector3 Forward { get; }
    public Vector3 Up { get; }
    public Vector3 HalfSizeMeters { get; }
    public float MassKg { get; }
    public Vector3 InertiaKgM2 { get; }
    public float GroundFriction { get; }
    public float RollingResistance { get; }
    public float Restitution { get; }
    public float SleepSpeedMps { get; }
    public float SleepAngularRadPerSec { get; }
    public float SleepSeconds { get; }
    public float BreakForceNewtons { get; }
    public float BreakWindowSeconds { get; }
    public MobilePieceDefinition[] Pieces { get; }
    public string[] VisualBindings { get; }
    /// <summary>Origine du visuel depuis le centre de la boîte, dans le repère du corps (ISO 8855, mètres) ; nul si le visuel est centré.</summary>
    public Vector3 VisualOriginOffsetMeters { get; }

    public MobileObjectDefinition(string id, Vector3 positionMeters, Vector3 forward, Vector3 up,
        Vector3 halfSizeMeters, float massKg, Vector3 inertiaKgM2, float groundFriction,
        float restitution, float sleepSpeedMps, float sleepAngularRadPerSec, float sleepSeconds,
        float rollingResistance = .02f,
        float breakForceNewtons = 0, float breakWindowSeconds = 0, MobilePieceDefinition[]? pieces = null,
        string[]? visualBindings = null, Vector3? visualOriginOffsetMeters = null)
    {
        static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
        if (string.IsNullOrWhiteSpace(id) || !Finite(positionMeters) || !Finite(forward) || !Finite(up)
            || !Finite(halfSizeMeters) || !Finite(inertiaKgM2)
            || MathF.Abs(forward.LengthSquared() - 1) > .001f || MathF.Abs(up.LengthSquared() - 1) > .001f
            || MathF.Abs(Vector3.Dot(forward, up)) > .001f || halfSizeMeters.X <= 0 || halfSizeMeters.Y <= 0 || halfSizeMeters.Z <= 0
            || !float.IsFinite(massKg) || massKg <= 0 || inertiaKgM2.X <= 0 || inertiaKgM2.Y <= 0 || inertiaKgM2.Z <= 0
            || !float.IsFinite(groundFriction) || groundFriction < 0 || !float.IsFinite(rollingResistance) || rollingResistance < 0
            || !float.IsFinite(restitution) || restitution < 0 || restitution > 1
            || !float.IsFinite(sleepSpeedMps) || sleepSpeedMps < 0 || !float.IsFinite(sleepAngularRadPerSec) || sleepAngularRadPerSec < 0
            || !float.IsFinite(sleepSeconds) || sleepSeconds <= 0 || !float.IsFinite(breakForceNewtons) || breakForceNewtons < 0
            || !float.IsFinite(breakWindowSeconds) || (breakForceNewtons > 0) != (breakWindowSeconds > 0))
            throw new InvalidDataException("Invalid mobile trackside object definition.");
        pieces ??= [];
        if (breakWindowSeconds > 1 || pieces.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() != pieces.Length
            || (breakForceNewtons > 0 && (pieces.Length == 0 || MathF.Abs(pieces.Sum(x => x.MassKg) - massKg) > .001f))
            || (breakForceNewtons == 0 && pieces.Length != 0))
            throw new InvalidDataException("A breakable mobile object requires pieces that conserve its mass.");
        foreach (MobilePieceDefinition piece in pieces)
            if (string.IsNullOrWhiteSpace(piece.Id) || !Finite(piece.OffsetMeters) || !Finite(piece.HalfSizeMeters)
                || !Finite(piece.InertiaKgM2) || piece.HalfSizeMeters.X <= 0 || piece.HalfSizeMeters.Y <= 0 || piece.HalfSizeMeters.Z <= 0
                || !float.IsFinite(piece.MassKg) || piece.MassKg <= 0 || piece.InertiaKgM2.X <= 0 || piece.InertiaKgM2.Y <= 0 || piece.InertiaKgM2.Z <= 0)
                throw new InvalidDataException("Invalid mobile break piece definition.");
        Id = id; PositionMeters = positionMeters; Forward = Vector3.Normalize(forward); Up = Vector3.Normalize(up);
        HalfSizeMeters = halfSizeMeters; MassKg = massKg; InertiaKgM2 = inertiaKgM2;
        GroundFriction = groundFriction; RollingResistance = rollingResistance; Restitution = restitution; SleepSpeedMps = sleepSpeedMps;
        SleepAngularRadPerSec = sleepAngularRadPerSec; SleepSeconds = sleepSeconds;
        BreakForceNewtons = breakForceNewtons; BreakWindowSeconds = breakWindowSeconds;
        Pieces = (MobilePieceDefinition[])pieces.Clone();
        VisualBindings = visualBindings is null ? [] : (string[])visualBindings.Clone();
        Vector3 origin = visualOriginOffsetMeters ?? Vector3.Zero;
        if (!Finite(origin)) throw new InvalidDataException("Invalid visual origin offset.");
        VisualOriginOffsetMeters = origin;
    }
}
