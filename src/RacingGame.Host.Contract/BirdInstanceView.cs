using System.Numerics;
using System.Runtime.InteropServices;

namespace RacingGame.Host;

/// <summary>Un oiseau à dessiner (plan 64), position et orientation dans le repère du moteur (Godot m, Unreal cm).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct BirdInstanceView
{
    public Vector3 Position;
    public Quaternion Orientation;
    public float Scale;
    public float FlapPhase01;
    public float FlapAmplitude01;
    public float Head01;
    /// <summary>Indice dans <see cref="BirdSceneInfo.Species"/>.</summary>
    public byte Species;
    /// <summary>0 posé, 1 en vol.</summary>
    public byte Mesh;
    /// <summary>Niveau de détail 0 ou 1, décidé par l'hôte.</summary>
    public byte Lod;
    public byte Reserved;
}
