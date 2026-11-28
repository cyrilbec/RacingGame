using System.Numerics;

namespace RacingGame.Physics.Suspension;

// Solver of the upright pose. The upright is a rigid body with six degrees of freedom (rotation R and translation T of its
// rest points). Six constraints close the linkage:
//   c0, c1 : upper ball joint at its rest distances from the two upper chassis pivots (a circle around the pivot axis),
//   c2, c3 : same for the lower ball joint,
//   c4     : tie rod length between its outer point and the rack end (rack displacement s along +Y),
//   c5     : wheel centre height = rest height + travel z.
// Newton iterations with an analytic Jacobian (rows: n . dT + (r x n) . w for a distance constraint, r = R p0); the pose
// derivatives follow by implicit differentiation: J dx/dz = e5, J dx/ds = n_y e4.
internal sealed partial class SuspensionKinematics
{
    private struct State
    {
        public Rot R;
        public Vec3d T;
        public static State Rest => new() { R = Rot.Identity, T = Vec3d.Zero };
    }

    private const double Tolerance = 1e-13;
    private const int MaxIterations = 60;

    private Vec3d _upperInner0, _upperInner1, _upperOuter, _lowerInner0, _lowerInner1, _lowerOuter, _tieInner, _tieOuter;
    private Vec3d _wheelCenter, _wheelAxis, _springInner, _springOuter, _antiRollOuter, _armAxis;
    private double _upperLength0, _upperLength1, _lowerLength0, _lowerLength1, _tieLength, _wheelRadius;
    private readonly double[] _jacobian = new double[36], _residual = new double[6], _work = new double[36], _step = new double[6];

    private void InitializeRestData(DoubleWishboneGeometry g)
    {
        _upperInner0 = Vec3d.From(g.UpperInner0);
        _upperInner1 = Vec3d.From(g.UpperInner1);
        _upperOuter = Vec3d.From(g.UpperOuter);
        _lowerInner0 = Vec3d.From(g.LowerInner0);
        _lowerInner1 = Vec3d.From(g.LowerInner1);
        _lowerOuter = Vec3d.From(g.LowerOuter);
        _tieInner = Vec3d.From(g.TieRodInner);
        _tieOuter = Vec3d.From(g.TieRodOuter);
        _wheelCenter = Vec3d.From(g.WheelCenter);
        _wheelAxis = Vec3d.From(g.WheelAxis).Normalized();
        _springInner = Vec3d.From(g.SpringInner);
        _springOuter = Vec3d.From(g.SpringOuter);
        _antiRollOuter = Vec3d.From(g.AntiRollOuter);
        _wheelRadius = g.WheelRadiusMeters;
        _upperLength0 = (_upperOuter - _upperInner0).Length;
        _upperLength1 = (_upperOuter - _upperInner1).Length;
        _lowerLength0 = (_lowerOuter - _lowerInner0).Length;
        _lowerLength1 = (_lowerOuter - _lowerInner1).Length;
        _tieLength = (_tieOuter - _tieInner).Length;
        _armAxis = (_lowerInner1 - _lowerInner0).Normalized();
    }

    private Vec3d Point(in State s, Vec3d rest) => s.R.Apply(rest) + s.T;

    /// <summary>Residuals and Jacobian at the current state; returns the largest residual.</summary>
    private double Evaluate(in State s, double travel, double rack)
    {
        Distance(0, s, _upperOuter, _upperInner0, _upperLength0);
        Distance(1, s, _upperOuter, _upperInner1, _upperLength1);
        Distance(2, s, _lowerOuter, _lowerInner0, _lowerLength0);
        Distance(3, s, _lowerOuter, _lowerInner1, _lowerLength1);
        Distance(4, s, _tieOuter, _tieInner + new Vec3d(0, rack, 0), _tieLength);
        Vec3d r = s.R.Apply(_wheelCenter);
        Row(5, Vec3d.UnitZ, Vec3d.Cross(r, Vec3d.UnitZ));
        _residual[5] = r.Z + s.T.Z - _wheelCenter.Z - travel;
        double worst = 0;
        for (int i = 0; i < 6; i++) worst = Math.Max(worst, Math.Abs(_residual[i]));
        return worst;
    }

    private void Distance(int row, in State s, Vec3d restPoint, Vec3d anchor, double length)
    {
        Vec3d r = s.R.Apply(restPoint), delta = r + s.T - anchor;
        double d = delta.Length;
        Vec3d n = delta / d;
        Row(row, n, Vec3d.Cross(r, n));
        _residual[row] = d - length;
    }

    private void Row(int row, Vec3d translation, Vec3d rotation)
    {
        int o = row * 6;
        _jacobian[o] = translation.X; _jacobian[o + 1] = translation.Y; _jacobian[o + 2] = translation.Z;
        _jacobian[o + 3] = rotation.X; _jacobian[o + 4] = rotation.Y; _jacobian[o + 5] = rotation.Z;
    }

    private void Converge(ref State s, double travel, double rack)
    {
        for (int iteration = 0; iteration < MaxIterations; iteration++)
        {
            if (Evaluate(s, travel, rack) < Tolerance) return;
            for (int i = 0; i < 6; i++) _step[i] = -_residual[i];
            SolveLinear(_step);
            s.T += new Vec3d(_step[0], _step[1], _step[2]);
            s.R = Rot.Exp(new Vec3d(_step[3], _step[4], _step[5])) * s.R;
        }
        if (!(Evaluate(s, travel, rack) < 1e-10))
            throw new InvalidOperationException($"cinématique de suspension : le mécanisme n'a pas de solution à débattement {travel * 1000:F1} mm, crémaillère {rack * 1000:F1} mm");
    }

    /// <summary>Solves J x = b in place (b becomes x) by Gaussian elimination with partial pivoting.</summary>
    private void SolveLinear(double[] b)
    {
        double[] a = _work;
        Array.Copy(_jacobian, a, 36);
        for (int col = 0; col < 6; col++)
        {
            int pivot = col;
            for (int row = col + 1; row < 6; row++)
                if (Math.Abs(a[row * 6 + col]) > Math.Abs(a[pivot * 6 + col])) pivot = row;
            if (Math.Abs(a[pivot * 6 + col]) < 1e-12)
                throw new InvalidOperationException("cinématique de suspension : mécanisme singulier (jacobienne dégénérée)");
            if (pivot != col)
            {
                for (int k = 0; k < 6; k++) (a[col * 6 + k], a[pivot * 6 + k]) = (a[pivot * 6 + k], a[col * 6 + k]);
                (b[col], b[pivot]) = (b[pivot], b[col]);
            }
            for (int row = col + 1; row < 6; row++)
            {
                double f = a[row * 6 + col] / a[col * 6 + col];
                if (f == 0) continue;
                for (int k = col; k < 6; k++) a[row * 6 + k] -= f * a[col * 6 + k];
                b[row] -= f * b[col];
            }
        }
        for (int row = 5; row >= 0; row--)
        {
            double sum = b[row];
            for (int k = row + 1; k < 6; k++) sum -= a[row * 6 + k] * b[k];
            b[row] = sum / a[row * 6 + row];
        }
    }

    /// <summary>Pose and derivatives at a converged state (the Jacobian of the last evaluation is current).</summary>
    private KinematicPose MakePose(State s, double rack)
    {
        Evaluate(s, 0, rack); // refresh the Jacobian at the converged state (residuals are not used here)
        Vec3d tieDelta = Point(s, _tieOuter) - (_tieInner + new Vec3d(0, rack, 0));
        double tieNy = tieDelta.Y / tieDelta.Length;

        double[] dz = new double[6], dr = new double[6];
        dz[5] = 1;
        dr[4] = tieNy;
        SolveLinear(dz);
        SolveLinear(dr);
        Vec3d dTz = new(dz[0], dz[1], dz[2]), wz = new(dz[3], dz[4], dz[5]);
        Vec3d dTr = new(dr[0], dr[1], dr[2]), wr = new(dr[3], dr[4], dr[5]);

        Vec3d center = Point(s, _wheelCenter), upper = Point(s, _upperOuter), lower = Point(s, _lowerOuter), axis = s.R.Apply(_wheelAxis);
        Vec3d Velocity(Vec3d dT, Vec3d w, Vec3d point) => dT + Vec3d.Cross(w, point - s.T);
        Vec3d centerZ = Velocity(dTz, wz, center), centerR = Velocity(dTr, wr, center);

        // Nominal contact: under the wheel centre, in the wheel plane, towards the ground.
        Vec3d Direction(Vec3d a, out double length)
        {
            Vec3d v = Vec3d.UnitZ - Vec3d.Dot(Vec3d.UnitZ, a) * a;
            length = v.Length;
            return -v / length;
        }
        Vec3d contactDirection = Direction(axis, out double vLength);
        Vec3d ContactRate(Vec3d w, Vec3d centerRate)
        {
            Vec3d da = Vec3d.Cross(w, axis);
            Vec3d dv = -Vec3d.Dot(Vec3d.UnitZ, da) * axis - Vec3d.Dot(Vec3d.UnitZ, axis) * da;
            Vec3d unit = -contactDirection; // v / |v|
            Vec3d dUnit = (dv - Vec3d.Dot(dv, unit) * unit) / vLength;
            return centerRate - dUnit * _wheelRadius;
        }

        // Lower wishbone: rotation angle about its pivot axis, from the lower ball joint.
        Vec3d Radial(Vec3d p) { Vec3d q = p - _lowerInner0; return q - Vec3d.Dot(q, _armAxis) * _armAxis; }
        Vec3d radial0 = Radial(_lowerOuter), radial = Radial(lower);
        double angle = Math.Atan2(Vec3d.Dot(_armAxis, Vec3d.Cross(radial0, radial)), Vec3d.Dot(radial0, radial));
        Vec3d tangent = Vec3d.Cross(_armAxis, radial);
        double angleRate = Vec3d.Dot(Velocity(dTz, wz, lower), tangent) / Vec3d.Dot(tangent, tangent);
        Rot arm = Rot.Axis(_armAxis, angle);
        Vec3d springOuter = _lowerInner0 + arm.Apply(_springOuter - _lowerInner0), antiRoll = _lowerInner0 + arm.Apply(_antiRollOuter - _lowerInner0);
        Vec3d springAxis = springOuter - _springInner;
        double springLength = springAxis.Length;
        double springRate = Vec3d.Dot(springAxis / springLength, Vec3d.Cross(_armAxis, springOuter - _lowerInner0)) * angleRate;
        double antiRollRate = Vec3d.Cross(_armAxis, antiRoll - _lowerInner0).Z * angleRate;

        return new KinematicPose
        {
            WheelCenter = center.ToVector3(), UpperBallJoint = upper.ToVector3(), LowerBallJoint = lower.ToVector3(), WheelAxis = axis.ToVector3(),
            Contact = (center + contactDirection * _wheelRadius).ToVector3(),
            TieRodOuter = Point(s, _tieOuter).ToVector3(), SpringOuter = springOuter.ToVector3(),
            WheelCenterPerTravel = centerZ.ToVector3(), WheelCenterPerRack = centerR.ToVector3(),
            RotationPerTravel = wz.ToVector3(), RotationPerRack = wr.ToVector3(),
            ContactPerTravel = ContactRate(wz, centerZ).ToVector3(), ContactPerRack = ContactRate(wr, centerR).ToVector3(),
            SpringLengthMeters = (float)springLength, SpringRatio = (float)-springRate, AntiRollRatio = (float)antiRollRate
        };
    }
}
