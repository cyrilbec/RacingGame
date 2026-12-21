using System.Buffers.Binary;

namespace RacingGame.Race.Protocol;

/// <summary>Nature d'une charge utile (contrat-piste.md, section 1).</summary>
public enum PayloadKind : byte
{
    TrackJournals = 1, TrackCells = 2, Standings = 3, JoinRequest = 4, JoinAccepted = 5, JoinRefused = 6,
    /// <summary>Morceau du replay du client, envoyé après son arrivée (contrat-verification.md, section 1) : <c>int Offset</c>, <c>int Total</c>, puis les octets.</summary>
    ReplayChunk = 7,
    /// <summary>Fin du replay : le SHA-256 (32 octets) du fichier ; <c>Step</c> = nombre de pas du replay, en pas du client (décalé par l'horloge de la connexion).</summary>
    ReplayDone = 8,
}

/// <summary>Message dont le contenu voyage en octets (petit-boutiste) : le transport les copie à l'envoi dans son arène et les rend au receveur en vue.</summary>
public readonly record struct PayloadMessage(MessageHeader Header, PayloadKind Kind, long Step, int Length) : IRaceMessage
{
    /// <summary>Taille maximale d'une charge utile ; au-delà, le transport ignore le message (<see cref="IRaceConnection.Dropped"/>).</summary>
    public const int MaxPayloadBytes = 65_536;

    /// <summary>Taille de l'arène d'octets d'un sens d'un transport.</summary>
    public const int DefaultArenaBytes = 8 * 1024 * 1024;
}

/// <summary>Écrit des valeurs en petit-boutiste dans un tampon fourni ; un débordement est une erreur de programmation.</summary>
public ref struct PayloadWriter(Span<byte> buffer)
{
    private readonly Span<byte> _buffer = buffer;

    public int Position { get; private set; }

    public readonly ReadOnlySpan<byte> Written => _buffer[..Position];

    private Span<byte> Take(int size)
    {
        if (size > _buffer.Length - Position) throw new InvalidOperationException("Débordement du tampon de charge utile.");
        Span<byte> span = _buffer.Slice(Position, size);
        Position += size;
        return span;
    }

    public void WriteByte(byte value) => Take(1)[0] = value;
    public void WriteInt16(short value) => BinaryPrimitives.WriteInt16LittleEndian(Take(2), value);
    public void WriteInt32(int value) => BinaryPrimitives.WriteInt32LittleEndian(Take(4), value);
    public void WriteInt64(long value) => BinaryPrimitives.WriteInt64LittleEndian(Take(8), value);
    public void WriteSingle(float value) => BinaryPrimitives.WriteSingleLittleEndian(Take(4), value);
    public void WriteDouble(double value) => BinaryPrimitives.WriteDoubleLittleEndian(Take(8), value);
}

/// <summary>Lit des valeurs écrites par <see cref="PayloadWriter"/> ; une lecture au-delà de la fin est une erreur de programmation.</summary>
public ref struct PayloadReader(ReadOnlySpan<byte> buffer)
{
    private readonly ReadOnlySpan<byte> _buffer = buffer;

    public int Position { get; private set; }

    public readonly int Remaining => _buffer.Length - Position;

    private ReadOnlySpan<byte> Take(int size)
    {
        if (size > _buffer.Length - Position) throw new InvalidOperationException("Lecture au-delà de la charge utile.");
        ReadOnlySpan<byte> span = _buffer.Slice(Position, size);
        Position += size;
        return span;
    }

    /// <summary>Saute <paramref name="count"/> octets ; faux (rien sauté) s'il n'en reste pas autant.</summary>
    public bool TrySkip(int count)
    {
        if (count < 0 || count > _buffer.Length - Position) return false;
        Position += count;
        return true;
    }

    public byte ReadByte() => Take(1)[0];
    public short ReadInt16() => BinaryPrimitives.ReadInt16LittleEndian(Take(2));
    public int ReadInt32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));
    public long ReadInt64() => BinaryPrimitives.ReadInt64LittleEndian(Take(8));
    public float ReadSingle() => BinaryPrimitives.ReadSingleLittleEndian(Take(4));
    public double ReadDouble() => BinaryPrimitives.ReadDoubleLittleEndian(Take(8));
}

/// <summary>
/// Arène d'octets d'un sens d'un transport : anneau préalloué à la première copie, un emplacement par charge utile. Les emplacements se
/// rendent dans n'importe quel ordre ; l'espace se libère dans l'ordre d'envoi. Un seul thread, aucune allocation après la première copie.
/// </summary>
public sealed class PayloadArena
{
    private readonly int _capacity, _maxEntries;
    private byte[]? _bytes;
    private int[]? _start, _size;
    private bool[]? _freed;
    private int _head, _count, _tail, _used;

    public PayloadArena(int maxEntries, int capacityBytes = PayloadMessage.DefaultArenaBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxEntries);
        ArgumentOutOfRangeException.ThrowIfLessThan(capacityBytes, PayloadMessage.MaxPayloadBytes);
        _maxEntries = maxEntries;
        _capacity = capacityBytes;
    }

    /// <summary>Copie <paramref name="payload"/> ; faux (rien copié) si elle dépasse <see cref="PayloadMessage.MaxPayloadBytes"/> ou si l'arène est pleine.</summary>
    public bool TryStore(ReadOnlySpan<byte> payload, out int slot)
    {
        slot = -1;
        int length = payload.Length;
        if (length > PayloadMessage.MaxPayloadBytes || _count == _maxEntries) return false;
        if (_bytes is null)
        {
            _bytes = new byte[_capacity];
            _start = new int[_maxEntries];
            _size = new int[_maxEntries];
            _freed = new bool[_maxEntries];
        }
        if (_count == 0) { _tail = 0; _used = 0; }
        int pad = _tail + length > _capacity ? _capacity - _tail : 0;
        if (_used + pad + length > _capacity) return false;
        int offset = pad > 0 ? 0 : _tail;
        payload.CopyTo(_bytes.AsSpan(offset, length));
        slot = (_head + _count) % _maxEntries;
        _start![slot] = offset;
        _size![slot] = pad + length;
        _freed![slot] = false;
        _count++;
        _used += pad + length;
        _tail = offset + length;
        return true;
    }

    /// <summary>Vue sur les octets copiés ; valable jusqu'à <see cref="Release"/>.</summary>
    public ReadOnlySpan<byte> View(int slot, int length) => _bytes.AsSpan(_start![slot], length);

    public void Release(int slot)
    {
        _freed![slot] = true;
        while (_count > 0 && _freed[_head])
        {
            _used -= _size![_head];
            _freed[_head] = false;
            _head = (_head + 1) % _maxEntries;
            _count--;
        }
    }
}
