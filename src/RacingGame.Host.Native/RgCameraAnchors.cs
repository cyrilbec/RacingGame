using System.Numerics;
using System.Runtime.InteropServices;
using RacingGame.Host;

namespace RacingGame.Host.Native;

/// <summary>Miroir de <c>rg_camera_anchors</c> (rg_host.h) : jumeau à plat d'<see cref="AnchorsCommand"/>, ISO 8855, m, repère de la caisse.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct RgCameraAnchors
{
    public const uint Interior = 1, SideMirrors = 2;

    public uint StructSize;
    public uint Flags;
    public Vector3 Hood, InteriorPosition, Rear, SideMirrorLeft, SideMirrorRight, HeadOffset;
    public float HeadPitchDownRad, HeadRollLeftRad;

    /// <summary>Commande de l'hôte ; <see cref="ArgumentException"/> si une valeur lue n'est pas finie ou si un drapeau est inconnu.</summary>
    public readonly AnchorsCommand ToCommand()
    {
        if ((Flags & ~(Interior | SideMirrors)) != 0) throw new ArgumentException($"drapeaux {Flags} inconnus.");
        bool interior = (Flags & Interior) != 0, mirrors = (Flags & SideMirrors) != 0;
        Finite(Hood, "hood");
        Finite(Rear, "rear");
        Finite(HeadOffset, "head_offset");
        if (!float.IsFinite(HeadPitchDownRad) || !float.IsFinite(HeadRollLeftRad)) throw new ArgumentException("angles de tête non finis.");
        if (interior) Finite(InteriorPosition, "interior");
        if (mirrors)
        {
            Finite(SideMirrorLeft, "side_mirror_left");
            Finite(SideMirrorRight, "side_mirror_right");
        }
        return new AnchorsCommand(Hood, interior ? InteriorPosition : null, Rear, mirrors ? SideMirrorLeft : null, mirrors ? SideMirrorRight : null,
            HeadOffset, HeadPitchDownRad, HeadRollLeftRad);
    }

    private static void Finite(Vector3 v, string name)
    {
        if (!float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z)) throw new ArgumentException($"{name} non fini.");
    }
}
