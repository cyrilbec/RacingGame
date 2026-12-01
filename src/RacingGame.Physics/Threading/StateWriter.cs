using System.Numerics;
using System.Runtime.InteropServices;

namespace RacingGame.Physics.Threading;

/// <summary>
/// Sequential little-endian writer of simulation state into a caller-owned span. In measuring mode
/// (<see cref="Measuring"/>) it only counts the bytes, which fixes <c>StateSizeBytes</c> at construction.
/// </summary>
internal ref struct StateWriter
{
    private readonly Span<byte> _destination;
    private readonly bool _measuring;
    private int _position;

    public StateWriter(Span<byte> destination)
    {
        _destination = destination;
        _measuring = false;
        _position = 0;
    }

    private StateWriter(bool measuring)
    {
        _destination = default;
        _measuring = measuring;
        _position = 0;
    }

    /// <summary>A writer that counts the bytes without writing them.</summary>
    public static StateWriter Measuring() => new(true);

    /// <summary>Bytes written so far (or counted, in measuring mode).</summary>
    public readonly int Position => _position;

    public void Write(int value) => WriteStruct(value);
    public void Write(long value) => WriteStruct(value);
    public void Write(float value) => WriteStruct(value);
    public void Write(double value) => WriteStruct(value);
    public void Write(bool value) => WriteStruct((byte)(value ? 1 : 0));
    public void Write(Vector3 value) => WriteStruct(value);
    public void Write(Quaternion value) => WriteStruct(value);
    public void Write(ReadOnlySpan<float> values) => WriteBytes(MemoryMarshal.AsBytes(values));

    public void WriteStruct<T>(T value) where T : unmanaged =>
        WriteBytes(MemoryMarshal.AsBytes(new ReadOnlySpan<T>(in value)));

    private void WriteBytes(scoped ReadOnlySpan<byte> bytes)
    {
        if (!_measuring) bytes.CopyTo(_destination.Slice(_position));
        _position += bytes.Length;
    }
}

/// <summary>Reads back what <see cref="StateWriter"/> wrote, in the same order.</summary>
internal ref struct StateReader
{
    private readonly ReadOnlySpan<byte> _source;
    private int _position;

    public StateReader(ReadOnlySpan<byte> source)
    {
        _source = source;
        _position = 0;
    }

    public readonly int Position => _position;

    public int ReadInt32() => ReadStruct<int>();
    public long ReadInt64() => ReadStruct<long>();
    public float ReadSingle() => ReadStruct<float>();
    public double ReadDouble() => ReadStruct<double>();
    public bool ReadBoolean() => ReadStruct<byte>() != 0;
    public Vector3 ReadVector3() => ReadStruct<Vector3>();
    public Quaternion ReadQuaternion() => ReadStruct<Quaternion>();

    /// <summary>Fills <paramref name="values"/> (its length is fixed by the owner, not stored).</summary>
    public void Read(Span<float> values)
    {
        ReadOnlySpan<byte> bytes = _source.Slice(_position, values.Length * sizeof(float));
        bytes.CopyTo(MemoryMarshal.AsBytes(values));
        _position += bytes.Length;
    }

    public T ReadStruct<T>() where T : unmanaged
    {
        T value = MemoryMarshal.Read<T>(_source.Slice(_position));
        _position += System.Runtime.CompilerServices.Unsafe.SizeOf<T>();
        return value;
    }
}
