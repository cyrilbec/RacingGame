using System.Buffers.Binary;
using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Race.Protocol;

/// <summary>Écrit en petit-boutiste dans un tampon fourni ; un débordement met <see cref="Failed"/> sans lever d'exception (aucune allocation).</summary>
internal ref struct WireWriter(Span<byte> buffer)
{
    private readonly Span<byte> _buffer = buffer;

    public int Position { get; private set; }

    public bool Failed { get; private set; }

    private Span<byte> Take(int size)
    {
        if (Failed || size > _buffer.Length - Position) { Failed = true; return default; }
        Span<byte> span = _buffer.Slice(Position, size);
        Position += size;
        return span;
    }

    public void Byte(byte value) { Span<byte> s = Take(1); if (!s.IsEmpty) s[0] = value; }
    public void Bool(bool value) => Byte(value ? (byte)1 : (byte)0);
    public void Int32(int value) { Span<byte> s = Take(4); if (!s.IsEmpty) BinaryPrimitives.WriteInt32LittleEndian(s, value); }
    public void UInt32(uint value) { Span<byte> s = Take(4); if (!s.IsEmpty) BinaryPrimitives.WriteUInt32LittleEndian(s, value); }
    public void Int64(long value) { Span<byte> s = Take(8); if (!s.IsEmpty) BinaryPrimitives.WriteInt64LittleEndian(s, value); }
    public void Single(float value) { Span<byte> s = Take(4); if (!s.IsEmpty) BinaryPrimitives.WriteInt32LittleEndian(s, BitConverter.SingleToInt32Bits(value)); }
    public void Vector3(in Vector3 v) { Single(v.X); Single(v.Y); Single(v.Z); }
    public void Vector4(in Vector4 v) { Single(v.X); Single(v.Y); Single(v.Z); Single(v.W); }
    public void Quaternion(in Quaternion q) { Single(q.X); Single(q.Y); Single(q.Z); Single(q.W); }

    public void Zones(in DamageZoneValues zones)
    {
        for (int i = 0; i < DamageZoneValues.Length; i++) Single(zones[i]);
    }

    public void Bytes(ReadOnlySpan<byte> bytes)
    {
        Span<byte> s = Take(bytes.Length);
        if (!s.IsEmpty) bytes.CopyTo(s);
    }
}

/// <summary>Lit ce que <see cref="WireWriter"/> écrit ; une lecture au-delà de la fin met <see cref="Truncated"/> et rend des zéros.</summary>
internal ref struct WireReader(ReadOnlySpan<byte> buffer)
{
    private readonly ReadOnlySpan<byte> _buffer = buffer;

    public int Position { get; private set; }

    public bool Truncated { get; private set; }

    /// <summary>Un booléen n'était ni 0 ni 1.</summary>
    public bool BadBool { get; private set; }

    public readonly int Remaining => _buffer.Length - Position;

    private ReadOnlySpan<byte> Take(int size)
    {
        if (Truncated || size > _buffer.Length - Position) { Truncated = true; return default; }
        ReadOnlySpan<byte> span = _buffer.Slice(Position, size);
        Position += size;
        return span;
    }

    public byte Byte() { ReadOnlySpan<byte> s = Take(1); return s.IsEmpty ? (byte)0 : s[0]; }

    public bool Bool()
    {
        byte value = Byte();
        if (value > 1) BadBool = true;
        return value == 1;
    }

    public int Int32() { ReadOnlySpan<byte> s = Take(4); return s.IsEmpty ? 0 : BinaryPrimitives.ReadInt32LittleEndian(s); }
    public uint UInt32() { ReadOnlySpan<byte> s = Take(4); return s.IsEmpty ? 0 : BinaryPrimitives.ReadUInt32LittleEndian(s); }
    public long Int64() { ReadOnlySpan<byte> s = Take(8); return s.IsEmpty ? 0 : BinaryPrimitives.ReadInt64LittleEndian(s); }
    public float Single() { ReadOnlySpan<byte> s = Take(4); return s.IsEmpty ? 0f : BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(s)); }
    public Vector3 Vector3() => new(Single(), Single(), Single());
    public Vector4 Vector4() => new(Single(), Single(), Single(), Single());
    public Quaternion Quaternion() => new(Single(), Single(), Single(), Single());

    public DamageZoneValues Zones()
    {
        DamageZoneValues zones = default;
        for (int i = 0; i < DamageZoneValues.Length; i++) zones[i] = Single();
        return zones;
    }

    /// <summary>Vue sur les <paramref name="count"/> octets suivants ; vide (et <see cref="Truncated"/>) s'il n'y en a pas assez.</summary>
    public ReadOnlySpan<byte> Bytes(int count) => Take(count);
}
