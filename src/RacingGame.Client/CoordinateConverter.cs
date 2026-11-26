using System.Numerics;
using GVector3 = Godot.Vector3;
using GQuaternion = Godot.Quaternion;

namespace RacingGame.Client;

/// <summary>Converts ISO 8855 coordinates (X forward, Y left, Z up) to Godot (X right, Y up, -Z forward).</summary>
public static class CoordinateConverter
{
    public static GVector3 ToGodotPosition(Vector3 iso) => new(-iso.Y, iso.Z, -iso.X);
    public static Vector3 ToIsoPosition(GVector3 godot) => new(-godot.Z, -godot.X, godot.Y);

    public static GQuaternion ToGodotRotation(Quaternion iso)
    {
        if (iso.LengthSquared() < 1e-12f)
            return GQuaternion.Identity;

        // For System.Numerics row-vector matrices, coordinates change as vGodot = vIso * C.
        // Therefore RGodot = C^-1 * Riso * C. This preserves forward/up axes and rotation handedness.
        Matrix4x4 r = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(iso));
        Matrix4x4 c = new(0, 0, -1, 0, -1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1);
        Matrix4x4.Invert(c, out Matrix4x4 cInverse);
        Matrix4x4 converted = cInverse * r * c;
        Quaternion q = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(converted));
        return new GQuaternion(q.X, q.Y, q.Z, q.W);
    }
}
