using System.Numerics;
using System.Runtime.InteropServices;

namespace RacingGame.Physics.Threading;

/// <summary>
/// Sequential little-endian writer of simulation state into a caller-owned span. In measuring mode
/// (<see cref="Measuring"/>) it only counts the bytes, which fixes <c>StateSizeBytes</c> at construction.
/// </summary>
public ref struct StateWriter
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

    /// <summary>Writes the elements of a fixed-length array (its length is not stored: the reader owns an array of the same size).</summary>
    public void WriteArray<T>(T[] values) where T : unmanaged => WriteBytes(MemoryMarshal.AsBytes(values.AsSpan()));

    /// <summary>Writes a rectangular <c>float[,]</c> in row-major order (lengths not stored).</summary>
    public void WriteMatrix(float[,] values) => WriteBytes(MemoryMarshal.AsBytes(FlatView(values)));

    internal static Span<float> FlatView(float[,] values) =>
        MemoryMarshal.CreateSpan(ref System.Runtime.CompilerServices.Unsafe.As<byte, float>(ref MemoryMarshal.GetArrayDataReference(values)), values.Length);

    /// <summary>Writes a presence flag then the value (the default value when absent, so the size does not depend on the content).</summary>
    public void WriteNullable<T>(T? value) where T : unmanaged
    {
        Write(value.HasValue);
        WriteStruct(value.GetValueOrDefault());
    }

    public void WriteStruct<T>(T value) where T : unmanaged =>
        WriteBytes(MemoryMarshal.AsBytes(new ReadOnlySpan<T>(in value)));

    private void WriteBytes(scoped ReadOnlySpan<byte> bytes)
    {
        if (!_measuring) bytes.CopyTo(_destination.Slice(_position));
        _position += bytes.Length;
    }
}

/// <summary>Reads back what <see cref="StateWriter"/> wrote, in the same order.</summary>
public ref struct StateReader
{
    private readonly ReadOnlySpan<byte> _source;
    private int _position;

    public StateReader(ReadOnlySpan<byte> source)
    {
        _source = source;
        _position = 0;
    }

    public readonly int Position => _position;

    /// <summary>Skips <paramref name="count"/> floats written by <see cref="StateWriter"/>.</summary>
    public void SkipSingles(int count) => _position += count * sizeof(float);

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

    /// <summary>Fills a fixed-length array written by <see cref="StateWriter.WriteArray{T}"/>.</summary>
    public void ReadArray<T>(T[] values) where T : unmanaged
    {
        ReadOnlySpan<byte> bytes = _source.Slice(_position, values.Length * System.Runtime.CompilerServices.Unsafe.SizeOf<T>());
        bytes.CopyTo(MemoryMarshal.AsBytes(values.AsSpan()));
        _position += bytes.Length;
    }

    /// <summary>Fills a <c>float[,]</c> written by <see cref="StateWriter.WriteMatrix"/>.</summary>
    public void ReadMatrix(float[,] values) => Read(StateWriter.FlatView(values));

    public T? ReadNullable<T>() where T : unmanaged
    {
        bool present = ReadBoolean();
        T value = ReadStruct<T>();
        return present ? value : null;
    }

    public T ReadStruct<T>() where T : unmanaged
    {
        T value = MemoryMarshal.Read<T>(_source.Slice(_position));
        _position += System.Runtime.CompilerServices.Unsafe.SizeOf<T>();
        return value;
    }
}
