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

/// <summary>Données variables d'une image, possédées par GameHost, valables jusqu'au Tick suivant. Tableaux préalloués.</summary>
public sealed class HostBuffers(int skidCapacity, int rubberCapacity, int waterCapacity)
{
    private readonly SkidPointView[] _skid = new SkidPointView[skidCapacity];
    private readonly byte[] _rubber = new byte[rubberCapacity];
    private readonly byte[] _water = new byte[waterCapacity];
    private int _skidCount, _rubberCount, _waterCount;

    public ReadOnlySpan<SkidPointView> SkidPoints => _skid.AsSpan(0, _skidCount);
    public ReadOnlySpan<byte> RubberBytes => _rubber.AsSpan(0, _rubberCount);
    public ReadOnlySpan<byte> WaterBytes => _water.AsSpan(0, _waterCount);

    public int SkidCapacity => _skid.Length;

    /// <summary>Zone d'écriture des points ; publier ensuite le nombre valide par <see cref="CommitSkidPoints"/>.</summary>
    public Span<SkidPointView> SkidWriteArea => _skid;
    public void CommitSkidPoints(int count) => _skidCount = Math.Clamp(count, 0, _skid.Length);

    /// <summary>Copie l'instantané ; tronqué à la capacité.</summary>
    public void SetRubber(ReadOnlySpan<byte> bytes) => _rubberCount = Copy(bytes, _rubber);
    /// <summary>Copie l'instantané de gomme : canaux RG puis débris, à la suite ; tronqué à la capacité.</summary>
    public void SetRubber(ReadOnlySpan<byte> rg8, ReadOnlySpan<byte> debris8)
    {
        int first = Copy(rg8, _rubber);
        _rubberCount = first + Copy(debris8, _rubber.AsSpan(first));
    }

    public void SetWater(ReadOnlySpan<byte> bytes) => _waterCount = Copy(bytes, _water);

    private static int Copy(ReadOnlySpan<byte> source, Span<byte> target)
    {
        int count = Math.Min(source.Length, target.Length);
        source[..count].CopyTo(target);
        return count;
    }
}
