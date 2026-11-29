using System.Numerics;

namespace RacingGame.Physics.Suspension;

/// <summary>Double-precision vector of the kinematic solver (tables are built once at load, never in the step).</summary>
internal readonly record struct Vec3d(double X, double Y, double Z)
{
    public static Vec3d operator +(Vec3d a, Vec3d b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3d operator -(Vec3d a, Vec3d b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3d operator -(Vec3d a) => new(-a.X, -a.Y, -a.Z);
    public static Vec3d operator *(Vec3d a, double k) => new(a.X * k, a.Y * k, a.Z * k);
    public static Vec3d operator *(double k, Vec3d a) => a * k;
    public static Vec3d operator /(Vec3d a, double k) => new(a.X / k, a.Y / k, a.Z / k);

    public static readonly Vec3d Zero = new(0, 0, 0), UnitZ = new(0, 0, 1);

    public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
    public Vec3d Normalized() => this / Length;
    public static double Dot(Vec3d a, Vec3d b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    public static Vec3d Cross(Vec3d a, Vec3d b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    public static Vec3d From(Vector3 v) => new(v.X, v.Y, v.Z);
    public Vector3 ToVector3() => new((float)X, (float)Y, (float)Z);
}

/// <summary>Rotation matrix (row-major) of the upright and of the lower arm.</summary>
internal readonly struct Rot
{
    private readonly double _m00, _m01, _m02, _m10, _m11, _m12, _m20, _m21, _m22;

    private Rot(double m00, double m01, double m02, double m10, double m11, double m12, double m20, double m21, double m22) =>
        (_m00, _m01, _m02, _m10, _m11, _m12, _m20, _m21, _m22) = (m00, m01, m02, m10, m11, m12, m20, m21, m22);

    public static readonly Rot Identity = new(1, 0, 0, 0, 1, 0, 0, 0, 1);

    /// <summary>Rodrigues rotation by the rotation vector <paramref name="w"/> (axis x angle).</summary>
    public static Rot Exp(Vec3d w)
    {
        double angle = w.Length;
        if (angle < 1e-15) return Identity;
        return Axis(w / angle, angle);
    }

    /// <summary>Rotation by <paramref name="angle"/> around the unit axis <paramref name="u"/>.</summary>
    public static Rot Axis(Vec3d u, double angle)
    {
        double c = Math.Cos(angle), s = Math.Sin(angle), t = 1 - c;
        return new(t * u.X * u.X + c, t * u.X * u.Y - s * u.Z, t * u.X * u.Z + s * u.Y,
            t * u.X * u.Y + s * u.Z, t * u.Y * u.Y + c, t * u.Y * u.Z - s * u.X,
            t * u.X * u.Z - s * u.Y, t * u.Y * u.Z + s * u.X, t * u.Z * u.Z + c);
    }

    public Vec3d Apply(Vec3d v) => new(_m00 * v.X + _m01 * v.Y + _m02 * v.Z, _m10 * v.X + _m11 * v.Y + _m12 * v.Z, _m20 * v.X + _m21 * v.Y + _m22 * v.Z);

    /// <summary>Product <c>a * b</c> (b applied first).</summary>
    public static Rot operator *(Rot a, Rot b) => new(
        a._m00 * b._m00 + a._m01 * b._m10 + a._m02 * b._m20, a._m00 * b._m01 + a._m01 * b._m11 + a._m02 * b._m21, a._m00 * b._m02 + a._m01 * b._m12 + a._m02 * b._m22,
        a._m10 * b._m00 + a._m11 * b._m10 + a._m12 * b._m20, a._m10 * b._m01 + a._m11 * b._m11 + a._m12 * b._m21, a._m10 * b._m02 + a._m11 * b._m12 + a._m12 * b._m22,
        a._m20 * b._m00 + a._m21 * b._m10 + a._m22 * b._m20, a._m20 * b._m01 + a._m21 * b._m11 + a._m22 * b._m21, a._m20 * b._m02 + a._m21 * b._m12 + a._m22 * b._m22);
}
