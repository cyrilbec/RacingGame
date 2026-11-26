using System.Numerics;

namespace RacingGame.Physics.Contracts;

/// <summary>Symmetric matrix with off-diagonal entries ordered XY, XZ, YZ.</summary>
internal readonly record struct ChassisInertia(Vector3 Diagonal, Vector3 OffDiagonal)
{
    public Vector3 Apply(Vector3 vector) => new(
        Diagonal.X * vector.X + OffDiagonal.X * vector.Y + OffDiagonal.Y * vector.Z,
        OffDiagonal.X * vector.X + Diagonal.Y * vector.Y + OffDiagonal.Z * vector.Z,
        OffDiagonal.Y * vector.X + OffDiagonal.Z * vector.Y + Diagonal.Z * vector.Z);

    public bool TryInvert(out ChassisInertia inverse)
    {
        inverse = default;
        double xx = Diagonal.X, yy = Diagonal.Y, zz = Diagonal.Z;
        double xy = OffDiagonal.X, xz = OffDiagonal.Y, yz = OffDiagonal.Z;
        double a = yy * zz - yz * yz;
        double b = xx * zz - xz * xz;
        double c = xx * yy - xy * xy;
        double d = xz * yz - xy * zz;
        double e = xy * yz - xz * yy;
        double f = xy * xz - xx * yz;
        double determinant = xx * a + xy * d + xz * e;
        if (!(xx > 0 && c > 0 && determinant > 0) || !double.IsFinite(determinant)) return false;
        inverse = new(
            new((float)(a / determinant), (float)(b / determinant), (float)(c / determinant)),
            new((float)(d / determinant), (float)(e / determinant), (float)(f / determinant)));
        return IsFinite(inverse.Diagonal) && IsFinite(inverse.OffDiagonal);
    }

    internal static bool IsFinite(Vector3 vector) =>
        float.IsFinite(vector.X) && float.IsFinite(vector.Y) && float.IsFinite(vector.Z);
}
