using System.Numerics;
using System.Runtime.InteropServices;

namespace RacingGame.Host;

/// <summary>Miroir de <c>rg_trackside_binding</c> (API 25) : une entrée par <see cref="SessionInfo.TracksideObjects"/>, table statique de la session.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct TracksideBindingView
{
    /// <summary>Rang de l'entrée, égal à <see cref="TracksideObjectView.BindingIndex"/>.</summary>
    public uint BindingIndex;
    /// <summary>Rang du parent, -1 pour un corps racine.</summary>
    public int ParentIndex;
    /// <summary>1 pour une barrière de pneus, 2 pour un mobile ou une pièce.</summary>
    public byte Family;
    public byte Reserved0, Reserved1, Reserved2;
    /// <summary>Nombre de clés de <see cref="VisualKeys"/>.</summary>
    public int VisualCount;
    public Vector3 ClipCenterMeters;
    public Vector3 ClipHalfSizeMeters;
    /// <summary>Tableau natif de <see cref="VisualCount"/> pointeurs vers des chaînes UTF-8 terminées par 0 ; 0 si aucune clé.</summary>
    public nint VisualKeys;
}
