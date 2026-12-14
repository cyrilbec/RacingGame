using System.Numerics;
using RacingGame.Physics.Components.Chassis;

namespace RacingGame.Physics.Suspension;

/// <summary>Pose of one corner of the suspension at a given travel and rack position, in the side frame (left side of the
/// vehicle geometric frame, ISO 8855; the right side is the mirror image, see <see cref="Mirrored"/>). Travel is the vertical
/// displacement of the wheel centre relative to the chassis, positive in bump; rack is the displacement of the rack along +Y.
/// Rates are per metre of travel or of rack; rotation rates are angular velocities of the upright in rad per metre.</summary>
internal struct KinematicPose
{
    public Vector3 WheelCenter, UpperBallJoint, LowerBallJoint, WheelAxis, Contact;
    /// <summary>Outer end of the tie rod (on the upright) and outer end of the coil-over (on the lower wishbone), for drawing.</summary>
    public Vector3 TieRodOuter, SpringOuter;
    public Vector3 WheelCenterPerTravel, WheelCenterPerRack, RotationPerTravel, RotationPerRack, ContactPerTravel, ContactPerRack;
    /// <summary>Length of the coil-over (m).</summary>
    public float SpringLengthMeters;
    /// <summary>Spring length shortening per metre of wheel travel (dimensionless, positive in bump).</summary>
    public float SpringRatio;
    /// <summary>Vertical travel of the anti-roll link end per metre of wheel travel.</summary>
    public float AntiRollRatio;

    /// <summary>The damper shares the coil-over points of the manifest, hence the spring ratio.</summary>
    public readonly float DamperRatio => SpringRatio;

    /// <summary>Unit kingpin axis, from the lower to the upper ball joint.</summary>
    public readonly Vector3 KingpinAxis => Vector3.Normalize(UpperBallJoint - LowerBallJoint);

    /// <summary>Camber of the wheel plane, positive when the top leans outwards (negative = top inwards).</summary>
    public readonly float CamberRadians => -MathF.Asin(Math.Clamp(WheelAxis.Z / WheelAxis.Length(), -1f, 1f));

    /// <summary>Toe angle, positive when the front of the wheel points towards the vehicle centreline.</summary>
    public readonly float ToeInRadians => MathF.Atan2(WheelAxis.X, WheelAxis.Y);

    /// <summary>Caster, positive when the top of the kingpin leans backwards (side view).</summary>
    public readonly float CasterRadians { get { Vector3 k = KingpinAxis; return MathF.Atan2(-k.X, k.Z); } }

    /// <summary>Kingpin inclination, positive when the top leans towards the centreline (front view).</summary>
    public readonly float KingpinInclinationRadians { get { Vector3 k = KingpinAxis; return MathF.Atan2(-k.Y, k.Z); } }

    /// <summary>Scrub radius: lateral distance from the kingpin axis at the ground to the contact centre, positive when the
    /// axis meets the ground inboard of the contact (the steering offset of the contract).</summary>
    public readonly float ScrubRadiusMeters
    {
        get
        {
            Vector3 k = KingpinAxis;
            float t = (Contact.Z - LowerBallJoint.Z) / k.Z;
            return Contact.Y - (LowerBallJoint.Y + t * k.Y);
        }
    }

    /// <summary>Mechanical trail: longitudinal distance from the contact centre to the kingpin axis at the ground, positive
    /// when the axis meets the ground ahead of the contact.</summary>
    public readonly float MechanicalTrailMeters
    {
        get
        {
            Vector3 k = KingpinAxis;
            float t = (Contact.Z - LowerBallJoint.Z) / k.Z;
            return LowerBallJoint.X + t * k.X - Contact.X;
        }
    }

    /// <summary>Front-view instant centre of the upright (point of the YZ plane where its velocity vanishes), from the rates
    /// per travel. False when the upright translates (no rotation about the X axis).</summary>
    public readonly bool TryFrontViewInstantCenter(out float y, out float z)
    {
        float wx = RotationPerTravel.X;
        if (MathF.Abs(wx) < 1e-6f) { y = z = float.NaN; return false; }
        // v = wx * (X x (P - IC)) : vy = -wx (Pz - ICz), vz = wx (Py - ICy)
        z = WheelCenter.Z + WheelCenterPerTravel.Y / wx;
        y = WheelCenter.Y - WheelCenterPerTravel.Z / wx;
        return true;
    }

    /// <summary>Roll centre height by the classical construction (front view): the line from the contact patch through the
    /// instant centre meets the vehicle centreline. False when there is no finite intersection.</summary>
    public readonly bool TryRollCenterHeight(out float heightMeters)
    {
        heightMeters = float.NaN;
        if (!TryFrontViewInstantCenter(out float iy, out float iz)) return false;
        float dy = iy - Contact.Y;
        if (MathF.Abs(dy) < 1e-6f) return false;
        heightMeters = Contact.Z + -Contact.Y / dy * (iz - Contact.Z);
        return true;
    }

    /// <summary>Tangent of the side-view angle of the contact patch path: the line from the contact patch to the side-view instant
    /// centre is normal to the patch velocity, so it leans by <c>atan(vx / vz)</c> from the horizontal. Positive when the patch moves
    /// rearwards in bump (an instant centre behind and above the patch: anti-squat on a driven axle).</summary>
    public readonly float SideViewTangent => -ContactPerTravel.X / ContactPerTravel.Z;

    /// <summary>Anti-squat fraction of a driven axle (rear traction) : <c>tan ε × (l / h)</c>, with ε the side-view angle of the patch path,
    /// the wheelbase and the height of the centre of gravity. Anti-dive of a braked axle is the same value times its brake share,
    /// the sign being that of the front-axle convention (<c>VerticalDynamics.AntiDive</c>).</summary>
    public readonly float AntiSquat(float wheelbaseMeters, float centerOfGravityHeightMeters) =>
        SideViewTangent * wheelbaseMeters / centerOfGravityHeightMeters;

    /// <summary>Anti-dive (or anti-squat of a driven axle with <paramref name="brakeShare"/> = 1) of this corner : the outboard brake or
    /// driveshaft reacts on the upright, hence through the links, the inboard one on the chassis and loses the part
    /// <c>tan ε × (r / h) × share</c> (<see cref="Components.Chassis.VerticalDynamics.AntiDiveInboard"/>).</summary>
    public readonly float AntiDive(float wheelbaseMeters, float centerOfGravityHeightMeters, float brakeShare, bool inboard, float wheelRadiusMeters)
    {
        double epsilon = Math.Atan(SideViewTangent);
        return (float)(inboard
            ? Components.Chassis.VerticalDynamics.AntiDiveInboard(epsilon, wheelbaseMeters, centerOfGravityHeightMeters, brakeShare, wheelRadiusMeters)
            : Components.Chassis.VerticalDynamics.AntiDive(epsilon, wheelbaseMeters, centerOfGravityHeightMeters, brakeShare));
    }

    /// <summary>Vertical force that the links add to the suspension (N, positive upwards on the chassis) for a force <c>F</c> along +Y at the
    /// contact patch of this wheel, by virtual work along the path of the patch: <c>F v_y / v_z</c>. The two wheels of an axle carry
    /// opposite values (nil sum); with a roll centre <c>h</c> and a track <c>t</c> each carries <c>F_axle h / t</c> for an axle force shared by
    /// two wheels.</summary>
    public readonly float JackingForce(float contactLateralForceNewtons) =>
        contactLateralForceNewtons * ContactPerTravel.Y / ContactPerTravel.Z;

    /// <summary>Same corner on the opposite side of the vehicle (Y reflected; rotation rates are pseudo-vectors).</summary>
    public readonly KinematicPose Mirrored() => this with
    {
        WheelCenter = FlipY(WheelCenter), UpperBallJoint = FlipY(UpperBallJoint), LowerBallJoint = FlipY(LowerBallJoint),
        WheelAxis = FlipY(WheelAxis), Contact = FlipY(Contact), TieRodOuter = FlipY(TieRodOuter), SpringOuter = FlipY(SpringOuter),
        WheelCenterPerTravel = FlipY(WheelCenterPerTravel), WheelCenterPerRack = FlipY(WheelCenterPerRack),
        ContactPerTravel = FlipY(ContactPerTravel), ContactPerRack = FlipY(ContactPerRack),
        RotationPerTravel = FlipPseudoY(RotationPerTravel), RotationPerRack = FlipPseudoY(RotationPerRack)
    };

    private static Vector3 FlipY(Vector3 v) => new(v.X, -v.Y, v.Z);
    private static Vector3 FlipPseudoY(Vector3 v) => new(-v.X, v.Y, -v.Z);

    /// <summary>Bilinear blend of four nodes: <paramref name="a"/> (0,0), <paramref name="b"/> (0,1), <paramref name="c"/> (1,0),
    /// <paramref name="d"/> (1,1) in (travel, rack) cell coordinates. Axes are renormalised; no allocation.</summary>
    internal static void Blend(in KinematicPose a, in KinematicPose b, in KinematicPose c, in KinematicPose d, float wt, float wr, out KinematicPose p)
    {
        p.WheelCenter = Bi(a.WheelCenter, b.WheelCenter, c.WheelCenter, d.WheelCenter, wt, wr);
        p.UpperBallJoint = Bi(a.UpperBallJoint, b.UpperBallJoint, c.UpperBallJoint, d.UpperBallJoint, wt, wr);
        p.LowerBallJoint = Bi(a.LowerBallJoint, b.LowerBallJoint, c.LowerBallJoint, d.LowerBallJoint, wt, wr);
        p.WheelAxis = Vector3.Normalize(Bi(a.WheelAxis, b.WheelAxis, c.WheelAxis, d.WheelAxis, wt, wr));
        p.Contact = Bi(a.Contact, b.Contact, c.Contact, d.Contact, wt, wr);
        p.TieRodOuter = Bi(a.TieRodOuter, b.TieRodOuter, c.TieRodOuter, d.TieRodOuter, wt, wr);
        p.SpringOuter = Bi(a.SpringOuter, b.SpringOuter, c.SpringOuter, d.SpringOuter, wt, wr);
        p.WheelCenterPerTravel = Bi(a.WheelCenterPerTravel, b.WheelCenterPerTravel, c.WheelCenterPerTravel, d.WheelCenterPerTravel, wt, wr);
        p.WheelCenterPerRack = Bi(a.WheelCenterPerRack, b.WheelCenterPerRack, c.WheelCenterPerRack, d.WheelCenterPerRack, wt, wr);
        p.RotationPerTravel = Bi(a.RotationPerTravel, b.RotationPerTravel, c.RotationPerTravel, d.RotationPerTravel, wt, wr);
        p.RotationPerRack = Bi(a.RotationPerRack, b.RotationPerRack, c.RotationPerRack, d.RotationPerRack, wt, wr);
        p.ContactPerTravel = Bi(a.ContactPerTravel, b.ContactPerTravel, c.ContactPerTravel, d.ContactPerTravel, wt, wr);
        p.ContactPerRack = Bi(a.ContactPerRack, b.ContactPerRack, c.ContactPerRack, d.ContactPerRack, wt, wr);
        p.SpringLengthMeters = Bi(a.SpringLengthMeters, b.SpringLengthMeters, c.SpringLengthMeters, d.SpringLengthMeters, wt, wr);
        p.SpringRatio = Bi(a.SpringRatio, b.SpringRatio, c.SpringRatio, d.SpringRatio, wt, wr);
        p.AntiRollRatio = Bi(a.AntiRollRatio, b.AntiRollRatio, c.AntiRollRatio, d.AntiRollRatio, wt, wr);
    }

    private static float Bi(float a, float b, float c, float d, float wt, float wr)
    {
        float near = a + (b - a) * wr, far = c + (d - c) * wr;
        return near + (far - near) * wt;
    }

    private static Vector3 Bi(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float wt, float wr)
    {
        Vector3 near = a + (b - a) * wr, far = c + (d - c) * wr;
        return near + (far - near) * wt;
    }
}
