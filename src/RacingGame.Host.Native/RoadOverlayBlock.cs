using System.Numerics;
using System.Runtime.InteropServices;
using RacingGame.Host;

namespace RacingGame.Host.Native;

/// <summary>Miroir de <c>rg_road_overlay_info</c> (rg_host.h).</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RgRoadOverlayInfo
{
    public uint StructSize;
    public int Ready, VertexCount, IndexCount;
    public Vector3* Positions;
    public Vector3* Normals;
    public Vector2* Uvs;
    public int* Indices;
    public float RoadLengthM;
    public int RubberStationCells, RubberLateralCells;
    public float RubberHalfWidthM;
    public int RubberWidth, RubberHeight, RubberFormat;
    public int WaterStationCells, WaterLateralCells;
    public float WaterHalfWidthM, WaterWetnessReferenceM;
    public int WaterWidth, WaterHeight, WaterFormat;
}

/// <summary>Copie native des quatre tableaux du maillage de la superposition ; pointeurs fixes jusqu'à <see cref="Dispose"/>.</summary>
internal sealed unsafe class RoadMeshBlock : IDisposable
{
    private RoadMeshBlock() { }

    public Vector3* Positions { get; private set; }
    public Vector3* Normals { get; private set; }
    public Vector2* Uvs { get; private set; }
    public int* Indices { get; private set; }
    public int VertexCount { get; private set; }
    public int IndexCount { get; private set; }

    public static RoadMeshBlock Build(OverlayMeshInfo mesh)
    {
        RoadMeshBlock block = new() { VertexCount = mesh.Positions.Length, IndexCount = mesh.Indices.Length };
        try
        {
            block.Positions = Copy<Vector3>(mesh.Positions);
            block.Normals = Copy<Vector3>(mesh.Normals);
            block.Uvs = Copy<Vector2>(mesh.Uvs);
            block.Indices = Copy<int>(mesh.Indices);
        }
        catch
        {
            block.Dispose();
            throw;
        }
        return block;
    }

    private static T* Copy<T>(T[] source) where T : unmanaged
    {
        T* target = (T*)NativeMemory.Alloc((nuint)source.Length, (nuint)sizeof(T));
        source.CopyTo(new Span<T>(target, source.Length));
        return target;
    }

    public void Dispose()
    {
        NativeMemory.Free(Positions);
        NativeMemory.Free(Normals);
        NativeMemory.Free(Uvs);
        NativeMemory.Free(Indices);
        Positions = null;
        Normals = null;
        Uvs = null;
        Indices = null;
    }
}
