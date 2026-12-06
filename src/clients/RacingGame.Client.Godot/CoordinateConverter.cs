using System.Numerics;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;
using GVector3 = global::Godot.Vector3;
using GQuaternion = global::Godot.Quaternion;
using GBasis = global::Godot.Basis;

namespace RacingGame.Client.Godot;

/// <summary>Converts ISO 8855 coordinates (X forward, Y left, Z up) to Godot (X right, Y up, -Z forward).</summary>
public static class CoordinateConverter
{
    /// <summary>Columns are the images of the ISO axes X, Y, Z in Godot axes.</summary>
    public static readonly GBasis IsoAxesInGodot = new(new GVector3(0f, 0f, -1f), new GVector3(-1f, 0f, 0f), new GVector3(0f, 1f, 0f));

    public static GVector3 ToGodotPosition(Vector3 iso)
    {
        Vector3 p = ClientHost.Presentation.ToGodotPosition(iso);
        return new GVector3(p.X, p.Y, p.Z);
    }

    public static Vector3 ToIsoPosition(GVector3 godot) => ClientHost.Presentation.ToIsoPosition(new Vector3(godot.X, godot.Y, godot.Z));

    public static GQuaternion ToGodotRotation(Quaternion iso)
    {
        Quaternion q = ClientHost.Presentation.ToGodotRotation(iso);
        return new GQuaternion(q.X, q.Y, q.Z, q.W);
    }
}
