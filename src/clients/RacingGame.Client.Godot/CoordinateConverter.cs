using System.Numerics;
using GVector3 = global::Godot.Vector3;
using GQuaternion = global::Godot.Quaternion;
using GBasis = global::Godot.Basis;

namespace RacingGame.Client.Godot;

/// <summary>Converts ISO 8855 coordinates (X forward, Y left, Z up) to Godot (X right, Y up, -Z forward).</summary>
public static class CoordinateConverter
{
    /// <summary>Columns are the images of the ISO axes X, Y, Z in Godot axes.</summary>
    public static readonly GBasis IsoAxesInGodot = new(new GVector3(0f, 0f, -1f), new GVector3(-1f, 0f, 0f), new GVector3(0f, 1f, 0f));

    // For System.Numerics row-vector matrices, coordinates change as vGodot = vIso * C.
    private static readonly Matrix4x4 Change = new(0, 0, -1, 0, -1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1);

    public static GVector3 ToGodotPosition(Vector3 iso) => new(-iso.Y, iso.Z, -iso.X);

    public static Vector3 ToIsoPosition(GVector3 godot) => new(-godot.Z, -godot.X, godot.Y);

    /// <summary>RGodot = C^-1 * Riso * C: preserves forward/up axes and rotation handedness.</summary>
    public static GQuaternion ToGodotRotation(Quaternion iso)
    {
        if (iso.LengthSquared() < 1e-12f) return GQuaternion.Identity;
        Matrix4x4.Invert(Change, out Matrix4x4 inverse);
        Matrix4x4 converted = inverse * Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(iso)) * Change;
        Quaternion q = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(converted));
        return new GQuaternion(q.X, q.Y, q.Z, q.W);
    }
}
