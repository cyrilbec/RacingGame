using System.Numerics;
using System.Runtime.InteropServices;

namespace RacingGame.Host;

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct SkidPointView
{
    public Vector3 Position;
    public Vector3 Normal;
    public float Width;
    public float Intensity01;
    public uint RibbonId;
}
