using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Suspension;

/// <summary>Axle whose two wheels are linked: <c>SemiRigid</c> (twist beam, two coordinates and a torsion stiffness) or <c>Rigid</c>
/// (solid axle, heave and roll of an axle with its mass and inertia).</summary>
internal enum LinkedAxleKind : byte { SemiRigid, Rigid }

/// <summary>Lateral guidance of a rigid axle: Panhard rod (inclined, shifts the axle sideways with heave), Watt linkage or four-bar
/// (symmetric, no lateral shift, roll centre at the pivot height).</summary>
internal enum LateralGuidance : byte { Panhard, Watt, FourBar }

/// <summary>Parameters of a linked axle (SI units). Wheel travels <c>q</c> are compressions along the hub path, positive in bump.</summary>
internal sealed record LinkedAxleSpecs
{
    public LinkedAxleKind Kind { get; init; }
    /// <summary>Track between the two wheel centres (m).</summary>
    public float TrackMeters { get; init; } = 1.5f;
    /// <summary>Torsion stiffness of the beam, N·m per radian of twist (twist = (q_L − q_R) / track).</summary>
    public float TorsionStiffnessNmPerRad { get; init; }
    /// <summary>Largest |q_L − q_R| the beam allows (m); 0 = no stop.</summary>
    public float MaxTwistMeters { get; init; }
    /// <summary>Mass of the rigid axle (kg) and its roll inertia about its longitudinal axis (kg·m²).</summary>
    public float AxleMassKg { get; init; }
    public float AxleRollInertiaKgM2 { get; init; }
    public LateralGuidance Guidance { get; init; } = LateralGuidance.Watt;
    /// <summary>Panhard rod: end heights on the axle and on the body at rest (m) and length (m); Watt and four-bar: pivot height in <c>BodyEndHeightMeters</c>.</summary>
    public float AxleEndHeightMeters { get; init; }
    public float BodyEndHeightMeters { get; init; }
    public float RodLengthMeters { get; init; } = 1f;

    public bool IsValid() =>
        float.IsFinite(TrackMeters) && TrackMeters > .3f && float.IsFinite(TorsionStiffnessNmPerRad) && TorsionStiffnessNmPerRad >= 0f &&
        float.IsFinite(MaxTwistMeters) && MaxTwistMeters >= 0f &&
        (Kind != LinkedAxleKind.Rigid || (AxleMassKg > 0f && AxleRollInertiaKgM2 > 0f)) &&
        (Guidance != LateralGuidance.Panhard || (RodLengthMeters > MathF.Abs(BodyEndHeightMeters - AxleEndHeightMeters) + 1e-3f));
}

/// <summary>Production laws of a linked axle: torsion coupling of the two wheel coordinates, the twist stop, the roll centre and the
/// lateral shift of the guidance, and the 2×2 inverse mass matrix of a rigid axle in wheel coordinates.</summary>
internal sealed class LinkedAxle(LinkedAxleSpecs specs)
{
    public LinkedAxleSpecs Specs { get; } = specs;

    /// <summary>Force along the wheel travel on the wheel of coordinate <paramref name="q"/> opposed to <paramref name="other"/> (N): the beam
    /// resists the difference, <c>k_t (q − q_other) / t²</c>; equal and opposite on the other wheel, nil at equal travels.</summary>
    public float TorsionForce(float q, float other) => Specs.TorsionStiffnessNmPerRad * (q - other) / (Specs.TrackMeters * Specs.TrackMeters);

    /// <summary>Tangent stiffness of the torsion coupling on one wheel (N/m).</summary>
    public float TorsionTangent => Specs.TorsionStiffnessNmPerRad / (Specs.TrackMeters * Specs.TrackMeters);

    /// <summary>Energy stored by the twist (J), non negative.</summary>
    public double TorsionEnergy(float qLeft, float qRight)
    {
        double twist = (qLeft - qRight) / Specs.TrackMeters;
        return .5 * Specs.TorsionStiffnessNmPerRad * twist * twist;
    }

    /// <summary>Stop of the beam by impulse: the travel difference is brought back to the maximum, the mean (heave) is kept. Returns whether it acted.</summary>
    public bool LimitTwist(ref float qLeft, ref float qRight)
    {
        float max = Specs.MaxTwistMeters;
        if (!(max > 0f)) return false;
        float difference = qLeft - qRight;
        if (MathF.Abs(difference) <= max) return false;
        float excess = (MathF.Abs(difference) - max) * .5f * MathF.Sign(difference);
        qLeft -= excess;
        qRight += excess;
        return true;
    }

    /// <summary>Roll-centre height of the rigid axle (m): mean height of the Panhard rod ends, or the pivot height of a Watt or four-bar linkage.</summary>
    public float RollCenterHeightMeters => Specs.Guidance == LateralGuidance.Panhard
        ? .5f * (Specs.AxleEndHeightMeters + Specs.BodyEndHeightMeters) : Specs.BodyEndHeightMeters;

    /// <summary>Lateral shift of the axle for a heave of <paramref name="heaveMeters"/> (m), positive towards the body end of the rod; nil for a symmetric linkage.</summary>
    public float LateralShiftMeters(float heaveMeters)
    {
        if (Specs.Guidance != LateralGuidance.Panhard) return 0f;
        float rest = Span(0f), up = Span(heaveMeters);
        return rest - up;
    }

    private float Span(float heave)
    {
        float dh = Specs.BodyEndHeightMeters - (Specs.AxleEndHeightMeters + heave);
        return Specs.RodLengthMeters * MathF.Cos(MathF.Asin(Math.Clamp(dh / Specs.RodLengthMeters, -1f, 1f)));
    }

    /// <summary>Heave and roll of a rigid axle from its wheel coordinates (roll positive when the left wheel is higher in bump).</summary>
    public (float Heave, float Roll) ToAxleCoordinates(float qLeft, float qRight) => (.5f * (qLeft + qRight), (qLeft - qRight) / Specs.TrackMeters);

    /// <summary>The 2×2 mass matrix of the rigid axle in wheel coordinates <c>(q_L, q_R)</c>: <c>[[a, b], [b, a]]</c>, with
    /// <c>a = m/4 + I/t²</c> and <c>b = m/4 − I/t²</c>. Returns <c>(a, b)</c>.</summary>
    public (float Diagonal, float OffDiagonal) Mass()
    {
        double t2 = (double)Specs.TrackMeters * Specs.TrackMeters;
        return ((float)(Specs.AxleMassKg / 4.0 + Specs.AxleRollInertiaKgM2 / t2), (float)(Specs.AxleMassKg / 4.0 - Specs.AxleRollInertiaKgM2 / t2));
    }

    /// <summary>Inverse of the 2×2 mass matrix of the rigid axle in wheel coordinates <c>(q_L, q_R)</c>:
    /// <c>M = [[m/4 + I/t², m/4 − I/t²], [m/4 − I/t², m/4 + I/t²]]</c>. Returns the diagonal and the off-diagonal terms.</summary>
    public (float Diagonal, float OffDiagonal) InverseMass()
    {
        double t2 = (double)Specs.TrackMeters * Specs.TrackMeters, a = Specs.AxleMassKg / 4.0 + Specs.AxleRollInertiaKgM2 / t2;
        double b = Specs.AxleMassKg / 4.0 - Specs.AxleRollInertiaKgM2 / t2, det = a * a - b * b;
        return ((float)(a / det), (float)(-b / det));
    }
}
